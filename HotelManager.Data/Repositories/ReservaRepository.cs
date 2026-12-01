using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using HotelManager.Data.Base;
using HotelManager.Domain.Repositorios;
using HotelManager.Domain.Entities;
using HotelManager.Domain.Enums;

namespace HotelManager.Data.Repositories
{
    /// <summary>
    /// Adaptador SQL Server del puerto <see cref="IReservaRepository"/> (definido en el dominio).
    /// Es el unico lugar que conoce la tabla "reservas", sus columnas y la representacion
    /// textual del estado ('pendiente', 'confirmada', ...). El esquema no cambia.
    /// </summary>
    public class ReservaRepository : BaseRepository<Reserva>, IReservaRepository
    {
        protected override string TableName => "reservas";
        protected override string KeyColumn => "id_reserva";

        protected override Reserva Map(IDataRecord r) => Reserva.Reconstituir(
            idReserva: (int)r["id_reserva"],
            idHabitacion: (int)r["id_habitacion"],
            idHuesped: (int)r["id_huesped"],
            entrada: (DateTime)r["fecha_entrada"],
            salida: (DateTime)r["fecha_salida"],
            huespedes: (int)r["cantidad_huespedes"],
            costoTotal: (decimal)r["costo_total"],
            estado: ParseEstado((string)r["estado"]));

        private static EstadoReserva ParseEstado(string texto)
            => (EstadoReserva)Enum.Parse(typeof(EstadoReserva), texto, true);

        private static string EstadoTexto(EstadoReserva e) => e.ToString().ToLower();

        public override int Add(Reserva e)
            => Convert.ToInt32(Scalar(
                @"INSERT INTO reservas
                    (fecha_entrada, fecha_salida, cantidad_huespedes, costo_total, estado, id_habitacion, id_huesped)
                  VALUES (@en, @sa, @g, @c, @e, @h, @hu);
                  SELECT CAST(SCOPE_IDENTITY() AS int);",  // reservas tiene triggers: no se permite OUTPUT sin INTO
                new SqlParameter("@en", e.Entrada.Date),
                new SqlParameter("@sa", e.Salida.Date),
                new SqlParameter("@g", e.Huespedes),
                new SqlParameter("@c", e.CostoTotal),
                new SqlParameter("@e", EstadoTexto(e.Estado)),
                new SqlParameter("@h", e.IdHabitacion),
                new SqlParameter("@hu", e.IdHuesped)));

        public override bool Update(Reserva e)
            => Execute(
                @"UPDATE reservas
                  SET fecha_entrada=@en, fecha_salida=@sa, cantidad_huespedes=@g, costo_total=@c,
                      estado=@e, id_habitacion=@h, id_huesped=@hu
                  WHERE id_reserva=@id",
                new SqlParameter("@en", e.Entrada.Date),
                new SqlParameter("@sa", e.Salida.Date),
                new SqlParameter("@g", e.Huespedes),
                new SqlParameter("@c", e.CostoTotal),
                new SqlParameter("@e", EstadoTexto(e.Estado)),
                new SqlParameter("@h", e.IdHabitacion),
                new SqlParameter("@hu", e.IdHuesped),
                new SqlParameter("@id", e.IdReserva)) > 0;

        // Filtro de rendimiento: trae solo las reservas que aun no terminan en esa fecha.
        // La decision de si bloquean o no (estado activo + cruce de noches) la toma el dominio.
        public IEnumerable<Reserva> GetVigentesPorHabitacion(int idHabitacion, DateTime desde)
            => Query("SELECT * FROM reservas WHERE id_habitacion=@h AND fecha_salida > @d",
                     new SqlParameter("@h", idHabitacion),
                     new SqlParameter("@d", desde.Date));

        // Ya no forma parte del puerto: la regla vive en Reserva.HaySolapamiento.
        // Se conserva por compatibilidad (misma condicion que el trigger tr_reservas_validaciones).
        public bool ExisteSolapamiento(int idHabitacion, DateTime entrada, DateTime salida, int? excluirIdReserva)
            => Convert.ToInt32(Scalar(
                @"SELECT COUNT(1) FROM reservas
                  WHERE id_habitacion=@h
                    AND estado IN ('pendiente','confirmada','modificada')
                    AND fecha_entrada < @sa AND fecha_salida > @en
                    AND (@x IS NULL OR id_reserva<>@x)",
                new SqlParameter("@h", idHabitacion),
                new SqlParameter("@en", entrada.Date),
                new SqlParameter("@sa", salida.Date),
                new SqlParameter("@x", SqlDbType.Int) { Value = DbVal(excluirIdReserva) })) > 0;

        public bool HaySolapamiento(int idHabitacion, DateTime entrada, DateTime salida, int? excluirIdReserva = null)
            => ExisteSolapamiento(idHabitacion, entrada, salida, excluirIdReserva);

        public IEnumerable<Reserva> GetByHuesped(int idHuesped)
            => Query("SELECT * FROM reservas WHERE id_huesped=@h ORDER BY fecha_entrada DESC",
                     new SqlParameter("@h", idHuesped));

        public IEnumerable<Reserva> GetByHabitacion(int idHabitacion)
            => Query("SELECT * FROM reservas WHERE id_habitacion=@h ORDER BY fecha_entrada DESC",
                     new SqlParameter("@h", idHabitacion));

        public bool CambiarEstado(int idReserva, EstadoReserva nuevoEstado)
            => Execute("UPDATE reservas SET estado=@e WHERE id_reserva=@id",
                new SqlParameter("@e", EstadoTexto(nuevoEstado)),
                new SqlParameter("@id", idReserva)) > 0;
    }
}
