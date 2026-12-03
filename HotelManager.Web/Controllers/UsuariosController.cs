using System;
using System.Linq;
using HotelManager.Business.Dtos;
using HotelManager.Business.Exceptions;
using HotelManager.Business.Interfaces;
using HotelManager.Business.Seguridad;
using HotelManager.Domain.Enums;
using HotelManager.Web.Helpers;
using HotelManager.Web.Infrastructure;
using HotelManager.Web.Models;

namespace HotelManager.Web.Controllers;

/// <summary>RNF-001: el Administrador gestiona las cuentas y los roles de los actores.</summary>
[Autorizar(Roles.Administrador)]
public class UsuariosController : BaseController
{
    private readonly IUsuarioService _usuarioService;
    private readonly IHuespedService _huespedService;

    public UsuariosController(IUsuarioService usuarioService, IHuespedService huespedService)
    {
        _usuarioService = usuarioService;
        _huespedService = huespedService;
    }

    private int IdUsuarioActual
    {
        get { return (UsuarioIdentidad.De(User)).IdUsuario; }
    }

    public async Task<ActionResult> Index(RolUsuario? rol)
    {
        var todos = (await _usuarioService.ListarAsync()).ToList();
        ViewBag.Conteos = todos.GroupBy(u => u.Rol).ToDictionary(g => g.Key, g => g.Count());
        ViewBag.Rol = rol;
        ViewBag.IdUsuarioActual = IdUsuarioActual;
        ViewBag.Huespedes = (await _huespedService.ListarAsync()).ToDictionary(h => h.IdHuesped, h => TextoHelper.Titulo(h.Nombre));
        return View(todos.Where(u => !rol.HasValue || u.Rol == rol.Value).ToList());
    }

    public async Task<ActionResult> Crear()
    {
        await CargarListasAsync(null);
        return View(new UsuarioViewModel { Rol = RolUsuario.Recepcionista });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<ActionResult> Crear(UsuarioViewModel vm)
    {
        if (string.IsNullOrEmpty(vm.ClaveTemporal))
            ModelState.AddModelError("ClaveTemporal", "Indique una contraseña temporal.");

        if (ModelState.IsValid && await EjecutarAsync(async () => await _usuarioService.CrearAsync(ToDto(vm), vm.ClaveTemporal)))
        {
            Exito("Usuario " + vm.NombreUsuario.Trim().ToLower() + " creado. Deberá cambiar la contraseña en su primer ingreso.");
            return RedirectToAction("Index");
        }
        vm.ClaveTemporal = null;
        await CargarListasAsync(null);
        return View(vm);
    }

    public async Task<ActionResult> Editar(int id)
    {
        try
        {
            var u = await _usuarioService.ObtenerPorIdAsync(id);
            await CargarListasAsync(u.IdUsuario);
            ViewBag.EsUsuarioActual = u.IdUsuario == IdUsuarioActual;
            return View(new UsuarioViewModel
            {
                IdUsuario = u.IdUsuario,
                NombreUsuario = u.NombreUsuario,
                Nombre = u.Nombre,
                Correo = u.Correo,
                Rol = u.Rol,
                IdHuesped = u.IdHuesped,
                Activo = u.Activo
            });
        }
        catch (BusinessException ex) { Error(ex.Message); return RedirectToAction("Index"); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<ActionResult> Editar(UsuarioViewModel vm)
    {
        ModelState.Remove("ClaveTemporal");
        if (ModelState.IsValid && await EjecutarAsync(async () => await _usuarioService.ActualizarAsync(ToDto(vm), IdUsuarioActual)))
        {
            Exito("Usuario actualizado.");
            return RedirectToAction("Index");
        }
        await CargarListasAsync(vm.IdUsuario);
        ViewBag.EsUsuarioActual = vm.IdUsuario == IdUsuarioActual;
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<ActionResult> CambiarEstado(int id)
    {
        await EjecutarConMensajeAsync(async () =>
        {
            var u = await _usuarioService.ObtenerPorIdAsync(id);
            if (u.Activo) await _usuarioService.DesactivarAsync(id, IdUsuarioActual);
            else await _usuarioService.ActivarAsync(id);
        }, "Estado del usuario actualizado.");
        return RedirectToAction("Index");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<ActionResult> RestablecerClave(int id, string claveTemporal)
    {
        await EjecutarConMensajeAsync(async () => await _usuarioService.RestablecerClaveAsync(id, claveTemporal),
            "Contraseña restablecida. El usuario deberá cambiarla al iniciar sesión.");
        return RedirectToAction("Editar", new { id });
    }

    private async Task CargarListasAsync(int? idUsuario)
    {
        ViewBag.Roles = Enum.GetValues(typeof(RolUsuario)).Cast<RolUsuario>()
            .Select(r => new SelectListItem { Value = r.ToString(), Text = Roles.Descripcion(r) }).ToList();

        // Huespedes sin cuenta (o el ya vinculado a este usuario)
        var vinculados = (await _usuarioService.ListarAsync())
            .Where(u => u.IdHuesped.HasValue && u.IdUsuario != idUsuario)
            .Select(u => u.IdHuesped.Value).ToList();
        ViewBag.Huespedes = (await _huespedService.ListarAsync())
            .Where(h => !vinculados.Contains(h.IdHuesped))
            .OrderBy(h => h.Nombre)
            .Select(h => new SelectListItem { Value = h.IdHuesped.ToString(), Text = TextoHelper.Titulo(h.Nombre) + " — " + h.Documento })
            .ToList();
    }

    private static UsuarioDto ToDto(UsuarioViewModel vm)
    {
        return new UsuarioDto
        {
            IdUsuario = vm.IdUsuario,
            NombreUsuario = vm.NombreUsuario,
            Nombre = vm.Nombre,
            Correo = vm.Correo,
            Rol = vm.Rol ?? RolUsuario.Recepcionista,
            IdHuesped = vm.Rol == RolUsuario.Huesped ? vm.IdHuesped : null
        };
    }
}
