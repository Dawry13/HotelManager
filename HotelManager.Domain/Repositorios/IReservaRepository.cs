using HotelManager.Domain.Entities;

namespace HotelManager.Domain.Repositorios;

/// <summary>
/// Puerto de persistencia de reservas. Lo define el dominio (lo que necesita) y lo
/// implementa la capa Data (como lo guarda). Solo expone consultas: las reglas
/// (solapamiento, estados, costo) se evaluan en la entidad <see cref="Reserva"/>.
/// Cada alta o cambio deja su registro en el historial dentro de la misma transaccion.
/// </summary>
public interface IReservaRepository : IBaseRepository<Reserva>
{
    Task<IReadOnlyList<Reserva>> GetByHuespedAsync(int idHuesped);

    /// <summary>
    /// Reservas de la habitacion cuya salida es posterior a <paramref name="desde"/>.
    /// Es solo un filtro de rendimiento: el dominio decide cuales bloquean (RN-010/RN-012).
    /// </summary>
    Task<IReadOnlyList<Reserva>> GetVigentesPorHabitacionAsync(int idHabitacion, DateTime desde);
}
