using System.Collections.Generic;
using HotelManager.Business.Dtos;

namespace HotelManager.Business.Interfaces;

public interface ITipoHabitacionService
{
    Task<TipoHabitacionDto> CrearAsync(TipoHabitacionDto dto);
    Task<TipoHabitacionDto> ActualizarAsync(TipoHabitacionDto dto);
    Task ActivarAsync(int idTipoHabitacion);
    Task DesactivarAsync(int idTipoHabitacion);
    Task EliminarAsync(int idTipoHabitacion);
    Task<TipoHabitacionDto> ObtenerPorIdAsync(int idTipoHabitacion);
    Task<IEnumerable<TipoHabitacionDto>> ListarAsync();
}
