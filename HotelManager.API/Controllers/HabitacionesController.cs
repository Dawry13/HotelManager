using HotelManager.API.DTOs;
using HotelManager.Business.Dtos;
using HotelManager.Business.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace HotelManager.API.Controllers;

[ApiController]
[Route("api/habitaciones")]
public class HabitacionesController : ControllerBase
{
    private readonly IHabitacionService _habitaciones;
    private readonly ITarifaService _tarifas;

    public HabitacionesController(IHabitacionService habitaciones, ITarifaService tarifas)
    {
        _habitaciones = habitaciones;
        _tarifas = tarifas;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<HabitacionDto>>> Listar() => Ok(await _habitaciones.ListarAsync());

    [HttpGet("{id:int}")]
    public async Task<ActionResult<HabitacionDto>> Obtener(int id) => Ok(await _habitaciones.ObtenerPorIdAsync(id));

    [HttpPost]
    public async Task<ActionResult<HabitacionDto>> Crear(HabitacionDto dto)
    {
        var creada = await _habitaciones.CrearAsync(dto);
        return CreatedAtAction(nameof(Obtener), new { id = creada.IdHabitacion }, creada);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<HabitacionDto>> Actualizar(int id, HabitacionDto dto)
    {
        dto.IdHabitacion = id;
        return Ok(await _habitaciones.ActualizarAsync(dto));
    }

    [HttpPut("{id:int}/estado")]
    public async Task<IActionResult> CambiarEstado(int id, CambiarEstadoHabitacionRequest request)
    {
        await _habitaciones.CambiarEstadoAsync(id, request.Estado);
        return NoContent();
    }

    [HttpPut("{id:int}/tarifa")]
    public async Task<IActionResult> ActualizarTarifa(int id, TarifaRequest request)
    {
        await _habitaciones.ActualizarTarifaAsync(id, request.Tarifa);
        return NoContent();
    }

    [HttpGet("{id:int}/tarifas")]
    public async Task<ActionResult<IEnumerable<TarifaDto>>> Tarifas(int id) => Ok(await _tarifas.ListarPorHabitacionAsync(id));

    /// <summary>Tarifa por noche aplicable en una fecha.</summary>
    [HttpGet("{id:int}/tarifa-aplicable")]
    public async Task<ActionResult<object>> TarifaAplicable(int id, [FromQuery] DateTime fecha)
        => Ok(new { idHabitacion = id, fecha = fecha.Date, tarifa = (await _tarifas.ObtenerTarifaAplicableAsync(id, fecha)) });

    /// <summary>Costo total de una estadia en la habitacion.</summary>
    [HttpGet("{id:int}/costo")]
    public async Task<ActionResult<object>> Costo(int id, [FromQuery] DateTime entrada, [FromQuery] DateTime salida)
        => Ok(new { idHabitacion = id, entrada = entrada.Date, salida = salida.Date, costoTotal = (await _tarifas.CalcularCostoTotalAsync(id, entrada, salida)) });
}
