using HotelManager.Domain.Entities;

namespace HotelManager.Domain.Repositorios;

public interface IHotelRepository : IBaseRepository<Hotel>
{
    Task<bool> ExisteNombreAsync(string nombre, int? excluirIdHotel = null);
}
