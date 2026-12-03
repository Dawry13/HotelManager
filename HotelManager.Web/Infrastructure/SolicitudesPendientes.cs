namespace HotelManager.Web.Infrastructure;

/// <summary>Solicitud de reserva hecha por un huesped que espera aprobacion del personal.</summary>
public sealed class SolicitudPendiente
{
    public int IdReserva { get; set; }
    public string Huesped { get; set; }
    public string Hotel { get; set; }
    public string Habitacion { get; set; }
    public DateTime Entrada { get; set; }
    public DateTime Salida { get; set; }
    public int Personas { get; set; }
    public decimal Costo { get; set; }
}

/// <summary>
/// Avisos para Administrador y Recepcionista: las reservas en estado Pendiente son
/// solicitudes de huespedes que deben aprobarse. Se muestran en la campana de la barra superior.
/// </summary>
public sealed class SolicitudesPendientes(
    IReservaService reservas,
    IHotelService hoteles,
    IBloqueService bloques,
    IPisoService pisos,
    IHabitacionService habitaciones,
    ITipoHabitacionService tipos,
    IHuespedService huespedes)
{
    /// <summary>Total de solicitudes y las mas recientes (hasta <paramref name="maximo"/>).</summary>
    public async Task<(int Total, List<SolicitudPendiente> Recientes)> CargarAsync(int maximo)
    {
        var pendientes = (await reservas.ListarAsync())
            .Where(r => string.Equals(r.Estado, "Pendiente", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(r => r.Id)
            .ToList();
        if (pendientes.Count == 0) return (0, []);

        var ctx = await ContextoHotel.CargarAsync(hoteles, bloques, pisos, habitaciones, tipos, huespedes);

        var lista = pendientes.Take(maximo).Select(r => new SolicitudPendiente
        {
            IdReserva = r.Id,
            Huesped = ctx.Huesped(r.HuespedId),
            Hotel = ctx.HotelDeHabitacion(r.HabitacionId),
            Habitacion = ctx.NumeroHabitacion(r.HabitacionId),
            Entrada = r.FechaEntrada,
            Salida = r.FechaSalida,
            Personas = r.CantidadHuespedes,
            Costo = r.CostoTotal
        }).ToList();

        return (pendientes.Count, lista);
    }

    /// <summary>Solo el total y el id mas reciente (para la consulta periodica de la campana).</summary>
    public async Task<(int Total, int UltimoId)> ResumenAsync()
    {
        var ids = (await reservas.ListarAsync())
            .Where(r => string.Equals(r.Estado, "Pendiente", StringComparison.OrdinalIgnoreCase))
            .Select(r => r.Id)
            .ToList();
        return (ids.Count, ids.Count == 0 ? 0 : ids.Max());
    }
}

/// <summary>Estado del arranque de la aplicacion (lo muestra la pagina de error).</summary>
public static class EstadoAplicacion
{
    /// <summary>Mensaje del ultimo error al preparar la base de datos (null si todo fue bien).</summary>
    public static string ErrorBaseDatos { get; set; }
}

public static class PeticionExtensions
{
    /// <summary>Ruta y consulta de la peticion actual (equivale a Request.RawUrl de System.Web).</summary>
    public static string UrlActual(this HttpRequest request) => $"{request.PathBase}{request.Path}{request.QueryString}";
}
