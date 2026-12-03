using System;
using System.Collections.Generic;
using System.Linq;
using HotelManager.Business.Correo;
using HotelManager.Business.Dtos;
using HotelManager.Business.Exceptions;
using HotelManager.Business.Interfaces;
using HotelManager.Domain.Entities;
using HotelManager.Domain.Enums;
using HotelManager.Domain.Repositorios;

namespace HotelManager.Business.Services;

/// <summary>
/// RF-014 / RF-015: genera la notificacion de la reserva, la envia por correo al huesped
/// y registra el resultado. RN-015: un fallo de envio nunca afecta la reserva.
/// </summary>
public class NotificacionService : INotificacionService
{
    private readonly INotificacionRepository _notificaciones;
    private readonly IReservaRepository _reservas;
    private readonly IHuespedRepository _huespedes;
    private readonly IHabitacionRepository _habitaciones;
    private readonly IPisoRepository _pisos;
    private readonly IBloqueRepository _bloques;
    private readonly IHotelRepository _hoteles;
    private readonly ITipoHabitacionRepository _tipos;
    private readonly IEnviadorCorreo _correo;

    public NotificacionService(INotificacionRepository notificaciones, IReservaRepository reservas,
                               IHuespedRepository huespedes, IHabitacionRepository habitaciones,
                               IPisoRepository pisos, IBloqueRepository bloques, IHotelRepository hoteles,
                               ITipoHabitacionRepository tipos, IEnviadorCorreo correo)
    {
        _notificaciones = notificaciones;
        _reservas = reservas;
        _huespedes = huespedes;
        _habitaciones = habitaciones;
        _pisos = pisos;
        _bloques = bloques;
        _hoteles = hoteles;
        _tipos = tipos;
        _correo = correo;
    }

    public string DescripcionEnvio
    {
        get { return _correo.Configuracion.Descripcion; }
    }

    public bool ModoPrueba
    {
        get { return _correo.Configuracion.Habilitado && !_correo.Configuracion.UsarSmtp; }
    }

    /// <summary>Crea la notificacion (pendiente) y la envia por correo de inmediato.</summary>
    public async Task<int> NotificarAsync(int idReserva, TipoNotificacion tipo)
    {
        var notificacion = new Notificacion
        {
            IdReserva = idReserva,
            Tipo = tipo,
            Fecha = DateTime.Now,
            Estado = EstadoNotificacion.Pendiente
        };
        notificacion.IdNotificacion = await _notificaciones.AddAsync(notificacion);

        if (_correo.Configuracion.Habilitado)
            await EnviarAsync(notificacion.IdNotificacion);

        return notificacion.IdNotificacion;
    }

    /// <summary>
    /// Envia (o reenvia) el correo de una notificacion y registra si fue enviada o fallida.
    /// Nunca lanza excepcion por un fallo de envio: devuelve false y guarda el motivo.
    /// </summary>
    public async Task<bool> EnviarAsync(int idNotificacion)
    {
        var notificacion = await ObtenerEntidadAsync(idNotificacion);

        try
        {
            var mensaje = PlantillaCorreoReserva.Construir(await ArmarDatosAsync(notificacion));
            if (string.IsNullOrWhiteSpace(mensaje.Para))
                throw new InvalidOperationException("El huésped no tiene un correo registrado.");

            await _correo.EnviarAsync(mensaje);
            await _notificaciones.RegistrarResultadoAsync(idNotificacion, EstadoNotificacion.Enviada, null);
            return true;
        }
        catch (Exception ex)
        {
            var detalle = ex.InnerException != null ? ex.Message + " " + ex.InnerException.Message : ex.Message;
            if (detalle.Length > 500) detalle = detalle.Substring(0, 500);
            await _notificaciones.RegistrarResultadoAsync(idNotificacion, EstadoNotificacion.Fallida, detalle);
            return false;
        }
    }

    public async Task<int> EnviarPendientesAsync()
    {
        var enviadas = 0;
        foreach (var n in (await _notificaciones.GetPorEstadoAsync(EstadoNotificacion.Pendiente)).ToList())
            if (await EnviarAsync(n.IdNotificacion)) enviadas++;
        return enviadas;
    }

    public async Task<int> ContarPendientesAsync()
    {
        return await _notificaciones.ContarPorEstadoAsync(EstadoNotificacion.Pendiente);
    }

