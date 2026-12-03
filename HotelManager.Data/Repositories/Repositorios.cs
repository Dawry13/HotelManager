using HotelManager.Data.Persistencia;
using HotelManager.Domain.Entities;
using HotelManager.Domain.Enums;
using HotelManager.Domain.Repositorios;
using Microsoft.EntityFrameworkCore;

namespace HotelManager.Data.Repositories;

// Adaptadores EF Core de los puertos definidos en HotelManager.Domain.Repositorios.
// Las consultas LINQ se traducen a SQL parametrizado (sin SQL escrito a mano).

public sealed class HotelRepository(HotelManagerDbContext db) : RepositorioEf<Hotel>(db), IHotelRepository
{
    protected override IQueryable<Hotel> Ordenar(IQueryable<Hotel> c) => c.OrderBy(h => h.Nombre);

    public Task<bool> ExisteNombreAsync(string nombre, int? excluirIdHotel = null)
        => Set.AnyAsync(h => h.Nombre == nombre && (excluirIdHotel == null || h.IdHotel != excluirIdHotel));
}

public sealed class BloqueRepository(HotelManagerDbContext db) : RepositorioEf<Bloque>(db), IBloqueRepository
{
    protected override IQueryable<Bloque> Ordenar(IQueryable<Bloque> c) => c.OrderBy(b => b.IdHotel).ThenBy(b => b.Codigo);

    public async Task<IReadOnlyList<Bloque>> GetByHotelAsync(int idHotel)
        => await Set.Where(b => b.IdHotel == idHotel).OrderBy(b => b.Codigo).ToListAsync();

    public Task<bool> ExisteCodigoAsync(int idHotel, string codigo, int? excluirIdBloque = null)
        => Set.AnyAsync(b => b.IdHotel == idHotel && b.Codigo == codigo
                             && (excluirIdBloque == null || b.IdBloque != excluirIdBloque));

    public Task<int> ContarPisosAsync(int idBloque)
        => Db.Pisos.CountAsync(p => p.IdBloque == idBloque);
}

public sealed class PisoRepository(HotelManagerDbContext db) : RepositorioEf<Piso>(db), IPisoRepository
{
    protected override IQueryable<Piso> Ordenar(IQueryable<Piso> c)
        => c.OrderBy(p => p.IdHotel).ThenBy(p => p.IdBloque).ThenBy(p => p.Numero);

    public async Task<IReadOnlyList<Piso>> GetByHotelAsync(int idHotel)
        => await Set.Where(p => p.IdHotel == idHotel).OrderBy(p => p.IdBloque).ThenBy(p => p.Numero).ToListAsync();

    public async Task<IReadOnlyList<Piso>> GetByBloqueAsync(int idBloque)
        => await Set.Where(p => p.IdBloque == idBloque).OrderBy(p => p.Numero).ToListAsync();

    /// <summary>
    /// RN-002/RN-003: no pueden existir dos pisos activos con el mismo numero en un hotel
    /// (la base de datos lo garantiza ademas con el indice ux_pisos_hotel_numero_activo).
    /// </summary>
    public Task<bool> ExisteNumeroActivoAsync(int idHotel, int numero, int? excluirIdPiso = null)
        => Set.AnyAsync(p => p.IdHotel == idHotel && p.Numero == numero && p.Estado == true
                             && (excluirIdPiso == null || p.IdPiso != excluirIdPiso));

    public Task<int> ContarHabitacionesAsync(int idPiso)
        => Db.Habitaciones.CountAsync(h => h.IdPiso == idPiso);
}

public sealed class TipoHabitacionRepository(HotelManagerDbContext db) : RepositorioEf<TipoHabitacion>(db), ITipoHabitacionRepository
{
    protected override IQueryable<TipoHabitacion> Ordenar(IQueryable<TipoHabitacion> c) => c.OrderBy(t => t.Nombre);

    public Task<bool> ExisteNombreAsync(string nombre, int? excluirIdTipo = null)
        => Set.AnyAsync(t => t.Nombre == nombre && (excluirIdTipo == null || t.IdTipoHabitacion != excluirIdTipo));

    public Task<int> ContarHabitacionesAsync(int idTipoHabitacion)
        => Db.Habitaciones.CountAsync(h => h.IdTipoHabitacion == idTipoHabitacion);
}

public sealed class HabitacionRepository(HotelManagerDbContext db) : RepositorioEf<Habitacion>(db), IHabitacionRepository
{
    protected override IQueryable<Habitacion> Ordenar(IQueryable<Habitacion> c)
        => c.OrderBy(h => EF.Property<int>(h, HotelManagerDbContext.IdHotelDeHabitacion)).ThenBy(h => h.Numero);

    public async Task<IReadOnlyList<Habitacion>> GetByPisoAsync(int idPiso)
        => await Set.Where(h => h.IdPiso == idPiso).OrderBy(h => h.Numero).ToListAsync();

    public async Task<IReadOnlyList<Habitacion>> GetByHotelAsync(int idHotel)
        => await Set.Where(h => EF.Property<int>(h, HotelManagerDbContext.IdHotelDeHabitacion) == idHotel)
                    .OrderBy(h => h.Numero).ToListAsync();

    /// <summary>RN-005: uq_habitaciones_hotel_numero.</summary>
    public Task<bool> ExisteNumeroEnHotelAsync(int idHotel, string numero, int? excluirIdHabitacion = null)
        => Set.AnyAsync(h => EF.Property<int>(h, HotelManagerDbContext.IdHotelDeHabitacion) == idHotel
                             && h.Numero == numero
                             && (excluirIdHabitacion == null || h.IdHabitacion != excluirIdHabitacion));

