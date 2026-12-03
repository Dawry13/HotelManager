using HotelManager.API.DTOs;
using HotelManager.Business.Dtos;
using HotelManager.Business.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace HotelManager.API.Controllers;

[ApiController]
[Route("api/usuarios")]
public class UsuariosController : ControllerBase
{
    private readonly IUsuarioService _usuarios;

    public UsuariosController(IUsuarioService usuarios) => _usuarios = usuarios;

    /// <summary>Valida usuario y clave. (Pendiente: emitir token JWT.)</summary>
    [HttpPost("autenticar")]
    public async Task<ActionResult<UsuarioDto>> Autenticar(LoginRequest request)
        => Ok(await _usuarios.AutenticarAsync(request.NombreUsuario, request.Clave));

    /// <summary>Un huesped crea su propia cuenta.</summary>
    [HttpPost("registro-huesped")]
    public async Task<ActionResult<UsuarioDto>> RegistrarHuesped(RegistrarHuespedRequest request)
    {
        var creado = await _usuarios.RegistrarHuespedAsync(request.Huesped, request.NombreUsuario, request.Clave);
        return CreatedAtAction(nameof(Obtener), new { id = creado.IdUsuario }, creado);
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<UsuarioDto>>> Listar() => Ok(await _usuarios.ListarAsync());

    [HttpGet("{id:int}")]
    public async Task<ActionResult<UsuarioDto>> Obtener(int id) => Ok(await _usuarios.ObtenerPorIdAsync(id));

    [HttpPost]
    public async Task<ActionResult<UsuarioDto>> Crear(CrearUsuarioRequest request)
    {
        var creado = await _usuarios.CrearAsync(request.Usuario, request.ClaveInicial);
        return CreatedAtAction(nameof(Obtener), new { id = creado.IdUsuario }, creado);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<UsuarioDto>> Actualizar(int id, ActualizarUsuarioRequest request)
    {
        request.Usuario.IdUsuario = id;
        return Ok(await _usuarios.ActualizarAsync(request.Usuario, request.IdUsuarioActual));
    }

    [HttpPost("{id:int}/activar")]
    public async Task<IActionResult> Activar(int id) { await _usuarios.ActivarAsync(id); return NoContent(); }

    [HttpPost("{id:int}/desactivar")]
    public async Task<IActionResult> Desactivar(int id, [FromQuery] int idUsuarioActual)
    {
        await _usuarios.DesactivarAsync(id, idUsuarioActual);
        return NoContent();
    }

    [HttpPost("{id:int}/restablecer-clave")]
    public async Task<IActionResult> RestablecerClave(int id, ClaveTemporalRequest request)
    {
        await _usuarios.RestablecerClaveAsync(id, request.ClaveTemporal);
        return NoContent();
    }

    [HttpPost("{id:int}/cambiar-clave")]
    public async Task<IActionResult> CambiarClave(int id, CambiarClaveRequest request)
    {
        await _usuarios.CambiarClaveAsync(id, request.ClaveActual, request.ClaveNueva);
        return NoContent();
    }
}
