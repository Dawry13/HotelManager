using System.Collections.Generic;
using HotelManager.Business.Dtos;
using HotelManager.Domain.Enums;

namespace HotelManager.Business.Interfaces;

public interface IHabitacionService
{
    Task<HabitacionDto> CrearAsync(HabitacionDto dto);
    Task<HabitacionDto> ActualizarAsync(HabitacionDto dto);
    Task CambiarEstadoAsync(int idHabitacion, EstadoHabitacion nuevoEstado);

    /// <summary>Cambia solo la tarifa base (precio por noche) de una habitacion.</summary>
    Task ActualizarTarifaAsync(int idHabitacion, decimal tarifa);

    /// <summary>Aplica la misma tarifa base a todas las habitaciones de un hotel. Devuelve cuantas cambiaron.</summary>
    Task<int> ActualizarTarifaHotelAsync(int idHotel, decimal tarifa);
    Task<HabitacionDto> ObtenerPorIdAsync(int idHabitacion);
    Task<IEnumerable<HabitacionDto>> ListarAsync();
    Task<IEnumerable<HabitacionDto>> ListarPorHotelAsync(int idHotel);
}
