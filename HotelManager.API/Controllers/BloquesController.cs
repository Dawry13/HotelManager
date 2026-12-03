using HotelManager.Business.Dtos;
using HotelManager.Business.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace HotelManager.API.Controllers;

[ApiController]
[Route("api/bloques")]
public class BloquesController : ControllerBase
{
    private readonly IBloqueService _servicio;

    public BloquesController(IBloqueService servicio) => _servicio = servicio;

    [HttpGet]
    public async Task<ActionResult<IEnumerable<BloqueDto>>> Listar() => Ok(await _servicio.ListarAsync());

    [HttpGet("{id:int}")]
    public async Task<ActionResult<BloqueDto>> Obtener(int id) => Ok(await _servicio.ObtenerPorIdAsync(id));

    [HttpPost]
    public async Task<ActionResult<BloqueDto>> Crear(BloqueDto dto)
    {
        var creado = await _servicio.CrearAsync(dto);
        return CreatedAtAction(nameof(Obtener), new { id = creado.IdBloque }, creado);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<BloqueDto>> Actualizar(int id, BloqueDto dto)
    {
        dto.IdBloque = id;
        return Ok(await _servicio.ActualizarAsync(dto));
    }

    [HttpPost("{id:int}/activar")]
    public async Task<IActionResult> Activar(int id) { await _servicio.ActivarAsync(id); return NoContent(); }

    [HttpPost("{id:int}/desactivar")]
    public async Task<IActionResult> Desactivar(int id) { await _servicio.DesactivarAsync(id); return NoContent(); }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Eliminar(int id) { await _servicio.EliminarAsync(id); return NoContent(); }
}
