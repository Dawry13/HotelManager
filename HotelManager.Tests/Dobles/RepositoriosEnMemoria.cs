using HotelManager.Domain.Entities;
using HotelManager.Domain.Repositorios;
using HotelManager.Domain.Tiempo;

namespace HotelManager.Tests.Dobles;

// Implementaciones en memoria de los puertos del dominio.
// Sustituyen a HotelManager.Data (SQL Server) en las pruebas: no hay conexion ni esquema.

public sealed class RelojFijo(DateTime hoy) : IReloj
{
    public DateTime Hoy { get; set; } = hoy.Date;
}

public abstract class RepositorioEnMemoria<T> : IBaseRepository<T> where T : class
{
    protected readonly Dictionary<int, T> Datos = [];
    private int _siguienteId = 1;

    protected abstract int IdDe(T entidad);
    protected abstract void AsignarId(T entidad, int id);

    /// <summary>Acceso directo para preparar o modificar datos en las pruebas.</summary>
    public T Obtener(int id) => Datos.TryGetValue(id, out var e) ? e : null;

    public int Agregar(T entity)
    {
        var id = _siguienteId++;
        AsignarId(entity, id);
        Datos[id] = entity;
        return id;
    }

    public Task<int> AddAsync(T entity) => Task.FromResult(Agregar(entity));

    public Task<bool> UpdateAsync(T entity)
    {
        var id = IdDe(entity);
        if (!Datos.ContainsKey(id)) return Task.FromResult(false);
        Datos[id] = entity;
        return Task.FromResult(true);
    }

    public Task<bool> DeleteAsync(int id) => Task.FromResult(Datos.Remove(id));
    public Task<T> GetByIdAsync(int id) => Task.FromResult(Obtener(id));
    public Task<IReadOnlyList<T>> GetAllAsync() => Lista(Datos.Values);

    protected static Task<IReadOnlyList<TE>> Lista<TE>(IEnumerable<TE> datos) => Task.FromResult<IReadOnlyList<TE>>(datos.ToList());
}

public sealed class HabitacionRepositorioEnMemoria : RepositorioEnMemoria<Habitacion>, IHabitacionRepository
{
    protected override int IdDe(Habitacion e) => e.IdHabitacion;
    protected override void AsignarId(Habitacion e, int id) => e.IdHabitacion = id;

    public Task<IReadOnlyList<Habitacion>> GetByPisoAsync(int idPiso) => Lista(Datos.Values.Where(h => h.IdPiso == idPiso));
    public Task<IReadOnlyList<Habitacion>> GetByHotelAsync(int idHotel) => throw new NotSupportedException();
    public Task<bool> ExisteNumeroEnHotelAsync(int idHotel, string numero, int? excluirIdHabitacion = null) => throw new NotSupportedException();
}

public sealed class PisoRepositorioEnMemoria : RepositorioEnMemoria<Piso>, IPisoRepository
{
    protected override int IdDe(Piso e) => e.IdPiso;
    protected override void AsignarId(Piso e, int id) => e.IdPiso = id;

    public Task<IReadOnlyList<Piso>> GetByHotelAsync(int idHotel) => Lista(Datos.Values.Where(p => p.IdHotel == idHotel));
    public Task<IReadOnlyList<Piso>> GetByBloqueAsync(int idBloque) => Lista(Datos.Values.Where(p => p.IdBloque == idBloque));
    public Task<bool> ExisteNumeroActivoAsync(int idHotel, int numero, int? excluirIdPiso = null) => throw new NotSupportedException();
    public Task<int> ContarHabitacionesAsync(int idPiso) => throw new NotSupportedException();
}

public sealed class HotelRepositorioEnMemoria : RepositorioEnMemoria<Hotel>, IHotelRepository
{
    protected override int IdDe(Hotel e) => e.IdHotel;
    protected override void AsignarId(Hotel e, int id) => e.IdHotel = id;

    public Task<bool> ExisteNombreAsync(string nombre, int? excluirIdHotel = null) => throw new NotSupportedException();
}

