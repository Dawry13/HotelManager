using HotelManager.Domain.Entities;

namespace HotelManager.Domain.Repositorios;

public interface ITipoHabitacionRepository : IBaseRepository<TipoHabitacion>
{
    Task<bool> ExisteNombreAsync(string nombre, int? excluirIdTipo = null);
    Task<int> ContarHabitacionesAsync(int idTipoHabitacion);
}
