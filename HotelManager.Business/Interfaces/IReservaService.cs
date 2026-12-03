using System.Collections.Generic;
using HotelManager.Business.Dtos;

namespace HotelManager.Business.Interfaces;

public interface IReservaService
{
    Task<ReservaDto> CrearAsync(CrearReservaDto dto);

    /// <summary>ACT-003: solicitud de reserva del huesped (queda Pendiente hasta que recepcion la confirma).</summary>
    Task<ReservaDto> SolicitarAsync(CrearReservaDto dto);
    Task<ReservaDto> ModificarAsync(ModificarReservaDto dto);
    Task CancelarAsync(int idReserva);
    Task<ReservaDto> ObtenerPorIdAsync(int idReserva);
    Task<IEnumerable<ReservaDto>> ObtenerHistorialPorHuespedAsync(int idHuesped);

    /// <summary>Todas las reservas, de la mas reciente a la mas antigua.</summary>
    Task<IEnumerable<ReservaDto>> ListarAsync();

    Task ConfirmarAsync(int idReserva);

    /// <summary>Check-out: marca la reserva como finalizada.</summary>
    Task FinalizarAsync(int idReserva);

    /// <summary>Reservas activas (pendiente, confirmada o modificada) que aun no terminan.</summary>
    Task<IEnumerable<ReservaDto>> ListarActivasAsync();
}