using HotelManager.Data.Persistencia;
using HotelManager.Domain.Entities;
using HotelManager.Domain.Enums;
using HotelManager.Domain.Repositorios;
using Microsoft.EntityFrameworkCore;

namespace HotelManager.Data.Repositories;

/// <summary>
/// Adaptador EF Core del puerto <see cref="IReservaRepository"/>.
/// Cada alta o cambio de una reserva deja su registro en historial_reservas dentro de la
/// misma transaccion: nunca queda una reserva guardada sin su historial.
/// </summary>
public sealed class ReservaRepository(HotelManagerDbContext db) : RepositorioEf<Reserva>(db), IReservaRepository
{
    public async Task<IReadOnlyList<Reserva>> GetByHuespedAsync(int idHuesped)
        => await Set.Where(r => r.IdHuesped == idHuesped).OrderByDescending(r => r.Entrada).ToListAsync();

    // Filtro de rendimiento: trae solo las reservas que aun no terminan en esa fecha.
    // La decision de si bloquean o no (estado activo + cruce de noches) la toma el dominio.
    public async Task<IReadOnlyList<Reserva>> GetVigentesPorHabitacionAsync(int idHabitacion, DateTime desde)
    {
        var dia = desde.Date;
        return await Set.Where(r => r.IdHabitacion == idHabitacion && r.Salida > dia).ToListAsync();
    }

    public override async Task<int> AddAsync(Reserva entity)
    {
        await using var transaccion = await Db.Database.BeginTransactionAsync();

        Set.Add(entity);
        await Db.SaveChangesAsync();                       // genera id_reserva

        Db.HistorialReservas.Add(Historial(entity.IdReserva, anterior: null, entity.Estado));
        await Db.SaveChangesAsync();

        await transaccion.CommitAsync();
        return entity.IdReserva;
    }

    public override async Task<bool> UpdateAsync(Reserva entity)
    {
        // Estado antes del cambio: el valor original si la entidad esta rastreada, si no el de la base.
        var entry = Db.Entry(entity);
        EstadoReserva? anterior = entry.State == EntityState.Detached
            ? await Set.AsNoTracking().Where(r => r.IdReserva == entity.IdReserva).Select(r => (EstadoReserva?)r.Estado).FirstOrDefaultAsync()
            : entry.Property(r => r.Estado).OriginalValue;

        if (anterior is null) return false;               // la reserva no existe

        if (entry.State == EntityState.Detached) Set.Update(entity);
        Db.HistorialReservas.Add(Historial(entity.IdReserva, anterior, entity.Estado));
        await Db.SaveChangesAsync();                       // una sola transaccion: reserva + historial
        return true;
    }

    /// <summary>creacion | cancelacion | cambio_estado | modificacion (mismas acciones que el antiguo trigger).</summary>
    private static HistorialReserva Historial(int idReserva, EstadoReserva? anterior, EstadoReserva nuevo) => new()
    {
        IdReserva = idReserva,
        EstadoAnterior = anterior,
        EstadoNuevo = nuevo,
        Accion = anterior is null ? "creacion"
               : nuevo == EstadoReserva.Cancelada && anterior != EstadoReserva.Cancelada ? "cancelacion"
               : nuevo != anterior ? "cambio_estado"
               : "modificacion"
    };
}
