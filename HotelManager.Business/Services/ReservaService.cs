using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HotelManager.Business.Dtos;
using HotelManager.Business.Exceptions;
using HotelManager.Business.Interfaces;
using HotelManager.Domain.Entities;
using HotelManager.Domain.Enums;
using HotelManager.Domain.Excepciones;
using HotelManager.Domain.Repositorios;
using HotelManager.Domain.Tiempo;
using HotelManager.Domain.ValueObjects;

namespace HotelManager.Business.Services
{
    /// <summary>
    /// Caso de uso de reservas (capa de aplicacion). Solo orquesta:
    /// carga datos por los puertos del dominio -> delega la decision en la entidad Reserva
    /// -> guarda -> notifica. No contiene reglas de negocio ni conoce SQL.
    /// Las DomainException se traducen a BusinessException para que Web y API
    /// sigan recibiendo exactamente los mismos errores que antes del refactor.
    /// </summary>
    public class ReservaService : IReservaService
    {
        private readonly IReservaRepository _reservas;
        private readonly IHabitacionRepository _habitaciones;
        private readonly IHuespedRepository _huespedes;
        private readonly ITarifaRepository _tarifas;
        private readonly INotificacionService _notificaciones;
        private readonly IReloj _reloj;

        public ReservaService(
            IReservaRepository reservas,
            IHabitacionRepository habitaciones,
            IHuespedRepository huespedes,
            ITarifaRepository tarifas,
            INotificacionService notificaciones,
            IReloj reloj)
        {
            _reservas = reservas ?? throw new ArgumentNullException(nameof(reservas));
            _habitaciones = habitaciones ?? throw new ArgumentNullException(nameof(habitaciones));
            _huespedes = huespedes ?? throw new ArgumentNullException(nameof(huespedes));
            _tarifas = tarifas ?? throw new ArgumentNullException(nameof(tarifas));
            _notificaciones = notificaciones ?? throw new ArgumentNullException(nameof(notificaciones));
            _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        }

        public ReservaDto Crear(CrearReservaDto dto)
        {
            return Registrar(dto, EstadoReserva.Confirmada);
        }

        /// <summary>
        /// ACT-003: el huesped solicita una reserva. Se valida igual que una reserva normal y
        /// se reserva la habitacion, pero queda Pendiente hasta que recepcion la confirma
        /// (al confirmarla se envia el correo de confirmacion).
        /// </summary>
        public ReservaDto Solicitar(CrearReservaDto dto)
        {
            return Registrar(dto, EstadoReserva.Pendiente);
        }

        private ReservaDto Registrar(CrearReservaDto dto, EstadoReserva estado)
        {
            if (dto == null) throw new BusinessException("Los datos de la reserva son obligatorios.");

            var estadia = Regla(() => Estadia.ParaReserva(dto.FechaEntrada, dto.FechaSalida, _reloj.Hoy));

            if (_huespedes.GetById(dto.HuespedId) == null)
                throw new BusinessException("El huésped no está registrado.");

            var habitacion = ObtenerHabitacion(dto.HabitacionId);

            var reserva = Regla(() => Reserva.Crear(
                dto.HuespedId,
                habitacion,
                estadia,
                dto.CantidadHuespedes,
                estado,
                _tarifas.GetByHabitacion(habitacion.IdHabitacion),
                _reservas.GetVigentesPorHabitacion(habitacion.IdHabitacion, estadia.Entrada)));

            // El historial (creacion) lo registra el trigger tr_reservas_historial.
            reserva.AsignarId(_reservas.Add(reserva));

            if (estado == EstadoReserva.Confirmada)
                NotificarSinFallar(reserva.IdReserva, TipoNotificacion.Confirmacion);
            return Mapear(reserva);
        }

        public ReservaDto Modificar(ModificarReservaDto dto)
        {
            if (dto == null) throw new BusinessException("Los datos de la reserva son obligatorios.");

            var reserva = ObtenerReserva(dto.ReservaId);
            Regla(reserva.AsegurarModificable);

            var estadia = Regla(() => Estadia.ParaReserva(dto.FechaEntrada, dto.FechaSalida, _reloj.Hoy));
            var habitacion = ObtenerHabitacion(dto.HabitacionId);

            Regla(() => reserva.Modificar(
                habitacion,
                estadia,
                dto.CantidadHuespedes,
                _tarifas.GetByHabitacion(habitacion.IdHabitacion),
                _reservas.GetVigentesPorHabitacion(habitacion.IdHabitacion, estadia.Entrada)));

            Guardar(reserva, "No se pudo actualizar la reserva.");
            NotificarSinFallar(reserva.IdReserva, TipoNotificacion.Modificacion);
            return Mapear(reserva);
        }

