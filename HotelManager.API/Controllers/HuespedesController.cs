using HotelManager.Business.Dtos;
using HotelManager.Business.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace HotelManager.API.Controllers;

[ApiController]
[Route("api/huespedes")]
public class HuespedesController : ControllerBase
{
    private readonly IHuespedService _huespedes;
    private readonly IReservaService _reservas;

    public HuespedesController(IHuespedService huespedes, IReservaService reservas)
    {
        _huespedes = huespedes;
        _reservas = reservas;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<HuespedDto>>> Listar() => Ok(await _huespedes.ListarAsync());

    [HttpGet("{id:int}")]
    public async Task<ActionResult<HuespedDto>> Obtener(int id) => Ok(await _huespedes.ObtenerPorIdAsync(id));

    [HttpGet("documento/{documento}")]
    public async Task<ActionResult<HuespedDto>> BuscarPorDocumento(string documento)
    {
        var huesped = await _huespedes.BuscarPorDocumentoAsync(documento);
        return huesped is null ? NotFound() : Ok(huesped);
    }

    [HttpPost]
    public async Task<ActionResult<HuespedDto>> Registrar(HuespedDto dto)
    {
        var creado = await _huespedes.RegistrarAsync(dto);
        return CreatedAtAction(nameof(Obtener), new { id = creado.IdHuesped }, creado);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<HuespedDto>> Actualizar(int id, HuespedDto dto)
    {
        dto.IdHuesped = id;
        return Ok(await _huespedes.ActualizarAsync(dto));
    }

    [HttpGet("{id:int}/reservas")]
    public async Task<ActionResult<IEnumerable<ReservaDto>>> Reservas(int id) => Ok(await _reservas.ObtenerHistorialPorHuespedAsync(id));
}
