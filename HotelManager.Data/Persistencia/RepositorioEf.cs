using HotelManager.Domain.Repositorios;
using Microsoft.EntityFrameworkCore;

namespace HotelManager.Data.Persistencia;

/// <summary>
/// Implementacion comun de <see cref="IBaseRepository{T}"/> con Entity Framework Core.
/// El DbContext es "scoped" (uno por peticion HTTP), asi que las entidades leidas quedan
/// rastreadas y basta con SaveChanges para guardar sus cambios.
/// </summary>
public abstract class RepositorioEf<T>(HotelManagerDbContext db) : IBaseRepository<T> where T : class
{
    protected HotelManagerDbContext Db { get; } = db;
    protected DbSet<T> Set => Db.Set<T>();

    /// <summary>Orden por defecto de los listados.</summary>
    protected virtual IQueryable<T> Ordenar(IQueryable<T> consulta) => consulta;

    public virtual async Task<IReadOnlyList<T>> GetAllAsync()
        => await Ordenar(Set).ToListAsync();

    public virtual async Task<T> GetByIdAsync(int id)
        => await Set.FindAsync(id);

    public virtual async Task<int> AddAsync(T entity)
    {
        await PrepararAsync(entity);
        Set.Add(entity);
        await Db.SaveChangesAsync();
        return Id(entity);
    }

    public virtual async Task<bool> UpdateAsync(T entity)
    {
        var entry = Db.Entry(entity);
        if (entry.State == EntityState.Detached)
            Set.Update(entity);

        await PrepararAsync(entity);
        try
        {
            await Db.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            // La fila ya no existe (0 filas afectadas).
            entry.State = EntityState.Detached;
            return false;
        }
    }

    public virtual async Task<bool> DeleteAsync(int id)
    {
        var clave = NombreClave;
        return await Set.Where(e => EF.Property<int>(e, clave) == id).ExecuteDeleteAsync() > 0;
    }

    /// <summary>Ajustes antes de guardar (p. ej. columnas que el dominio no conoce).</summary>
    protected virtual Task PrepararAsync(T entity) => Task.CompletedTask;

    protected string NombreClave => Db.Model.FindEntityType(typeof(T)).FindPrimaryKey().Properties[0].Name;

    protected int Id(T entity) => (int)Db.Entry(entity).Property(NombreClave).CurrentValue;
}
