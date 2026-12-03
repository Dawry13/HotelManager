using System;
using System.Collections.Generic;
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
using Microsoft.Extensions.Logging;

namespace HotelManager.Business.Services;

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
    private readonly IPisoRepository _pisos;
    private readonly IHotelRepository _hoteles;
    private readonly IHuespedRepository _huespedes;
    private readonly ITarifaRepository _tarifas;
    private readonly INotificacionService _notificaciones;
    private readonly IReloj _reloj;
    private readonly ILogger<ReservaService> _logger;

    public ReservaService(
        IReservaRepository reservas,
        IHabitacionRepository habitaciones,
        IPisoRepository pisos,
        IHotelRepository hoteles,
        IHuespedRepository huespedes,
        ITarifaRepository tarifas,
        INotificacionService notificaciones,
        IReloj reloj,
        ILogger<ReservaService> logger)
    {
        _reservas = reservas ?? throw new ArgumentNullException(nameof(reservas));
        _habitaciones = habitaciones ?? throw new ArgumentNullException(nameof(habitaciones));
        _pisos = pisos ?? throw new ArgumentNullException(nameof(pisos));
        _hoteles = hoteles ?? throw new ArgumentNullException(nameof(hoteles));
        _huespedes = huespedes ?? throw new ArgumentNullException(nameof(huespedes));
        _tarifas = tarifas ?? throw new ArgumentNullException(nameof(tarifas));
        _notificaciones = notificaciones ?? throw new ArgumentNullException(nameof(notificaciones));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<ReservaDto> CrearAsync(CrearReservaDto dto)
    {
        return await RegistrarAsync(dto, EstadoReserva.Confirmada);
    }

    /// <summary>
    /// ACT-003: el huesped solicita una reserva. Se valida igual que una reserva normal y
    /// se reserva la habitacion, pero queda Pendiente hasta que recepcion la confirma
    /// (al confirmarla se envia el correo de confirmacion).
    /// </summary>
    public async Task<ReservaDto> SolicitarAsync(CrearReservaDto dto)
    {
        return await RegistrarAsync(dto, EstadoReserva.Pendiente);
    }

    private async Task<ReservaDto> RegistrarAsync(CrearReservaDto dto, EstadoReserva estado)
    {
        if (dto == null) throw new BusinessException("Los datos de la reserva son obligatorios.");

        var estadia = Regla(() => Estadia.ParaReserva(dto.FechaEntrada, dto.FechaSalida, _reloj.Hoy));

        if ((await _huespedes.GetByIdAsync(dto.HuespedId)) == null)
            throw new BusinessException("El huésped no está registrado.");

        var habitacion = await ObtenerHabitacionAsync(dto.HabitacionId);
        await AsegurarUbicacionActivaAsync(habitacion);

        var tarifas = await _tarifas.GetByHabitacionAsync(habitacion.IdHabitacion);
        var vigentes = await _reservas.GetVigentesPorHabitacionAsync(habitacion.IdHabitacion, estadia.Entrada);

        var reserva = Regla(() => Reserva.Crear(
            dto.HuespedId, habitacion, estadia, dto.CantidadHuespedes, estado, tarifas, vigentes));

        // El historial (creacion) lo registra el repositorio en la misma transaccion.
        reserva.AsignarId(await _reservas.AddAsync(reserva));

        if (estado == EstadoReserva.Confirmada)
            await NotificarSinFallarAsync(reserva.IdReserva, TipoNotificacion.Confirmacion);
        return Mapear(reserva);
    }

    public async Task<ReservaDto> ModificarAsync(ModificarReservaDto dto)
    {
        if (dto == null) throw new BusinessException("Los datos de la reserva son obligatorios.");

        var reserva = await ObtenerReservaAsync(dto.ReservaId);
        Regla(reserva.AsegurarModificable);

        var estadia = Regla(() => Estadia.ParaReserva(dto.FechaEntrada, dto.FechaSalida, _reloj.Hoy));
        var habitacion = await ObtenerHabitacionAsync(dto.HabitacionId);
        await AsegurarUbicacionActivaAsync(habitacion);

        var tarifas = await _tarifas.GetByHabitacionAsync(habitacion.IdHabitacion);
        var vigentes = await _reservas.GetVigentesPorHabitacionAsync(habitacion.IdHabitacion, estadia.Entrada);

        Regla(() => reserva.Modificar(habitacion, estadia, dto.CantidadHuespedes, tarifas, vigentes));

        await GuardarAsync(reserva, "No se pudo actualizar la reserva.");
        await NotificarSinFallarAsync(reserva.IdReserva, TipoNotificacion.Modificacion);
        return Mapear(reserva);
    }

    // CU-009
    public async Task CancelarAsync(int idReserva)
    {
        var reserva = await ObtenerReservaAsync(idReserva);
        Regla(reserva.Cancelar);
        await GuardarAsync(reserva, "No se pudo cancelar la reserva.");
        await NotificarSinFallarAsync(reserva.IdReserva, TipoNotificacion.Cancelacion);
    }

    // Pendiente -> Confirmada
    public async Task ConfirmarAsync(int idReserva)
    {
        var reserva = await ObtenerReservaAsync(idReserva);
        Regla(reserva.Confirmar);

        // La habitacion pudo cambiar desde la solicitud (mantenimiento, hotel inactivo, menos capacidad...).
        var habitacion = await ObtenerHabitacionAsync(reserva.IdHabitacion);
        await AsegurarUbicacionActivaAsync(habitacion);
        var vigentes = await _reservas.GetVigentesPorHabitacionAsync(habitacion.IdHabitacion, reserva.Entrada);
        Regla(() => reserva.AsegurarHabitacionVigente(habitacion, vigentes));

        await GuardarAsync(reserva, "No se pudo confirmar la reserva.");
        await NotificarSinFallarAsync(reserva.IdReserva, TipoNotificacion.Confirmacion);
    }

    // Check-out: una reserva activa pasa a Finalizada.
    public async Task FinalizarAsync(int idReserva)
    {
        var reserva = await ObtenerReservaAsync(idReserva);
        Regla(() => reserva.Finalizar(_reloj.Hoy));
        await GuardarAsync(reserva, "No se pudo finalizar la reserva.");
    }

    public async Task<ReservaDto> ObtenerPorIdAsync(int idReserva)
    {
        return Mapear(await ObtenerReservaAsync(idReserva));
    }

    // CU-010 / RF-013
    public async Task<IEnumerable<ReservaDto>> ObtenerHistorialPorHuespedAsync(int idHuesped)
    {
        return (await _reservas.GetByHuespedAsync(idHuesped)).Select(Mapear).ToList();
    }

    public async Task<IEnumerable<ReservaDto>> ListarAsync()
    {
        return (await _reservas.GetAllAsync())
            .OrderByDescending(r => r.Entrada)
            .ThenByDescending(r => r.IdReserva)
            .Select(Mapear)
            .ToList();
    }

    public async Task<IEnumerable<ReservaDto>> ListarActivasAsync()
    {
        var hoy = _reloj.Hoy.Date;
        return (await _reservas.GetAllAsync())
            .Where(r => r.EstaActiva)
            .Where(r => r.Salida.Date > hoy)
            .OrderBy(r => r.Entrada)
            .Select(Mapear)
            .ToList();
    }

    // ------------------------------------------------------------------ apoyo

    private async Task<Reserva> ObtenerReservaAsync(int idReserva)
    {
        var reserva = await _reservas.GetByIdAsync(idReserva);
        if (reserva == null) throw new BusinessException("La reserva no existe.");
        return reserva;
    }

    private async Task<Habitacion> ObtenerHabitacionAsync(int idHabitacion)
    {
        var habitacion = await _habitaciones.GetByIdAsync(idHabitacion);
        if (habitacion == null) throw new BusinessException("La habitación no existe.");
        return habitacion;
    }

    /// <summary>RN-007: no se reserva en un piso o un hotel inactivo.</summary>
    private async Task AsegurarUbicacionActivaAsync(Habitacion habitacion)
    {
        var piso = await _pisos.GetByIdAsync(habitacion.IdPiso);
        var hotel = piso != null ? (await _hoteles.GetByIdAsync(piso.IdHotel)) : null;
        if (piso == null || !piso.Estado || hotel == null || !hotel.Estado)
            throw new BusinessException(Reserva.MensajeHabitacionNoReservable);
    }

    private async Task GuardarAsync(Reserva reserva, string mensajeError)
    {
        // El historial (modificacion, cancelacion...) lo registra el repositorio en la misma transaccion.
        if (!await _reservas.UpdateAsync(reserva))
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

    private async Task NotificarSinFallarAsync(int idReserva, TipoNotificacion tipo)
    {
        try { await _notificaciones.NotificarAsync(idReserva, tipo); }
        catch (Exception ex)
        {
            // RN-015: un fallo de envio nunca afecta la reserva.
            _logger.LogError(ex, "Fallo al notificar la reserva {IdReserva} ({Tipo})", idReserva, tipo);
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
