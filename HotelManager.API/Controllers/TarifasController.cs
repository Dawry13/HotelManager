using HotelManager.Business.Dtos;
using HotelManager.Business.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace HotelManager.API.Controllers;

[ApiController]
[Route("api/tarifas")]
public class TarifasController : ControllerBase
{
    private readonly ITarifaService _tarifas;

    public TarifasController(ITarifaService tarifas) => _tarifas = tarifas;

    [HttpGet]
    public async Task<ActionResult<IEnumerable<TarifaDto>>> Listar() => Ok(await _tarifas.ListarAsync());

    [HttpGet("{id:int}")]
    public async Task<ActionResult<TarifaDto>> Obtener(int id) => Ok(await _tarifas.ObtenerPorIdAsync(id));

    [HttpPost]
    public async Task<ActionResult<TarifaDto>> Crear(TarifaDto dto)
    {
        var creada = await _tarifas.CrearAsync(dto);
        return CreatedAtAction(nameof(Obtener), new { id = creada.IdTarifa }, creada);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<TarifaDto>> Actualizar(int id, TarifaDto dto)
    {
        dto.IdTarifa = id;
        return Ok(await _tarifas.ActualizarAsync(dto));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Eliminar(int id) { await _tarifas.EliminarAsync(id); return NoContent(); }
}
