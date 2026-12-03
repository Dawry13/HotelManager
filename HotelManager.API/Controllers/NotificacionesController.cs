using HotelManager.API.DTOs;
using HotelManager.Business.Dtos;
using HotelManager.Business.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace HotelManager.API.Controllers;

[ApiController]
[Route("api/notificaciones")]
public class NotificacionesController : ControllerBase
{
    private readonly INotificacionService _notificaciones;

    public NotificacionesController(INotificacionService notificaciones) => _notificaciones = notificaciones;

    [HttpGet]
    public async Task<ActionResult<IEnumerable<NotificacionDto>>> Listar() => Ok(await _notificaciones.ListarAsync());

    [HttpGet("pendientes/cantidad")]
    public async Task<ActionResult<object>> ContarPendientes() => Ok(new { pendientes = (await _notificaciones.ContarPendientesAsync()) });

    /// <summary>Como esta configurado el envio de correos (SMTP o carpeta de prueba).</summary>
    [HttpGet("configuracion")]
    public ActionResult<object> Configuracion()
        => Ok(new { descripcion = _notificaciones.DescripcionEnvio, modoPrueba = _notificaciones.ModoPrueba });

    /// <summary>Genera la notificacion de una reserva y envia el correo al huesped.</summary>
    [HttpPost]
    public async Task<ActionResult<object>> Notificar(NotificarRequest request)
        => Ok(new { idNotificacion = (await _notificaciones.NotificarAsync(request.IdReserva, request.Tipo)) });

    [HttpPost("{id:int}/enviar")]
    public async Task<ActionResult<object>> Enviar(int id) => Ok(new { enviada = (await _notificaciones.EnviarAsync(id)) });

    [HttpPost("{id:int}/reintentar")]
    public async Task<IActionResult> Reintentar(int id) { await _notificaciones.ReintentarAsync(id); return NoContent(); }

    [HttpPost("pendientes/enviar")]
    public async Task<ActionResult<object>> EnviarPendientes() => Ok(new { enviadas = (await _notificaciones.EnviarPendientesAsync()) });

    [HttpPut("{id:int}/resultado")]
    public async Task<IActionResult> RegistrarResultado(int id, RegistrarResultadoNotificacionRequest request)
    {
        await _notificaciones.RegistrarResultadoAsync(id, request.Enviada, request.DetalleError);
        return NoContent();
    }
}
