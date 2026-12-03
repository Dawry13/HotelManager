using HotelManager.Domain.Entities;

namespace HotelManager.Domain.Repositorios;

public interface IHabitacionRepository : IBaseRepository<Habitacion>
{
    Task<IReadOnlyList<Habitacion>> GetByPisoAsync(int idPiso);
    Task<IReadOnlyList<Habitacion>> GetByHotelAsync(int idHotel);
    Task<bool> ExisteNumeroEnHotelAsync(int idHotel, string numero, int? excluirIdHabitacion = null);
}
