using HotelManager.Domain.Entities;

namespace HotelManager.Domain.Repositorios;

public interface IBloqueRepository : IBaseRepository<Bloque>
{
    Task<IReadOnlyList<Bloque>> GetByHotelAsync(int idHotel);
    Task<bool> ExisteCodigoAsync(int idHotel, string codigo, int? excluirIdBloque = null);
    Task<int> ContarPisosAsync(int idBloque);
}
