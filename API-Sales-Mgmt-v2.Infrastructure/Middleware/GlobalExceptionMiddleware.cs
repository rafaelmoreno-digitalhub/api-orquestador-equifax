using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using MySqlConnector;

namespace API_Sales_Mgmt_v2.Infrastructure.Middleware;

/// <summary>
/// Middleware global que captura excepciones no manejadas y retorna una respuesta
/// JSON estructurada con código de error, HTTP status y sistema origen.
/// Clasifica errores de base de datos (MySQL) y timeouts. Los errores de SQL Server
/// se detectan por nombre de tipo para no requerir el paquete Microsoft.Data.SqlClient.
/// </summary>
public sealed class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;

    public GlobalExceptionMiddleware(RequestDelegate next, ILogger<GlobalExceptionMiddleware> logger)
    {
        _next   = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error no manejado en {Method} {Path}",
                context.Request.Method, context.Request.Path);

            var (statusCode, code, message) = ClasificarExcepcion(ex);

            context.Response.ContentType = "application/json";
            context.Response.StatusCode = statusCode;

            await context.Response.WriteAsJsonAsync(new
            {
                ok = false,
                error = new
                {
                    code,
                    http_status = statusCode,
                    message,
                    sistema_origen = ObtenerSistemaOrigen(ex)
                },
                traceId = context.TraceIdentifier
            });
        }
    }

    private static Exception Unwrap(Exception ex)
        => ex is AggregateException agg
            ? agg.InnerExceptions.FirstOrDefault() ?? ex
            : ex;

    private static (int StatusCode, string Code, string Message) ClasificarExcepcion(Exception ex)
    {
        var inner = Unwrap(ex);

        return inner switch
        {
            // MySQL (MySqlConnector está incluido en la plantilla)
            MySqlException { Number: 0 } mySql
                when mySql.Message.Contains("Timeout", StringComparison.OrdinalIgnoreCase) =>
                (503, "BD_TIMEOUT", $"La base de datos MySQL no respondió en el tiempo esperado. Detalle: {mySql.Message}"),

            MySqlException mySql =>
                (503, "BD_NO_DISPONIBLE", $"No se pudo conectar a la base de datos MySQL. Detalle: {mySql.Message}"),

            // SQL Server — detectado por nombre de tipo para no depender del paquete
            _ when EsSqlException(inner) =>
                (503, "BD_NO_DISPONIBLE", $"No se pudo conectar a la base de datos SQL Server. Detalle: {inner.Message}"),

            TaskCanceledException or OperationCanceledException =>
                (504, "TIMEOUT", "La operación fue cancelada por timeout."),

            KeyNotFoundException =>
                (404, "NO_ENCONTRADO", "Recurso no encontrado."),

            UnauthorizedAccessException =>
                (401, "SIN_AUTORIZACION", "Sin autorización."),

            ArgumentException =>
                (400, "ARGUMENTO_INVALIDO", inner.Message),

            _ =>
                (500, "INTERNAL_ERROR", "Error interno del servidor.")
        };
    }

    private static string ObtenerSistemaOrigen(Exception ex)
    {
        var inner = Unwrap(ex);

        return inner switch
        {
            MySqlException => "MySQL",
            _ when EsSqlException(inner) => "SQL Server",
            _ => "Backend"
        };
    }

    /// <summary>
    /// Detecta Microsoft.Data.SqlClient.SqlException por nombre de tipo (FQN), de modo que
    /// el middleware funcione aunque el proyecto no referencie el paquete SQL Server.
    /// </summary>
    private static bool EsSqlException(Exception ex)
        => ex.GetType().FullName == "Microsoft.Data.SqlClient.SqlException";
}
