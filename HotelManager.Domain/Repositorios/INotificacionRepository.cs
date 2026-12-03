using HotelManager.Domain.Entities;
using HotelManager.Domain.Enums;

namespace HotelManager.Domain.Repositorios;

public interface INotificacionRepository : IBaseRepository<Notificacion>
{
    Task<IReadOnlyList<Notificacion>> GetByReservaAsync(int idReserva);
    Task<IReadOnlyList<Notificacion>> GetPorEstadoAsync(EstadoNotificacion estado);
    Task<int> ContarPorEstadoAsync(EstadoNotificacion estado);
    /// <summary>RF-015: registra si el envio fue exitoso o fallido.</summary>
    Task<bool> RegistrarResultadoAsync(int idNotificacion, EstadoNotificacion estado, string detalleError);
}
