using Microsoft.AspNetCore.Mvc.Filters;
using Roles = HotelManager.Business.Seguridad.Roles;

namespace HotelManager.Web.Infrastructure;

/// <summary>
/// Carga los datos comunes del layout (usuario conectado, notificaciones y solicitudes pendientes)
/// antes de mostrar cualquier vista.
/// </summary>
public sealed class LayoutDataFilter(
    INotificacionService notificaciones,
    SolicitudesPendientes solicitudes,
    ILogger<LayoutDataFilter> logger) : IAsyncResultFilter
{
    public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        if (context.Result is ViewResult && context.Controller is Controller controlador)
            await CargarAsync(controlador.ViewBag, context.HttpContext.User);

        await next();
    }

    private async Task CargarAsync(dynamic viewBag, System.Security.Claims.ClaimsPrincipal usuario)
    {
        var identidad = UsuarioIdentidad.De(usuario);

        string nombre = identidad != null ? TextoHelper.Titulo(identidad.Nombre) : "Invitado";
        viewBag.UsuarioNombre = nombre;
        viewBag.UsuarioRol = identidad != null ? DescripcionRol(identidad.Rol) : "";
        viewBag.UsuarioIniciales = ContextoHotel.Iniciales(nombre);

        viewBag.NotificacionesPendientes = 0;
        viewBag.SolicitudesTotal = 0;
        viewBag.Solicitudes = new List<SolicitudPendiente>();

        // Administrador y Recepcionista: solicitudes de reserva de huespedes por aprobar (campana).
        var esPersonal = usuario.IsInRole(Roles.Administrador) || usuario.IsInRole(Roles.Recepcionista);
        if (esPersonal)
        {
            try
            {
                var (total, lista) = await solicitudes.CargarAsync(6);
                viewBag.SolicitudesTotal = total;
                viewBag.Solicitudes = lista;
            }
            catch (Exception ex)
            {
                // Si la base de datos no responde, la campana se muestra vacia.
                logger.LogWarning(ex, "No se pudieron cargar las solicitudes pendientes");
            }
        }

        if (!esPersonal && !usuario.IsInRole(Roles.ServicioNotificacion)) return;

        try
        {
            viewBag.NotificacionesPendientes = await notificaciones.ContarPendientesAsync();
        }
        catch (Exception ex)
        {
            // Si la base de datos no responde, el layout se muestra sin el contador.
            logger.LogWarning(ex, "No se pudo contar las notificaciones pendientes");
        }
    }

    private static string DescripcionRol(string rol) => rol switch
    {
        Roles.Administrador => "Administrador",
        Roles.Recepcionista => "Recepcionista",
        Roles.Huesped => "Huésped",
        Roles.ServicioNotificacion => "Servicio de notificaciones",
        _ => rol
    };
}
