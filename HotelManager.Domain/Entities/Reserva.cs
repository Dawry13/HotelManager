using System;
using System.Collections.Generic;
using System.Linq;
using HotelManager.Domain.Enums;
using HotelManager.Domain.Excepciones;
using HotelManager.Domain.Servicios;
using HotelManager.Domain.ValueObjects;

namespace HotelManager.Domain.Entities;

/// <summary>
/// Entidad Reserva con sus reglas de negocio.
/// No sabe como se guarda: la persistencia la reconstruye con <see cref="Reconstituir"/>
/// y la capa de aplicacion la crea con <see cref="Crear"/>. Los cambios de estado
/// solo pueden hacerse con los metodos de la entidad (setters privados).
/// </summary>
public class Reserva
{
    public const string MensajeHabitacionNoReservable = "La habitación no está disponible para reservas.";
    public const string MensajeSinPrecio = "La habitación aún no tiene precio asignado. Asígnele una tarifa antes de reservarla.";
    public const string MensajeCapacidad = "La cantidad de huéspedes excede la capacidad de la habitación.";
    public const string MensajeSolapamiento = "La habitación ya tiene una reserva activa en esas fechas.";
    public const string MensajeModificarCancelada = "No se puede modificar una reserva cancelada.";
    public const string MensajeYaCancelada = "La reserva ya está cancelada.";
    public const string MensajeConfirmarNoPendiente = "Solo se pueden confirmar reservas pendientes.";
    public const string MensajeFinalizarEstado = "Solo se pueden finalizar reservas confirmadas o modificadas.";
    public const string MensajeFinalizarFutura = "No se puede finalizar una reserva cuya estadía aún no ha comenzado.";

    public int IdReserva { get; private set; }
    public int IdHabitacion { get; private set; }
    public int IdHuesped { get; private set; }
    public DateTime Entrada { get; private set; }
    public DateTime Salida { get; private set; }
    public int Huespedes { get; private set; }
    public decimal CostoTotal { get; private set; }
    public EstadoReserva Estado { get; private set; }

    private Reserva() { }

    // ------------------------------------------------------------------ creacion

    /// <summary>
    /// Crea una reserva nueva aplicando RN-007 (habitacion reservable), RN-011 (capacidad),
    /// RN-010/RN-012 (sin solapamiento con reservas activas) y RN-013 (costo).
    /// </summary>
    /// <param name="reservasDeLaHabitacion">Reservas existentes de la habitacion (el dominio decide cuales bloquean).</param>
    public static Reserva Crear(
        int idHuesped,
        Habitacion habitacion,
        Estadia estadia,
        int cantidadHuespedes,
        EstadoReserva estadoInicial,
        IEnumerable<Tarifa> tarifas,
        IEnumerable<Reserva> reservasDeLaHabitacion)
    {
        if (estadoInicial != EstadoReserva.Pendiente && estadoInicial != EstadoReserva.Confirmada)
            throw new DomainException("Una reserva nueva solo puede quedar pendiente o confirmada.");

        var reserva = new Reserva { IdHuesped = idHuesped, Estado = estadoInicial };
        reserva.Asignar(habitacion, estadia, cantidadHuespedes, tarifas, reservasDeLaHabitacion);
        return reserva;
    }

    /// <summary>Reconstruye una reserva ya guardada (uso exclusivo de la persistencia).</summary>
    public static Reserva Reconstituir(int idReserva, int idHabitacion, int idHuesped,
        DateTime entrada, DateTime salida, int huespedes, decimal costoTotal, EstadoReserva estado)
    {
        return new Reserva
        {
            IdReserva = idReserva,
            IdHabitacion = idHabitacion,
            IdHuesped = idHuesped,
            Entrada = entrada.Date,
            Salida = salida.Date,
            Huespedes = huespedes,
            CostoTotal = costoTotal,
            Estado = estado
        };
    }

    /// <summary>La persistencia informa el identificador generado al guardar.</summary>
    public void AsignarId(int idReserva)
    {
        if (idReserva <= 0) throw new DomainException("El identificador de la reserva no es válido.");
        if (IdReserva != 0 && IdReserva != idReserva)
            throw new DomainException("La reserva ya tiene un identificador asignado.");
        IdReserva = idReserva;
    }

    // ------------------------------------------------------------------ consultas

    public Estadia Estadia => new Estadia(Entrada, Salida, sinValidar: true);

    /// <summary>RN-012: solo pendiente, confirmada o modificada bloquean la habitacion.</summary>
    public bool EstaActiva =>
        Estado == EstadoReserva.Pendiente
        || Estado == EstadoReserva.Confirmada
        || Estado == EstadoReserva.Modificada;

    /// <summary>RN-010: otra reserva activa de la misma habitacion que comparte alguna noche.</summary>
    public bool SeSolapaCon(Reserva otra)
        => otra != null
           && !ReferenceEquals(this, otra)
           && (IdReserva == 0 || otra.IdReserva != IdReserva)
           && otra.IdHabitacion == IdHabitacion
           && EstaActiva && otra.EstaActiva
           && Estadia.SeSolapaCon(otra.Estadia);