public sealed class HuespedRepositorioEnMemoria : RepositorioEnMemoria<Huesped>, IHuespedRepository
{
    protected override int IdDe(Huesped e) => e.IdHuesped;
    protected override void AsignarId(Huesped e, int id) => e.IdHuesped = id;

    public Task<Huesped> GetByDocumentoAsync(string documento)
        => Task.FromResult(Datos.Values.FirstOrDefault(h => string.Equals(h.Documento, documento, StringComparison.OrdinalIgnoreCase)));
}

public sealed class TarifaRepositorioEnMemoria : RepositorioEnMemoria<Tarifa>, ITarifaRepository
{
    protected override int IdDe(Tarifa e) => e.IdTarifa;
    protected override void AsignarId(Tarifa e, int id) => e.IdTarifa = id;

    public Task<Tarifa> GetVigenteAsync(int idHabitacion, DateTime fecha)
        => Task.FromResult(PorHabitacion(idHabitacion).FirstOrDefault(t => t.AplicaEn(fecha)));

    public Task<IReadOnlyList<Tarifa>> GetByHabitacionAsync(int idHabitacion) => Lista(PorHabitacion(idHabitacion));

    private IEnumerable<Tarifa> PorHabitacion(int idHabitacion)
        => Datos.Values.Where(t => t.IdHabitacion == idHabitacion).OrderByDescending(t => t.FechaInicio);
}

/// <summary>
/// Guarda "copias" (como haria una base de datos) para que las pruebas detecten
/// si el servicio olvida llamar a UpdateAsync despues de cambiar la entidad.
/// </summary>
public sealed class ReservaRepositorioEnMemoria : IReservaRepository
{
    private readonly Dictionary<int, Reserva> _filas = [];
    private int _siguienteId = 1;

    public int Inserciones { get; private set; }
    public int Actualizaciones { get; private set; }

    private static Reserva Copia(Reserva r, int? id = null)
        => Reserva.Reconstituir(id ?? r.IdReserva, r.IdHabitacion, r.IdHuesped, r.Entrada, r.Salida,
                                r.Huespedes, r.CostoTotal, r.Estado);

    /// <summary>Carga directa de datos de prueba (equivale a filas ya existentes en la tabla).</summary>
    public Reserva Sembrar(Reserva r)
    {
        var id = r.IdReserva != 0 ? r.IdReserva : _siguienteId++;
        _siguienteId = Math.Max(_siguienteId, id + 1);
        _filas[id] = Copia(r, id);
        return Obtener(id);
    }

    public Reserva Obtener(int id) => _filas.TryGetValue(id, out var r) ? Copia(r) : null;

    public Task<int> AddAsync(Reserva entity)
    {
        Inserciones++;
        var id = _siguienteId++;
        _filas[id] = Copia(entity, id);
        return Task.FromResult(id);
    }

    public Task<bool> UpdateAsync(Reserva entity)
    {
        if (!_filas.ContainsKey(entity.IdReserva)) return Task.FromResult(false);
        Actualizaciones++;
        _filas[entity.IdReserva] = Copia(entity);
        return Task.FromResult(true);
    }

    public Task<bool> DeleteAsync(int id) => Task.FromResult(_filas.Remove(id));
    public Task<Reserva> GetByIdAsync(int id) => Task.FromResult(Obtener(id));
    public Task<IReadOnlyList<Reserva>> GetAllAsync() => Task.FromResult<IReadOnlyList<Reserva>>(Todas().ToList());

    public Task<IReadOnlyList<Reserva>> GetByHuespedAsync(int idHuesped)
        => Task.FromResult<IReadOnlyList<Reserva>>(Todas().Where(r => r.IdHuesped == idHuesped).ToList());

    public Task<IReadOnlyList<Reserva>> GetVigentesPorHabitacionAsync(int idHabitacion, DateTime desde)
        => Task.FromResult<IReadOnlyList<Reserva>>(Todas().Where(r => r.IdHabitacion == idHabitacion && r.Salida > desde.Date).ToList());

    private IEnumerable<Reserva> Todas() => _filas.Values.Select(r => Copia(r));
}