        // CU-009
        public void Cancelar(int idReserva)
        {
            var reserva = ObtenerReserva(idReserva);
            Regla(reserva.Cancelar);
            Guardar(reserva, "No se pudo cancelar la reserva.");
            NotificarSinFallar(reserva.IdReserva, TipoNotificacion.Cancelacion);
        }

        // Pendiente -> Confirmada
        public void Confirmar(int idReserva)
        {
            var reserva = ObtenerReserva(idReserva);
            Regla(reserva.Confirmar);
            Guardar(reserva, "No se pudo confirmar la reserva.");
            NotificarSinFallar(reserva.IdReserva, TipoNotificacion.Confirmacion);
        }

        // Check-out: una reserva activa pasa a Finalizada.
        public void Finalizar(int idReserva)
        {
            var reserva = ObtenerReserva(idReserva);
            Regla(() => reserva.Finalizar(_reloj.Hoy));
            Guardar(reserva, "No se pudo finalizar la reserva.");
        }

        public ReservaDto ObtenerPorId(int idReserva)
        {
            return Mapear(ObtenerReserva(idReserva));
        }

        // CU-010 / RF-013
        public IEnumerable<ReservaDto> ObtenerHistorialPorHuesped(int idHuesped)
        {
            return _reservas.GetByHuesped(idHuesped).Select(Mapear).ToList();
        }

        public IEnumerable<ReservaDto> Listar()
        {
            return _reservas.GetAll()
                .OrderByDescending(r => r.Entrada)
                .ThenByDescending(r => r.IdReserva)
                .Select(Mapear)
                .ToList();
        }

        public IEnumerable<ReservaDto> ListarActivas()
        {
            var hoy = _reloj.Hoy.Date;
            return _reservas.GetAll()
                .Where(r => r.EstaActiva)
                .Where(r => r.Salida.Date > hoy)
                .OrderBy(r => r.Entrada)
                .Select(Mapear)
                .ToList();
        }

        // ------------------------------------------------------------------ apoyo

        private Reserva ObtenerReserva(int idReserva)
        {
            var reserva = _reservas.GetById(idReserva);
            if (reserva == null) throw new BusinessException("La reserva no existe.");
            return reserva;
        }

        private Habitacion ObtenerHabitacion(int idHabitacion)
        {
            var habitacion = _habitaciones.GetById(idHabitacion);
            if (habitacion == null) throw new BusinessException("La habitación no existe.");
            return habitacion;
        }

        private void Guardar(Reserva reserva, string mensajeError)
        {
            // El historial (modificacion, cancelacion...) lo registra el trigger tr_reservas_historial.
            if (!_reservas.Update(reserva))
                throw new BusinessException(mensajeError);
        }

        /// <summary>Ejecuta una regla del dominio y traduce su error al contrato de la capa de negocio.</summary>
        private static T Regla<T>(Func<T> accion)
        {
            try { return accion(); }
            catch (DomainException ex) { throw new BusinessException(ex.Message); }
        }

        private static void Regla(Action accion)
        {
            try { accion(); }
            catch (DomainException ex) { throw new BusinessException(ex.Message); }
        }

        private void NotificarSinFallar(int idReserva, TipoNotificacion tipo)
        {
            try { _notificaciones.Notificar(idReserva, tipo); }
            catch (Exception ex)
            {
                Trace.TraceError("Fallo al notificar reserva " + idReserva + ": " + ex.Message);
            }
        }

        private static ReservaDto Mapear(Reserva r)
        {
            return new ReservaDto
            {
                Id = r.IdReserva,
                HuespedId = r.IdHuesped,
                HabitacionId = r.IdHabitacion,
                FechaEntrada = r.Entrada,
                FechaSalida = r.Salida,
                CantidadHuespedes = r.Huespedes,
                CostoTotal = r.CostoTotal,
                Estado = r.Estado.ToString()
            };
        }
    }
}
