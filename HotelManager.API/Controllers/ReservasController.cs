using HotelManager.Business.Dtos;
using HotelManager.Business.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace HotelManager.API.Controllers;

[ApiController]
[Route("api/reservas")]
public class ReservasController : ControllerBase
{
    private readonly IReservaService _reservas;
    private readonly IHistorialReservaService _historial;
    private readonly INotificacionService _notificaciones;

    public ReservasController(IReservaService reservas, IHistorialReservaService historial, INotificacionService notificaciones)
    {
        _reservas = reservas;
        _historial = historial;
        _notificaciones = notificaciones;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<ReservaDto>>> Listar() => Ok(await _reservas.ListarAsync());

    [HttpGet("activas")]
    public async Task<ActionResult<IEnumerable<ReservaDto>>> Activas() => Ok(await _reservas.ListarActivasAsync());

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ReservaDto>> Obtener(int id) => Ok(await _reservas.ObtenerPorIdAsync(id));

    /// <summary>Reserva creada por recepcion.</summary>
    [HttpPost]
    public async Task<ActionResult<ReservaDto>> Crear(CrearReservaDto dto)
    {
        var creada = await _reservas.CrearAsync(dto);
        return CreatedAtAction(nameof(Obtener), new { id = creada.Id }, creada);
    }

    /// <summary>Solicitud del huesped: queda Pendiente hasta que recepcion la confirma.</summary>
    [HttpPost("solicitudes")]
    public async Task<ActionResult<ReservaDto>> Solicitar(CrearReservaDto dto)
    {
        var creada = await _reservas.SolicitarAsync(dto);
        return CreatedAtAction(nameof(Obtener), new { id = creada.Id }, creada);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<ReservaDto>> Modificar(int id, ModificarReservaDto dto)
    {
        dto.ReservaId = id;
        return Ok(await _reservas.ModificarAsync(dto));
    }

    [HttpPost("{id:int}/confirmar")]
    public async Task<IActionResult> Confirmar(int id) { await _reservas.ConfirmarAsync(id); return NoContent(); }

    [HttpPost("{id:int}/cancelar")]
    public async Task<IActionResult> Cancelar(int id) { await _reservas.CancelarAsync(id); return NoContent(); }

    /// <summary>Check-out.</summary>
    [HttpPost("{id:int}/finalizar")]
    public async Task<IActionResult> Finalizar(int id) { await _reservas.FinalizarAsync(id); return NoContent(); }

    [HttpGet("{id:int}/historial")]
    public async Task<ActionResult<IEnumerable<HistorialReservaDto>>> Historial(int id) => Ok(await _historial.ConsultarPorReservaAsync(id));

    [HttpGet("{id:int}/notificaciones")]
    public async Task<ActionResult<IEnumerable<NotificacionDto>>> Notificaciones(int id) => Ok(await _notificaciones.ListarPorReservaAsync(id));
}
