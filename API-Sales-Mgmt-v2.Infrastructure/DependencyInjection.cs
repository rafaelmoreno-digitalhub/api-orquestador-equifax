using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using StackExchange.Redis;
using API_Sales_Mgmt_v2.Application.Interfaces;
using API_Sales_Mgmt_v2.Infrastructure.Authentication;
using API_Sales_Mgmt_v2.Infrastructure.Cache;
using API_Sales_Mgmt_v2.Infrastructure.Data;
using API_Sales_Mgmt_v2.Infrastructure.HealthChecks;
using API_Sales_Mgmt_v2.Infrastructure.Http;
using API_Sales_Mgmt_v2.Infrastructure.Messaging;
using API_Sales_Mgmt_v2.Infrastructure.Repositories;
using API_Sales_Mgmt_v2.Infrastructure.Resilience;

namespace API_Sales_Mgmt_v2.Infrastructure;

/// <summary>
/// Registro de dependencias de la capa Infrastructure.
/// Llamar desde Program.cs: builder.Services.AddInfrastructure(builder.Configuration)
///
/// Todos los servicios externos (BD, Redis, RabbitMQ) son OPCIONALES: se registran solo
/// cuando su clave de configuración está presente. Si falta, la app arranca igual y /health
/// simplemente reporta menos checks.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // ── Base de datos (Dapper) — OPCIONAL ────────────────────────────────
        // Si "DefaultConnection" está vacía, la app arranca sin BD y sin el health check.
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            services.AddSingleton<IDbConnectionFactory>(
                _ => new DbConnectionFactory(connectionString));
            services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database", tags: ["db"]);
        }

        // ── Repositorios ──────────────────────────────────────────────────────
        // TODO: Registra aquí tus repositorios reales.
        // IMPORTANTE: si tu repositorio depende de la BD, regístralo DENTRO de un
        // bloque condicional a la connection string para no romper el arranque
        // (ni la resolución) cuando la BD no está configurada.
        // TODO: Registra aquí tus repositorios: services.AddScoped<IMyRepository, MyRepository>();

        // ── Auth ──────────────────────────────────────────────────────────────
        services.AddScoped<IJwtProvider, JwtProvider>();
        services.AddScoped<IPasswordHasher, PasswordHasher>();

        // ── Equifax (API externa) — OPCIONAL ─────────────────────────────────
        var equifaxBaseUrl = configuration["ExternalServices:Equifax:BaseUrl"];
        var equifaxEndpoint = configuration["ExternalServices:Equifax:Endpoint"];
        if (!string.IsNullOrWhiteSpace(equifaxBaseUrl) &&
            !string.IsNullOrWhiteSpace(equifaxEndpoint))
        {
            services.AddScoped<IEquifaxClient>(_ =>
                new EquifaxHttpClient(equifaxBaseUrl, equifaxEndpoint));
        }

        // ── API de decisión del modelo — OPCIONAL ────────────────────────────
        var modeloBaseUrl = configuration["ExternalServices:Modelo:BaseUrl"];
        var modeloEndpoint = configuration["ExternalServices:Modelo:Endpoint"];
        if (!string.IsNullOrWhiteSpace(modeloBaseUrl) &&
            !string.IsNullOrWhiteSpace(modeloEndpoint))
        {
            services.AddScoped<IModeloClient>(_ =>
                new ModeloHttpClient(modeloBaseUrl, modeloEndpoint));
        }

        // ── Health Checks (base) ──────────────────────────────────────────────
        // Los checks de dependencias se agregan junto con cada feature (BD/Redis/RabbitMQ).
        services.AddHealthChecks();

        // ── Redis (caché distribuido) — OPCIONAL ──────────────────────────────
        // Se activa solo si "Redis:ConnectionString" tiene valor. AbortOnConnectFail=false
        // evita que el arranque falle si Redis no está disponible temporalmente.
        var redisConn = configuration["Redis:ConnectionString"];
        if (!string.IsNullOrWhiteSpace(redisConn))
        {
            services.AddSingleton<IConnectionMultiplexer>(_ =>
            {
                var config = ConfigurationOptions.Parse(redisConn);
                config.AbortOnConnectFail = false;
                return ConnectionMultiplexer.Connect(config);
            });
            services.AddSingleton<ICacheService, RedisCacheService>();
            services.AddHealthChecks().AddCheck<RedisHealthCheck>("redis", tags: ["cache"]);
        }

        // ── RabbitMQ (mensajería) — OPCIONAL ──────────────────────────────────
        // Se activa solo si "RabbitMQ:Host" tiene valor. Si no, se registra NoOpMessageBus
        // para que el código dependa de IMessageBus sin que RabbitMQ exista.
        var rabbitHost = configuration["RabbitMQ:Host"];
        if (!string.IsNullOrWhiteSpace(rabbitHost))
        {
            var factory = new ConnectionFactory
            {
                HostName    = rabbitHost,
                Port        = int.TryParse(configuration["RabbitMQ:Port"], out var p) ? p : 5672,
                UserName    = configuration["RabbitMQ:Username"]    ?? "guest",
                Password    = configuration["RabbitMQ:Password"]    ?? "guest",
                VirtualHost = configuration["RabbitMQ:VirtualHost"] ?? "/"
            };

            // ConnectionFactory es Singleton; la conexión real se crea de forma perezosa
            // (lazy) en la primera publicación, de modo que el arranque no depende de que
            // el broker esté levantado. El bus es Scoped (un canal por request).
            services.AddSingleton(factory);
            services.AddScoped<IMessageBus, RabbitMqMessageBus>();
            services.AddHealthChecks().AddCheck<RabbitMqHealthCheck>("rabbitmq", tags: ["messaging"]);

            // TODO: Para registrar consumidores en background:
            // services.AddHostedService<MiConsumidor>();
        }
        else
        {
            services.AddScoped<IMessageBus, NoOpMessageBus>();
        }

        // ── Clientes HTTP externos (RestSharp) — OPCIONAL ─────────────────────
        // TODO: Descomenta y adapta para cada API externa que necesites consumir.
        // IMPORTANTE: registra cada cliente SOLO si su URL está configurada, y en los
        // servicios usa GetService<> + null-check (no GetRequiredService) para no
        // romper el arranque cuando la API externa no está presente.
        // Ver README sección "Consumo de APIs externas con RestSharp".
        //
        //
        // var externalUrl = configuration["ExternalServices:MiApi:BaseUrl"];
        // if (!string.IsNullOrWhiteSpace(externalUrl))
        // {
        //     services.AddScoped<MiApiHttpService>(_ => new MiApiHttpService(externalUrl));
        // }
        //
        // Con circuit breaker (ver README sección "Circuit Breaker con Polly"):
        // var pipeline = new ResiliencePipelineBuilder()
        //     .AddRetry(...).AddCircuitBreaker(...).Build();
        // services.AddScoped<MiApiHttpService>(_ => new MiApiHttpService(externalUrl, pipeline));

        return services;
    }
}
