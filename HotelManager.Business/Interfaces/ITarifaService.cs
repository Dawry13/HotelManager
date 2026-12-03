using System;
using System.Collections.Generic;
using HotelManager.Business.Dtos;

namespace HotelManager.Business.Interfaces;

public interface ITarifaService
{
    Task<decimal> ObtenerTarifaAplicableAsync(int idHabitacion, DateTime fecha);

    Task<decimal> CalcularCostoTotalAsync(int idHabitacion, DateTime entrada, DateTime salida);

    // Mantenimiento de tarifas por vigencia
    Task<IEnumerable<TarifaDto>> ListarAsync();
    Task<IEnumerable<TarifaDto>> ListarPorHabitacionAsync(int idHabitacion);
    Task<TarifaDto> ObtenerPorIdAsync(int idTarifa);
    Task<TarifaDto> CrearAsync(TarifaDto dto);
    Task<TarifaDto> ActualizarAsync(TarifaDto dto);
    Task EliminarAsync(int idTarifa);
}