    // id_hotel se toma del piso: la fk compuesta (id_piso, id_hotel) exige que coincidan.
    protected override async Task PrepararAsync(Habitacion entity)
    {
        var idHotel = await Db.Pisos.Where(p => p.IdPiso == entity.IdPiso).Select(p => p.IdHotel).FirstOrDefaultAsync();
        Db.Entry(entity).Property(HotelManagerDbContext.IdHotelDeHabitacion).CurrentValue = idHotel;
    }
}

public sealed class HuespedRepository(HotelManagerDbContext db) : RepositorioEf<Huesped>(db), IHuespedRepository
{
    public Task<Huesped> GetByDocumentoAsync(string documento)
        => Set.FirstOrDefaultAsync(h => h.Documento == documento);
}

public sealed class TarifaRepository(HotelManagerDbContext db) : RepositorioEf<Tarifa>(db), ITarifaRepository
{
    // RN-013: la vigente mas reciente. Devuelve null si no hay; quien llama usa la tarifa base de la habitacion.
    public Task<Tarifa> GetVigenteAsync(int idHabitacion, DateTime fecha)
    {
        var dia = fecha.Date;
        return Set.Where(t => t.IdHabitacion == idHabitacion && t.FechaInicio <= dia && (t.FechaFin == null || t.FechaFin >= dia))
                  .OrderByDescending(t => t.FechaInicio)
                  .FirstOrDefaultAsync();
    }

    public async Task<IReadOnlyList<Tarifa>> GetByHabitacionAsync(int idHabitacion)
        => await Set.Where(t => t.IdHabitacion == idHabitacion).OrderByDescending(t => t.FechaInicio).ToListAsync();
}

public sealed class NotificacionRepository(HotelManagerDbContext db) : RepositorioEf<Notificacion>(db), INotificacionRepository
{
    protected override IQueryable<Notificacion> Ordenar(IQueryable<Notificacion> c) => c.OrderByDescending(n => n.Fecha);

    public async Task<IReadOnlyList<Notificacion>> GetByReservaAsync(int idReserva)
        => await Set.Where(n => n.IdReserva == idReserva).OrderByDescending(n => n.Fecha).ToListAsync();

    public async Task<IReadOnlyList<Notificacion>> GetPorEstadoAsync(EstadoNotificacion estado)
        => await Set.Where(n => n.Estado == estado).OrderBy(n => n.Fecha).ToListAsync();

    public Task<int> ContarPorEstadoAsync(EstadoNotificacion estado)
        => Set.CountAsync(n => n.Estado == estado);

    public async Task<bool> RegistrarResultadoAsync(int idNotificacion, EstadoNotificacion estado, string detalleError)
    {
        var notificacion = await Set.FindAsync(idNotificacion);
        if (notificacion is null) return false;
        notificacion.Estado = estado;
        notificacion.DetalleError = detalleError;
        await Db.SaveChangesAsync();
        return true;
    }
}

public sealed class UsuarioRepository(HotelManagerDbContext db) : RepositorioEf<Usuario>(db), IUsuarioRepository
{
    protected override IQueryable<Usuario> Ordenar(IQueryable<Usuario> c) => c.OrderBy(u => u.Rol).ThenBy(u => u.NombreUsuario);

    public Task<Usuario> GetByNombreUsuarioAsync(string nombreUsuario)
    {
        var nombre = (nombreUsuario ?? string.Empty).Trim();
        return Set.FirstOrDefaultAsync(u => u.NombreUsuario == nombre);
    }

    public Task<Usuario> GetByHuespedAsync(int idHuesped)
        => Set.FirstOrDefaultAsync(u => u.IdHuesped == idHuesped);

    public Task<bool> ExisteNombreUsuarioAsync(string nombreUsuario, int? excluirIdUsuario = null)
        => Set.AnyAsync(u => u.NombreUsuario == nombreUsuario && (excluirIdUsuario == null || u.IdUsuario != excluirIdUsuario));

    public Task<int> ContarAdministradoresActivosAsync(int? excluirIdUsuario = null)
        => Set.CountAsync(u => u.Rol == RolUsuario.Administrador && u.Estado == true
                               && (excluirIdUsuario == null || u.IdUsuario != excluirIdUsuario));

    public Task RegistrarAccesoAsync(int idUsuario)
        => Set.Where(u => u.IdUsuario == idUsuario)
              .ExecuteUpdateAsync(s => s.SetProperty(u => u.UltimoAcceso, DateTime.Now));

    public Task CambiarClaveAsync(int idUsuario, string claveHash, bool debeCambiarClave)
        => Set.Where(u => u.IdUsuario == idUsuario)
              .ExecuteUpdateAsync(s => s.SetProperty(u => u.ClaveHash, claveHash)
                                        .SetProperty(u => u.DebeCambiarClave, debeCambiarClave));
}

public sealed class HistorialReservaRepository(HotelManagerDbContext db) : IHistorialReservaRepository
{
    public async Task<IReadOnlyList<HistorialReserva>> GetByReservaAsync(int idReserva)
        => await db.HistorialReservas.AsNoTracking()
                   .Where(h => h.IdReserva == idReserva)
                   .OrderByDescending(h => h.FechaCambio).ThenByDescending(h => h.IdHistorial)
                   .ToListAsync();

    public async Task<IReadOnlyList<HistorialReserva>> GetEntreAsync(DateTime? desde, DateTime? hasta)
    {
        var consulta = db.HistorialReservas.AsNoTracking();
        if (desde.HasValue) consulta = consulta.Where(h => h.FechaCambio >= desde.Value.Date);
        if (hasta.HasValue) consulta = consulta.Where(h => h.FechaCambio < hasta.Value.Date.AddDays(1));
        return await consulta.OrderByDescending(h => h.FechaCambio).ToListAsync();
    }
}