    // Registro manual del resultado (por ejemplo, si el aviso se dio por otro medio).
    public async Task RegistrarResultadoAsync(int idNotificacion, bool enviada, string detalleError = null)
    {
        var notificacion = await ObtenerEntidadAsync(idNotificacion);
        if (notificacion.Estado == EstadoNotificacion.Enviada)
            throw new BusinessException("La notificación ya fue enviada.");

        var detalle = enviada ? null : (string.IsNullOrWhiteSpace(detalleError) ? "Error de envío no especificado." : detalleError.Trim());
        if (detalle != null && detalle.Length > 500) detalle = detalle.Substring(0, 500);

        await _notificaciones.RegistrarResultadoAsync(
            idNotificacion,
            enviada ? EstadoNotificacion.Enviada : EstadoNotificacion.Fallida,
            detalle);
    }

    // Envia o reenvia el correo (tambien sirve para reenviar uno ya enviado, p. ej. si el huesped no lo encuentra).
    public async Task ReintentarAsync(int idNotificacion)
    {
        if (!_correo.Configuracion.Habilitado)
            throw new BusinessException("El envío de correos está deshabilitado (Correo:Habilitado = false).");

        if (!await EnviarAsync(idNotificacion))
            throw new BusinessException("No se pudo enviar el correo: " + (await ObtenerEntidadAsync(idNotificacion)).DetalleError);
    }

    public async Task<IEnumerable<NotificacionDto>> ListarAsync()
    {
        return (await _notificaciones.GetAllAsync()).Select(ToDto).ToList();
    }

    public async Task<IEnumerable<NotificacionDto>> ListarPorReservaAsync(int idReserva)
    {
        return (await _notificaciones.GetByReservaAsync(idReserva)).Select(ToDto).ToList();
    }

    /// <summary>Reune los datos de la reserva, el huesped, la habitacion y el hotel para el correo.</summary>
    private async Task<DatosCorreoReserva> ArmarDatosAsync(Notificacion n)
    {
        var reserva = await _reservas.GetByIdAsync(n.IdReserva);
        if (reserva == null) throw new InvalidOperationException("La reserva #" + n.IdReserva + " no existe.");

        var huesped = await _huespedes.GetByIdAsync(reserva.IdHuesped);
        if (huesped == null) throw new InvalidOperationException("El huésped de la reserva no existe.");

        var habitacion = await _habitaciones.GetByIdAsync(reserva.IdHabitacion);
        var piso = habitacion != null ? (await _pisos.GetByIdAsync(habitacion.IdPiso)) : null;
        var hotel = piso != null ? (await _hoteles.GetByIdAsync(piso.IdHotel)) : null;
        var bloque = piso != null && piso.IdBloque.HasValue ? (await _bloques.GetByIdAsync(piso.IdBloque.Value)) : null;
        var tipo = habitacion != null && habitacion.IdTipoHabitacion.HasValue ? (await _tipos.GetByIdAsync(habitacion.IdTipoHabitacion.Value)) : null;

        string ubicacion = null;
        if (piso != null)
            ubicacion = (bloque != null ? System.Globalization.CultureInfo.CurrentCulture.TextInfo.ToTitleCase(bloque.Nombre) + " - " : "") + "Piso " + piso.Numero;

        return new DatosCorreoReserva
        {
            Tipo = n.Tipo,
            IdReserva = reserva.IdReserva,
            Huesped = huesped.Nombre,
            Documento = huesped.Documento,
            Correo = huesped.Correo,
            Hotel = hotel != null ? hotel.Nombre : "",
            DireccionHotel = hotel != null ? hotel.Direccion : null,
            Habitacion = habitacion != null ? habitacion.Numero : "#" + reserva.IdHabitacion,
            TipoHabitacion = tipo != null ? tipo.Nombre : null,
            Ubicacion = ubicacion,
            Entrada = reserva.Entrada,
            Salida = reserva.Salida,
            Huespedes = reserva.Huespedes,
            CostoTotal = reserva.CostoTotal,
            Estado = reserva.Estado.ToString()
        };
    }

    private async Task<Notificacion> ObtenerEntidadAsync(int idNotificacion)
    {
        var n = await _notificaciones.GetByIdAsync(idNotificacion);
        if (n == null) throw new BusinessException("La notificación no existe.");
        return n;
    }

    private static NotificacionDto ToDto(Notificacion n)
    {
        return new NotificacionDto
        {
            IdNotificacion = n.IdNotificacion,
            IdReserva = n.IdReserva,
            Tipo = n.Tipo.ToString(),
            Fecha = n.Fecha,
            Estado = n.Estado.ToString(),
            DetalleError = n.DetalleError
        };
    }
}
