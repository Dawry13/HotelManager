using HotelManager.Domain.Entities;

namespace HotelManager.Domain.Repositorios;

public interface IPisoRepository : IBaseRepository<Piso>
{
    Task<IReadOnlyList<Piso>> GetByHotelAsync(int idHotel);
    Task<IReadOnlyList<Piso>> GetByBloqueAsync(int idBloque);
    /// <summary>RN-002: numero de piso activo unico dentro del hotel.</summary>
    Task<bool> ExisteNumeroActivoAsync(int idHotel, int numero, int? excluirIdPiso = null);
    Task<int> ContarHabitacionesAsync(int idPiso);
}
