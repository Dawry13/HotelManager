namespace HotelManager.Domain.Repositorios;

/// <summary>Operaciones basicas de persistencia. Todas son asincronas (no bloquean hilos mientras se espera a la base).</summary>
public interface IBaseRepository<T> where T : class
{
    /// <summary>Guarda la entidad y devuelve el nuevo id.</summary>
    Task<int> AddAsync(T entity);
    Task<bool> UpdateAsync(T entity);
    Task<bool> DeleteAsync(int id);
    Task<T> GetByIdAsync(int id);
    Task<IReadOnlyList<T>> GetAllAsync();
}
