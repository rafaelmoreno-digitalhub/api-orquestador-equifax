using System.Text;
using System.Text.Json.Nodes;
using Microsoft.OpenApi;
using Asp.Versioning;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.IdentityModel.Tokens;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Scalar.AspNetCore;
using Serilog;
using Serilog.Enrichers.OpenTelemetry;
using Serilog.Sinks.RabbitMQ;
using API_Sales_Mgmt_v2.Api.Extensions;
using API_Sales_Mgmt_v2.Api.Filters;
using API_Sales_Mgmt_v2.Api.Logging;
using API_Sales_Mgmt_v2.Api.Middleware;
using API_Sales_Mgmt_v2.Application;
using API_Sales_Mgmt_v2.Infrastructure;
using API_Sales_Mgmt_v2.Infrastructure.Middleware;

// Asigna un ejemplo JSON a los tipos de contenido de una respuesta OpenAPI.
static void SetExample(OpenApiOperation operation, string statusCode, string exampleJson)
{
    if (!operation.Responses.TryGetValue(statusCode, out var response) || response.Content is null)
        return;

    foreach (var mediaType in response.Content.Values)
        mediaType.Example = JsonNode.Parse(exampleJson);
}

// ── Serilog: logger mínimo de arranque (antes de leer appsettings) ────────────
Serilog.Debugging.SelfLog.Enable(Console.Error);
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console(new API_Sales_Mgmt_v2JsonFormatter())
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    // ── Serilog — configuración completa con formato estructurado estándar ────
    // Produce JSON con el shape: timestamp, level, service, version, environment,
    // traceId, spanId, correlationId, userId, message, exception, context{}, http{}.
    builder.Host.UseSerilog((ctx, services, cfg) =>
    {
        var formatter   = new API_Sales_Mgmt_v2JsonFormatter();
        var environment = ctx.HostingEnvironment.EnvironmentName.ToLowerInvariant();
        var serviceNameRaw = ctx.Configuration["OpenTelemetry:ServiceName"];
        var serviceName = string.IsNullOrWhiteSpace(serviceNameRaw) ? "API_Sales_Mgmt_v2" : serviceNameRaw;
        var version     = ctx.Configuration["App:Version"] ?? "1.0.0";

        cfg.ReadFrom.Configuration(ctx.Configuration)
           .ReadFrom.Services(services)
           // ── Propiedades fijas del servicio ────────────────────────────────
           .Enrich.FromLogContext()
           .Enrich.WithProperty("ServiceName",    serviceName)
           .Enrich.WithProperty("ServiceVersion", version)
           .Enrich.WithProperty("EnvironmentName", environment)
           // ── TraceId y SpanId del Activity de OpenTelemetry activo ─────────
           .Enrich.WithOpenTelemetryTraceId()
           .Enrich.WithOpenTelemetrySpanId()
           // ── Sinks ─────────────────────────────────────────────────────────
           .WriteTo.Console(formatter)
           .WriteTo.File(
               formatter: formatter,
               path: "logs/api_sales_mgmt_v2-.log",
               rollingInterval: RollingInterval.Day,
               retainedFileCountLimit: 7);

        var rabbitHost = ctx.Configuration["RabbitMQ:Host"];
        if (!string.IsNullOrWhiteSpace(rabbitHost))
        {
            var clientConfig = new RabbitMQClientConfiguration
            {
                Hostnames    = { rabbitHost },
                Port         = int.TryParse(ctx.Configuration["RabbitMQ:Port"], out var p) ? p : 5672,
                Username     = ctx.Configuration["RabbitMQ:Username"] ?? "guest",
                Password     = ctx.Configuration["RabbitMQ:Password"] ?? "guest",
                Exchange     = ctx.Configuration["RabbitMQ:LogsExchange"] ?? "logs_exchange",
                ExchangeType = "fanout",
                DeliveryMode = RabbitMQDeliveryMode.Durable
            };
            var sinkConfig = new RabbitMQSinkConfiguration { TextFormatter = formatter };
            cfg.WriteTo.RabbitMQ(clientConfig, sinkConfig);
        }
    });

    // ── Controladores + JSON ──────────────────────────────────────────────────
    builder.Services.AddControllers(options =>
        {
            options.Filters.Add<ValidationFilter>();
        })
        .ConfigureApiBehaviorOptions(options =>
        {
            // Mantiene el comportamiento existente para AuthController/login.
            // Los endpoints de negocio v2 responden errores de validación con Problem Details.
            var defaultFactory = options.InvalidModelStateResponseFactory;
            options.InvalidModelStateResponseFactory = context =>
            {
                var action = context.ActionDescriptor as ControllerActionDescriptor;
                if (action?.ControllerTypeInfo.AsType() == typeof(API_Sales_Mgmt_v2.Api.Controllers.ApiSalesMgmtV2Controller))
                {
                    var problem = new ValidationProblemDetails(context.ModelState)
                    {
                        Type = "about:blank",
                        Title = "Solicitud inválida",
                        Status = StatusCodes.Status400BadRequest,
                        Detail = "Los datos enviados no cumplen las validaciones requeridas.",
                        Instance = context.HttpContext.Request.Path.Value
                    };

                    var result = new BadRequestObjectResult(problem);
                    result.ContentTypes.Add("application/problem+json");
                    return result;
                }

                return defaultFactory(context);
            };
        })
        .AddJsonOptions(options =>
            options.JsonSerializerOptions.Converters.Add(
                new System.Text.Json.Serialization.JsonStringEnumConverter()));

    // ── OpenTelemetry — trazas distribuidas ──────────────────────────────────
    // Canal de alta performance: API → OTLP/gRPC → Jaeger → OpenSearch + Jaeger UI :16686.
    // El exporter OTLP se activa solo cuando "OpenTelemetry:OtlpEndpoint" está configurado.
    var serviceNameRaw = builder.Configuration["OpenTelemetry:ServiceName"];
    var serviceName    = string.IsNullOrWhiteSpace(serviceNameRaw) ? "API_Sales_Mgmt_v2" : serviceNameRaw;
    var otlpEndpoint = builder.Configuration["OpenTelemetry:OtlpEndpoint"];
    var version      = builder.Configuration["App:Version"] ?? "1.0.0";

    builder.Services.AddOpenTelemetry()
        .ConfigureResource(resource => resource.AddService(
            serviceName: serviceName,
            serviceVersion: version,
            serviceInstanceId: Environment.MachineName))
        .WithTracing(tracing =>
        {
            tracing.AddAspNetCoreInstrumentation()
                   .AddHttpClientInstrumentation();

            if (!string.IsNullOrWhiteSpace(otlpEndpoint))
                tracing.AddOtlpExporter(opts => opts.Endpoint = new Uri(otlpEndpoint));
        });

    // ── Application + Infrastructure (DI centralizada por capa) ──────────────
    builder.Services.AddApplication();
    builder.Services.AddInfrastructure(builder.Configuration);

    // ── API Versioning — versión configurable desde appsettings ──────────────
    // Los controllers usan [ApiVersion(1.0)] y ruta "api/v{version:apiVersion}/...".
    // La versión por defecto se lee de ApiVersioning:DefaultMajorVersion y
    // ApiVersioning:DefaultMinorVersion.
    var apiVersionConfig = builder.Configuration.GetSection("ApiVersioning");
    var defaultMajor      = int.TryParse(apiVersionConfig["DefaultMajorVersion"], out var maj) ? maj : 1;
    var defaultMinor      = int.TryParse(apiVersionConfig["DefaultMinorVersion"], out var min) ? min : 0;

    builder.Services.AddApiVersioning(options =>
    {
        options.DefaultApiVersion              = new ApiVersion(defaultMajor, defaultMinor);
        options.AssumeDefaultVersionWhenUnspecified = true;
        options.ReportApiVersions              = true;
        options.ApiVersionReader               = new UrlSegmentApiVersionReader();
    }).AddMvc().AddApiExplorer(options =>
    {
        options.GroupNameFormat = "'v'VVV";
        options.SubstituteApiVersionInUrl = true;
    }).AddOpenApi(options =>
    {
        options.Document.AddDocumentTransformer((document, context, ct) =>
        {
            document.Info.Title = "API Sales Management v2";
            document.Info.Version = "1.0.0";
            document.Info.Description =
                "API orquestadora que coordina las consultas de información crediticia en Equifax y la evaluación de decisiones mediante el modelo de scoring.";
            return Task.CompletedTask;
        });

        // Workaround .NET 10 y ejemplos explícitos para las operaciones de negocio.
        options.Document.AddOperationTransformer((operation, context, ct) =>
        {
            if (operation.Parameters != null)
            {
                for (int i = operation.Parameters.Count - 1; i >= 0; i--)
                {
                    if (operation.Parameters[i].Schema == null)
                        operation.Parameters.RemoveAt(i);
                }
            }

            var path = context.Description.RelativePath?.TrimStart('/');
            var isEquifax = string.Equals(path,
                "api-sales-mgmt-v2/api/v2/api-sales-mgmt-v2/consultar-informacion-crediticia",
                StringComparison.OrdinalIgnoreCase);
            var isModelo = string.Equals(path,
                "api-sales-mgmt-v2/api/v2/api-sales-mgmt-v2/calcular-decision",
                StringComparison.OrdinalIgnoreCase);

            if (!isEquifax && !isModelo)
                return Task.CompletedTask;

            operation.OperationId = isEquifax
                ? "consultar-informacion-crediticia"
                : "calcular-decision";
            operation.Summary = isEquifax
                ? "Consultar información crediticia"
                : "Calcular decisión de scoring";
            operation.Description = isEquifax
                ? "Consulta la información crediticia del titular mediante la API adaptadora de Equifax. Recibe el documento y su tipo en el cuerpo de la solicitud y devuelve la respuesta del proveedor."
                : "Calcula la decisión de scoring a partir de los atributos obtenidos previamente de Equifax. Recibe la respuesta de Equifax en el cuerpo de la solicitud y devuelve la decisión del modelo.";

            SetExample(operation, "200", isEquifax
                ? """
                  {
                    "transactionId": "00000000-0000-0000-0000-000000000000",
                    "status": "completed",
                    "interconnectResponse": {
                      "personalInformation": {
                        "documento": "45109962",
                        "tipoDocumento": "1",
                        "nombres": "NOMBRE DE EJEMPLO"
                      },
                      "atributos": {
                        "score_telco": 493,
                        "score_final": 338
                      }
                    },
                    "originalTransactionId": "00000000-0000-0000-0000-000000000000"
                  }
                  """
                : """
                  {
                    "decision": "APROBADO"
                  }
                  """);

            SetExample(operation, "400", """
            {
              "type": "about:blank",
              "title": "Solicitud inválida",
              "status": 400,
              "detail": "Los datos enviados no cumplen las validaciones requeridas.",
              "instance": "/api-sales-mgmt-v2/api/v2/api-sales-mgmt-v2"
            }
            """);
            SetExample(operation, "401", """
            {
              "type": "about:blank",
              "title": "No autorizado",
              "status": 401,
              "detail": "Se requiere un token JWT válido para acceder a este recurso."
            }
            """);
            SetExample(operation, "502", """
            {
              "type": "about:blank",
              "title": "Error en servicio dependiente",
              "status": 502,
              "detail": "El servicio externo no devolvió una respuesta válida."
            }
            """);
            SetExample(operation, "503", """
            {
              "type": "about:blank",
              "title": "Servicio no disponible",
              "status": 503,
              "detail": "La integración requerida no está configurada o no se encuentra disponible."
            }
            """);

            return Task.CompletedTask;
        });
    });

    // ── Auth JWT (OPCIONAL) ──────────────────────────────────────────────────
    // Si "JwtSettings:Secret" está vacío, la app arranca igual: /health y endpoints
    // públicos funcionan, pero /login no puede generar tokens y los endpoints [Authorize]
    // rechazan requests. Configura el Secret para habilitar la autenticación.
    var jwtSettings = builder.Configuration.GetSection("JwtSettings");
    var secret      = jwtSettings["Secret"];

    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer(options =>
        {
            if (string.IsNullOrWhiteSpace(secret))
                return;

            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer           = true,
                ValidateAudience         = true,
                ValidateLifetime         = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer              = jwtSettings["Issuer"],
                ValidAudience            = jwtSettings["Audience"],
                IssuerSigningKey         = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret))
            };
        });

    builder.Services.AddAuthorization();

    // ─────────────────────────────────────────────────────────────────────────
    var app = builder.Build();

    // ── OpenAPI + Scalar UI ───────────────────────────────────────────────────
    // UI disponible en: http://localhost:5001/scalar/v1
    // Flujo de autenticación en Scalar:
    //   1. Llama POST /api/auth/login desde Scalar y copia el accessToken.
    //   2. Haz clic en el ícono 🔒 (esquina superior derecha) y pega el token.
    //   3. Scalar agrega "Authorization: Bearer <token>" en todos los requests.
    app.MapOpenApi().WithDocumentPerVersion();
    app.MapScalarApiReference(options =>
    {
        options
            .WithTitle(serviceName)
            .AddPreferredSecuritySchemes("BearerAuth")
            .AddHttpAuthentication("BearerAuth", auth => { auth.Token = ""; });

        var descriptions = app.DescribeApiVersions();
        for (var i = 0; i < descriptions.Count; i++)
        {
            var description = descriptions[i];

            // Selecciona v2 como documento inicial en Scalar cuando existen v1 y v2.
            // El documento v1 sigue disponible para consultar el login sin modificarlo.
            var isDefault = i == descriptions.Count - 1;
            options.AddDocument(description.GroupName, description.GroupName, isDefault: isDefault);
        }
    });

    if (!app.Environment.IsDevelopment())
    {
        app.UseExceptionHandler("/error");
        app.UseHsts();
    }

    app.UseHttpsRedirection();

    // ── Middleware de seguridad HTTP (headers) ────────────────────────────────
    app.UseMiddleware<SecurityHeadersMiddleware>();

    // ── Manejo global de excepciones (respuesta JSON estructurada) ───────────
    app.UseMiddleware<GlobalExceptionMiddleware>();

    // ── API Key (OPT-IN: solo valida si "Security:ApiKey" está configurada) ──
    app.UseMiddleware<ApiKeyMiddleware>();

    // ── Log Enrichment: CorrelationId + UserId en cada request ───────────────
    app.UseMiddleware<LogEnrichmentMiddleware>();

    // ── Serilog Request Logging con campos http{} estructurados ──────────────
    // Inyecta Http.method, Http.path, Http.statusCode y Http.durationMs
    // como propiedades Serilog que API_Sales_Mgmt_v2JsonFormatter agrupa en http{}.
    app.UseSerilogRequestLogging(options =>
    {
        options.EnrichDiagnosticContext = (diag, http) =>
        {
            diag.Set("Http.method", http.Request.Method);
            diag.Set("Http.path",   http.Request.Path.Value);
        };
        options.MessageTemplate = "HTTP {Http.method} {Http.path} → {StatusCode} en {Elapsed:0}ms";
    });

    app.UseAuthentication();
    app.UseAuthorization();

    // ── Health Check — GET /health (público, sin auth) ────────────────────────
    app.MapHealthCheckEndpoints();

    app.MapControllers();

    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "La aplicación terminó inesperadamente");
}
finally
{
    Log.CloseAndFlush();
}
