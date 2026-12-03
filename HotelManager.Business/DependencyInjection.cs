using HotelManager.Business.Correo;
using HotelManager.Business.Interfaces;
using HotelManager.Business.Services;
using HotelManager.Domain.Tiempo;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace HotelManager.Business;

/// <summary>
/// Registro de la capa de negocio. NO registra repositorios ni conoce HotelManager.Data:
/// los casos de uso dependen de los puertos del dominio (HotelManager.Domain.Repositorios)
/// y la raiz de composicion (Web / API) elige la implementacion, p. ej. AddPersistenciaSql().
/// </summary>
public static class DependencyInjection
{
    /// <param name="configuracion">Configuracion de la aplicacion (lee la seccion "Correo").</param>
    /// <param name="raizAplicacion">Carpeta raiz para resolver rutas relativas (p. ej. Correo:Carpeta).</param>
    public static IServiceCollection AddHotelManager(this IServiceCollection services, IConfiguration configuracion, string raizAplicacion)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuracion);

        services.AddOptions<OpcionesCorreo>()
            .Bind(configuracion.GetSection(OpcionesCorreo.Seccion))
            .PostConfigure(o => o.ResolverCarpeta(raizAplicacion))
            .Validate(o => !o.UsarSmtp || !string.IsNullOrWhiteSpace(o.Servidor), "Correo:Servidor es obligatorio en modo Smtp.")
            .ValidateOnStart();

        services.AddSingleton<IReloj, RelojSistema>();
        services.AddSingleton<IEnviadorCorreo, EnviadorCorreoMailKit>();

        services.AddScoped<IHotelService, HotelService>();
        services.AddScoped<IPisoService, PisoService>();
        services.AddScoped<IHabitacionService, HabitacionService>();
        services.AddScoped<IHuespedService, HuespedService>();
        services.AddScoped<IReservaService, ReservaService>();
        services.AddScoped<IDisponibilidadService, DisponibilidadService>();
        services.AddScoped<IHistorialReservaService, HistorialReservaService>();
        services.AddScoped<INotificacionService, NotificacionService>();
        services.AddScoped<ITarifaService, TarifaService>();
        services.AddScoped<IBloqueService, BloqueService>();
        services.AddScoped<ITipoHabitacionService, TipoHabitacionService>();
        services.AddScoped<IReporteService, ReporteService>();
        services.AddScoped<IUsuarioService, UsuarioService>();

        return services;
    }
}
