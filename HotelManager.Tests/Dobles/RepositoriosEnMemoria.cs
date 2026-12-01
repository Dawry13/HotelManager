using System;
using System.Collections.Generic;
using System.Linq;
using HotelManager.Domain.Entities;
using HotelManager.Domain.Repositorios;
using HotelManager.Domain.Tiempo;

namespace HotelManager.Tests.Dobles
{
    // Implementaciones en memoria de los puertos del dominio.
    // Sustituyen a HotelManager.Data (SQL Server) en las pruebas: no hay conexion ni esquema.

    public sealed class RelojFijo : IReloj
    {
        public RelojFijo(DateTime hoy) { Hoy = hoy.Date; }
        public DateTime Hoy { get; set; }
    }

    public abstract class RepositorioEnMemoria<T> : IBaseRepository<T> where T : class
    {
        protected readonly Dictionary<int, T> Datos = new Dictionary<int, T>();
        private int _siguienteId = 1;

        protected abstract int IdDe(T entidad);
        protected abstract void AsignarId(T entidad, int id);

        public virtual int Add(T entity)
        {
            var id = _siguienteId++;
            AsignarId(entity, id);
            Datos[id] = entity;
            return id;
        }

        public virtual bool Update(T entity)
        {
            var id = IdDe(entity);
            if (!Datos.ContainsKey(id)) return false;
            Datos[id] = entity;
            return true;
        }

        public bool Delete(int id) => Datos.Remove(id);
        public virtual T GetById(int id) => Datos.TryGetValue(id, out var e) ? e : null;
        public virtual IEnumerable<T> GetAll() => Datos.Values.ToList();
    }

    public sealed class HabitacionRepositorioEnMemoria : RepositorioEnMemoria<Habitacion>, IHabitacionRepository
    {
        protected override int IdDe(Habitacion e) => e.IdHabitacion;
        protected override void AsignarId(Habitacion e, int id) => e.IdHabitacion = id;

        public IEnumerable<Habitacion> GetByPiso(int idPiso) => Datos.Values.Where(h => h.IdPiso == idPiso).ToList();
        public IEnumerable<Habitacion> GetByHotel(int idHotel) => throw new NotSupportedException();
        public bool ExisteNumeroEnHotel(int idHotel, string numero, int? excluirIdHabitacion = null) => throw new NotSupportedException();
        public IEnumerable<Habitacion> GetDisponibles(DateTime entrada, DateTime salida, int huespedes, int? idHotel = null) => throw new NotSupportedException();
    }

    public sealed class HuespedRepositorioEnMemoria : RepositorioEnMemoria<Huesped>, IHuespedRepository
    {
        protected override int IdDe(Huesped e) => e.IdHuesped;
        protected override void AsignarId(Huesped e, int id) => e.IdHuesped = id;

        public IEnumerable<Huesped> Buscar(string texto)
            => Datos.Values.Where(h => (h.Nombre ?? "").IndexOf(texto ?? "", StringComparison.OrdinalIgnoreCase) >= 0).ToList();
    }

    public sealed class TarifaRepositorioEnMemoria : RepositorioEnMemoria<Tarifa>, ITarifaRepository
    {
        protected override int IdDe(Tarifa e) => e.IdTarifa;
        protected override void AsignarId(Tarifa e, int id) => e.IdTarifa = id;

        public Tarifa GetVigente(int idHabitacion, DateTime fecha)
            => GetByHabitacion(idHabitacion).FirstOrDefault(t => t.AplicaEn(fecha));

        public IEnumerable<Tarifa> GetByHabitacion(int idHabitacion)
            => Datos.Values.Where(t => t.IdHabitacion == idHabitacion).OrderByDescending(t => t.FechaInicio).ToList();
    }

    /// <summary>
    /// Guarda "copias" (como haria una base de datos) para que las pruebas detecten
    /// si el servicio olvida llamar a Update despues de cambiar la entidad.
    /// </summary>
    public sealed class ReservaRepositorioEnMemoria : IReservaRepository
    {
        private readonly Dictionary<int, Reserva> _filas = new Dictionary<int, Reserva>();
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
            return GetById(id);
        }

        public int Add(Reserva entity)
        {
            Inserciones++;
            var id = _siguienteId++;
            _filas[id] = Copia(entity, id);
            return id;
        }

        public bool Update(Reserva entity)
        {
            if (!_filas.ContainsKey(entity.IdReserva)) return false;
            Actualizaciones++;
            _filas[entity.IdReserva] = Copia(entity);
            return true;
        }

        public bool Delete(int id) => _filas.Remove(id);
        public Reserva GetById(int id) => _filas.TryGetValue(id, out var r) ? Copia(r) : null;
        public IEnumerable<Reserva> GetAll() => _filas.Values.Select(r => Copia(r)).ToList();
        public IEnumerable<Reserva> GetByHuesped(int idHuesped) => GetAll().Where(r => r.IdHuesped == idHuesped).ToList();

        public IEnumerable<Reserva> GetVigentesPorHabitacion(int idHabitacion, DateTime desde)
            => GetAll().Where(r => r.IdHabitacion == idHabitacion && r.Salida > desde.Date).ToList();
    }
}
