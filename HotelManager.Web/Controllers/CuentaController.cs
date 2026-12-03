using HotelManager.Business.Dtos;
using HotelManager.Business.Interfaces;
using HotelManager.Business.Seguridad;
using HotelManager.Web.Infrastructure;
using HotelManager.Web.Models;

namespace HotelManager.Web.Controllers;

/// <summary>RNF-001: inicio y cierre de sesion, registro de huespedes y cambio de contrasena.</summary>
public class CuentaController : BaseController
{
    private readonly IUsuarioService _usuarioService;

    public CuentaController(IUsuarioService usuarioService)
    {
        _usuarioService = usuarioService;
    }

    [AllowAnonymous]
    public ActionResult Login(string returnUrl)
    {
        if (User.Identity.IsAuthenticated) return RedirigirSegunRol(UsuarioIdentidad.De(User), returnUrl);
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<ActionResult> Login(LoginViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);

        UsuarioDto usuario = null;
        if (!await EjecutarAsync(async () => usuario = await _usuarioService.AutenticarAsync(vm.Usuario, vm.Clave)))
        {
            vm.Clave = null;
            return View(vm);
        }

        await Autenticacion.IniciarSesionAsync(HttpContext, usuario);
        if (usuario.DebeCambiarClave)
            return RedirectToAction("CambiarClave");

        return RedirigirSegunRol(Roles.Nombre(usuario.Rol), vm.ReturnUrl);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<ActionResult> Salir()
    {
        await Autenticacion.CerrarSesionAsync(HttpContext);
        Exito("Sesión cerrada. ¡Vuelva pronto!");
        return RedirectToAction("Index", "Explorar");
    }

    // ACT-003: el huesped crea su cuenta al momento de solicitar una reserva.
    [AllowAnonymous]
    public ActionResult Registro(string returnUrl)
    {
        if (User.Identity.IsAuthenticated) return RedirigirSegunRol(UsuarioIdentidad.De(User), returnUrl);
        return View(new RegistroHuespedViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<ActionResult> Registro(RegistroHuespedViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);

        UsuarioDto usuario = null;
        var huesped = new HuespedDto
        {
            Nombre = vm.Nombre,
            Documento = vm.Documento,
            Telefono = string.IsNullOrWhiteSpace(vm.Telefono) ? null : vm.Telefono,
            Correo = vm.Correo
        };
        if (!await EjecutarAsync(async () => usuario = await _usuarioService.RegistrarHuespedAsync(huesped, vm.Usuario, vm.Clave)))
        {
            vm.Clave = vm.ConfirmarClave = null;
            return View(vm);
        }

        await Autenticacion.IniciarSesionAsync(HttpContext, usuario);
        Exito("¡Bienvenido! Su cuenta fue creada. Ya puede solicitar reservas.");
        return RedirigirSegunRol(Roles.Huesped, vm.ReturnUrl);
    }

    public ActionResult CambiarClave()
    {
        var id = UsuarioIdentidad.De(User);
        return View(new CambiarClaveViewModel { Obligatorio = id.DebeCambiarClave });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<ActionResult> CambiarClave(CambiarClaveViewModel vm)
    {
        var id = UsuarioIdentidad.De(User);
        vm.Obligatorio = id.DebeCambiarClave;
        if (!ModelState.IsValid) return View(vm);

        if (!await EjecutarAsync(async () => await _usuarioService.CambiarClaveAsync(id.IdUsuario, vm.ClaveActual, vm.ClaveNueva)))
            return View(new CambiarClaveViewModel { Obligatorio = vm.Obligatorio });

        await Autenticacion.RenovarAsync(HttpContext, id, false);
        Exito("Contraseña actualizada.");
        return RedirigirSegunRol(id, null);
    }

    [AllowAnonymous]
    public ActionResult AccesoDenegado()
    {
        Response.StatusCode = 403;
        return View();
    }

    private ActionResult RedirigirSegunRol(UsuarioIdentidad id, string returnUrl)
    {
        return RedirigirSegunRol(id != null ? id.Rol : null, returnUrl);
    }

    private ActionResult RedirigirSegunRol(string rol, string returnUrl)
    {
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) && !returnUrl.StartsWith("/Cuenta"))
            return Redirect(returnUrl);

        switch (rol)
        {
            case Roles.Huesped: return RedirectToAction("Index", "Explorar");
            case Roles.ServicioNotificacion: return RedirectToAction("Index", "Notificaciones");
            default: return RedirectToAction("Index", "Home");
        }
    }
}