    /// <summary>
    /// RN-010/RN-012 aplicada a una habitacion candidata (usado tambien por la consulta de disponibilidad).
    /// </summary>
    public static bool HaySolapamiento(int idHabitacion, Estadia estadia,
        IEnumerable<Reserva> reservasDeLaHabitacion, int? excluirIdReserva = null)
    {
        return (reservasDeLaHabitacion ?? Enumerable.Empty<Reserva>())
            .Where(r => r.IdHabitacion == idHabitacion && r.EstaActiva)
            .Where(r => !excluirIdReserva.HasValue || r.IdReserva != excluirIdReserva.Value)
            .Any(r => r.Estadia.SeSolapaCon(estadia));
    }

    // ------------------------------------------------------------------ comportamiento

    /// <summary>Una reserva cancelada ya no puede modificarse.</summary>
    public void AsegurarModificable()
    {
        if (Estado == EstadoReserva.Cancelada)
            throw new DomainException(MensajeModificarCancelada);
    }

    /// <summary>Cambia habitacion, fechas y huespedes; recalcula el costo y pasa a Modificada.</summary>
    public void Modificar(Habitacion habitacion, Estadia estadia, int cantidadHuespedes,
        IEnumerable<Tarifa> tarifas, IEnumerable<Reserva> reservasDeLaHabitacion)
    {
        AsegurarModificable();
        Asignar(habitacion, estadia, cantidadHuespedes, tarifas, reservasDeLaHabitacion);
        Estado = EstadoReserva.Modificada;
    }

    /// <summary>
    /// Comprueba que la habitacion actual siga aceptando esta reserva (RN-007, RN-011, RN-010).
    /// Se usa antes de confirmar una solicitud pendiente: la habitacion pudo cambiar desde que se pidio.
    /// </summary>
    public void AsegurarHabitacionVigente(Habitacion habitacion, IEnumerable<Reserva> reservasDeLaHabitacion)
    {
        if (habitacion == null) throw new ArgumentNullException(nameof(habitacion));

        if (!habitacion.EsReservable)
            throw new DomainException(MensajeHabitacionNoReservable);
        if (!habitacion.PuedeAlojar(Huespedes))
            throw new DomainException(MensajeCapacidad);
        if (HaySolapamiento(habitacion.IdHabitacion, Estadia, reservasDeLaHabitacion, IdReserva))
            throw new DomainException(MensajeSolapamiento);
    }

    /// <summary>Pendiente -> Confirmada.</summary>
    public void Confirmar()
    {
        if (Estado != EstadoReserva.Pendiente)
            throw new DomainException(MensajeConfirmarNoPendiente);
        Estado = EstadoReserva.Confirmada;
    }

    /// <summary>CU-009: cualquier estado salvo Cancelada pasa a Cancelada.</summary>
    public void Cancelar()
    {
        if (Estado == EstadoReserva.Cancelada)
            throw new DomainException(MensajeYaCancelada);
        Estado = EstadoReserva.Cancelada;
    }

    /// <summary>Check-out: confirmada o modificada, y cuya estadia ya comenzo.</summary>
    public void Finalizar(DateTime hoy)
    {
        if (Estado != EstadoReserva.Confirmada && Estado != EstadoReserva.Modificada)
            throw new DomainException(MensajeFinalizarEstado);
        if (Entrada > hoy.Date)
            throw new DomainException(MensajeFinalizarFutura);
        Estado = EstadoReserva.Finalizada;
    }

    // ------------------------------------------------------------------ privado

    private void Asignar(Habitacion habitacion, Estadia estadia, int cantidadHuespedes,
        IEnumerable<Tarifa> tarifas, IEnumerable<Reserva> reservasDeLaHabitacion)
    {
        if (habitacion == null) throw new ArgumentNullException(nameof(habitacion));
        if (estadia == null) throw new ArgumentNullException(nameof(estadia));

        if (!habitacion.EsReservable)
            throw new DomainException(MensajeHabitacionNoReservable);
        if (habitacion.Tarifa <= 0)
            throw new DomainException(MensajeSinPrecio);
        if (!habitacion.PuedeAlojar(cantidadHuespedes))
            throw new DomainException(MensajeCapacidad);

        int? excluir = IdReserva == 0 ? (int?)null : IdReserva;
        if (HaySolapamiento(habitacion.IdHabitacion, estadia, reservasDeLaHabitacion, excluir))
            throw new DomainException(MensajeSolapamiento);

        IdHabitacion = habitacion.IdHabitacion;
        Entrada = estadia.Entrada;
        Salida = estadia.Salida;
        Huespedes = cantidadHuespedes;
        CostoTotal = CalculadoraCosto.Calcular(estadia, habitacion.Tarifa, tarifas);
    }
}
