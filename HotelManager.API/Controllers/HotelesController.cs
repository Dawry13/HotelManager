using HotelManager.Business.Dtos;
using HotelManager.Business.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace HotelManager.API.Controllers;

[ApiController]
[Route("api/hoteles")]
public class HotelesController : ControllerBase
{
    private readonly IHotelService _hoteles;
    private readonly IPisoService _pisos;
    private readonly IBloqueService _bloques;
    private readonly IHabitacionService _habitaciones;

    public HotelesController(IHotelService hoteles, IPisoService pisos, IBloqueService bloques, IHabitacionService habitaciones)
    {
        _hoteles = hoteles;
        _pisos = pisos;
        _bloques = bloques;
        _habitaciones = habitaciones;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<HotelDto>>> Listar() => Ok(await _hoteles.ListarAsync());

    [HttpGet("{id:int}")]
    public async Task<ActionResult<HotelDto>> Obtener(int id) => Ok(await _hoteles.ObtenerPorIdAsync(id));

    [HttpPost]
    public async Task<ActionResult<HotelDto>> Crear(HotelDto dto)
    {
        var creado = await _hoteles.CrearAsync(dto);
        return CreatedAtAction(nameof(Obtener), new { id = creado.IdHotel }, creado);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<HotelDto>> Actualizar(int id, HotelDto dto)
    {
        dto.IdHotel = id;
        return Ok(await _hoteles.ActualizarAsync(dto));
    }

    [HttpPost("{id:int}/activar")]
    public async Task<IActionResult> Activar(int id) { await _hoteles.ActivarAsync(id); return NoContent(); }

    [HttpPost("{id:int}/desactivar")]
    public async Task<IActionResult> Desactivar(int id) { await _hoteles.DesactivarAsync(id); return NoContent(); }

    [HttpGet("{id:int}/pisos")]
    public async Task<ActionResult<IEnumerable<PisoDto>>> Pisos(int id) => Ok(await _pisos.ListarPorHotelAsync(id));

    [HttpGet("{id:int}/bloques")]
    public async Task<ActionResult<IEnumerable<BloqueDto>>> Bloques(int id) => Ok(await _bloques.ListarPorHotelAsync(id));

    [HttpGet("{id:int}/habitaciones")]
    public async Task<ActionResult<IEnumerable<HabitacionDto>>> Habitaciones(int id) => Ok(await _habitaciones.ListarPorHotelAsync(id));

    /// <summary>Aplica la misma tarifa base a todas las habitaciones del hotel.</summary>
    [HttpPut("{id:int}/tarifa")]
    public async Task<ActionResult<object>> ActualizarTarifa(int id, DTOs.TarifaRequest request)
        => Ok(new { habitacionesActualizadas = (await _habitaciones.ActualizarTarifaHotelAsync(id, request.Tarifa)) });
}
