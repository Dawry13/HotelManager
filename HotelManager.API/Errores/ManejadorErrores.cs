using HotelManager.Business.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace HotelManager.API.Errores;

/// <summary>
/// Convierte las excepciones en respuestas RFC 7807 (application/problem+json).
/// Las reglas de negocio devuelven 400 (o 404 si "no existe") con su mensaje; el resto, 500 sin detalles internos.
/// </summary>
public sealed class ManejadorErrores(IProblemDetailsService problemas, ILogger<ManejadorErrores> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext contexto, Exception excepcion, CancellationToken ct)
    {
        int estado;
        string titulo;

        if (excepcion is BusinessException negocio)
        {
            estado = negocio.Message.Contains("no existe", StringComparison.OrdinalIgnoreCase)
                ? StatusCodes.Status404NotFound
                : StatusCodes.Status400BadRequest;
            titulo = negocio.Message;
            logger.LogWarning("Regla de negocio: {Mensaje}", negocio.Message);
        }
        else
        {
            estado = StatusCodes.Status500InternalServerError;
            titulo = "Ocurrió un error inesperado.";
            logger.LogError(excepcion, "Error no controlado: {Mensaje}", excepcion.Message);
        }

        contexto.Response.StatusCode = estado;
        return await problemas.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = contexto,
            Exception = excepcion,
            ProblemDetails = new ProblemDetails { Status = estado, Title = titulo }
        });
    }
}
