using HotelManager.Domain.Entities;

namespace HotelManager.Domain.Repositorios;

public interface ITarifaRepository : IBaseRepository<Tarifa>
{
    /// <summary>Tarifa aplicable a una habitacion en una fecha (RN-013).</summary>
    Task<Tarifa> GetVigenteAsync(int idHabitacion, DateTime fecha);
    Task<IReadOnlyList<Tarifa>> GetByHabitacionAsync(int idHabitacion);
}
