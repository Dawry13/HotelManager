using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Roles = HotelManager.Business.Seguridad.Roles;

namespace HotelManager.Web.Infrastructure;

/// <summary>Datos del usuario autenticado (RNF-001), leidos de los claims de la cookie de sesion.</summary>
public sealed record UsuarioIdentidad(string Name, int IdUsuario, int? IdHuesped, string Nombre, string Rol, bool DebeCambiarClave)
{
    private const string ClaimIdHuesped = "hm:id_huesped";
    private const string ClaimNombre = "hm:nombre";
    private const string ClaimDebeCambiar = "hm:debe_cambiar_clave";

    /// <summary>Usuario de la peticion, o null si no inicio sesion.</summary>
    public static UsuarioIdentidad De(ClaimsPrincipal usuario)
    {
        if (usuario?.Identity?.IsAuthenticated != true) return null;

        var idHuesped = usuario.FindFirstValue(ClaimIdHuesped);
        return new UsuarioIdentidad(
            usuario.Identity.Name,
            int.Parse(usuario.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0"),
            string.IsNullOrEmpty(idHuesped) ? null : int.Parse(idHuesped),
            usuario.FindFirstValue(ClaimNombre),
            usuario.FindFirstValue(ClaimTypes.Role),
            usuario.FindFirstValue(ClaimDebeCambiar) == "1");
    }

    internal ClaimsPrincipal ComoPrincipal()
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.Name, Name),
            new(ClaimTypes.NameIdentifier, IdUsuario.ToString()),
            new(ClaimTypes.Role, Rol),
            new(ClaimNombre, Nombre ?? string.Empty),
            new(ClaimDebeCambiar, DebeCambiarClave ? "1" : "0")
        };
        if (IdHuesped.HasValue) claims.Add(new Claim(ClaimIdHuesped, IdHuesped.Value.ToString()));

        return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
    }
}

/// <summary>
/// Inicio y cierre de sesion con la autenticacion por cookies de ASP.NET Core.
/// La cookie va cifrada y firmada con Data Protection, es HttpOnly, dura 8 horas y se renueva
/// mientras el usuario la usa (configurado en Program.cs).
/// </summary>
public static class Autenticacion
{
    public static Task IniciarSesionAsync(HttpContext contexto, UsuarioDto usuario)
        => Emitir(contexto, new UsuarioIdentidad(usuario.NombreUsuario, usuario.IdUsuario, usuario.IdHuesped,
            usuario.Nombre, Roles.Nombre(usuario.Rol), usuario.DebeCambiarClave));

    /// <summary>Actualiza la cookie (por ejemplo, despues de cambiar la clave).</summary>
    public static Task RenovarAsync(HttpContext contexto, UsuarioIdentidad id, bool debeCambiarClave)
        => Emitir(contexto, id with { DebeCambiarClave = debeCambiarClave });

    public static Task CerrarSesionAsync(HttpContext contexto)
        => contexto.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

    private static Task Emitir(HttpContext contexto, UsuarioIdentidad id)
        => contexto.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, id.ComoPrincipal());
}
