using HotelManager.Domain.Entities;

namespace HotelManager.Domain.Repositorios
{
    public interface IHotelRepository : IBaseRepository<Hotel>
    {
        Hotel GetConPisos(int idHotel);
        bool ExisteNombre(string nombre, int? excluirIdHotel = null);
    }
}
