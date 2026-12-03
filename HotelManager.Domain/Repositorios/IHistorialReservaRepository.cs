using HotelManager.Domain.Entities;

namespace HotelManager.Domain.Repositorios;

/// <summary>Historial de auditoria de reservas: solo lectura (lo escribe el repositorio de reservas).</summary>
public interface IHistorialReservaRepository
{
    Task<IReadOnlyList<HistorialReserva>> GetByReservaAsync(int idReserva);
    Task<IReadOnlyList<HistorialReserva>> GetEntreAsync(DateTime? desde, DateTime? hasta);
}
