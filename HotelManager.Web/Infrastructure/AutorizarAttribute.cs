using Microsoft.AspNetCore.Mvc.Filters;

namespace HotelManager.Web.Infrastructure;

/// <summary>
/// RNF-001: solo usuarios autenticados y con el rol indicado pueden ejecutar la accion.
///  - Registrado como filtro global: exige iniciar sesion en toda la aplicacion (salvo [AllowAnonymous]).
///  - En controladores/acciones: [Autorizar(Roles.Administrador, Roles.Recepcionista)].
/// Sin sesion -> pantalla de inicio de sesion. Con sesion pero sin permiso -> "Acceso denegado".
/// Si el usuario debe cambiar su clave, se le lleva a esa pantalla antes de continuar.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class AutorizarAttribute(params string[] roles) : Attribute, IAuthorizationFilter
{
    public IReadOnlyList<string> Roles { get; } = roles;

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        if (context.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any())
            return;

        var usuario = context.HttpContext.User;
        var autenticado = usuario.Identity?.IsAuthenticated == true;

        if (!autenticado || (Roles.Count > 0 && !Roles.Any(usuario.IsInRole)))
        {
            context.Result = Denegar(context, autenticado);
            return;
        }

        // Obligar a cambiar la clave temporal antes de usar el sistema.
        var identidad = UsuarioIdentidad.De(usuario);
        if (identidad is { DebeCambiarClave: true })
        {
            var controlador = (string)context.RouteData.Values["controller"];
            var accion = (string)context.RouteData.Values["action"];
            var permitido = controlador == "Cuenta" && accion is "CambiarClave" or "Salir";
            if (!permitido)
                context.Result = new RedirectToActionResult("CambiarClave", "Cuenta", null);
        }
    }

    private static IActionResult Denegar(AuthorizationFilterContext context, bool autenticado)
    {
        var request = context.HttpContext.Request;
        var esAjax = request.Headers.XRequestedWith == "XMLHttpRequest"
                     || request.Headers.Accept.ToString().Contains("application/json", StringComparison.OrdinalIgnoreCase);

        if (esAjax)
            return new StatusCodeResult(autenticado ? StatusCodes.Status403Forbidden : StatusCodes.Status401Unauthorized);

        return autenticado
            ? new RedirectToActionResult("AccesoDenegado", "Cuenta", null)
            : new RedirectToActionResult("Login", "Cuenta", new { returnUrl = request.UrlActual() });
    }
}
