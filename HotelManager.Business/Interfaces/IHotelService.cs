using System.Collections.Generic;
using HotelManager.Business.Dtos;

namespace HotelManager.Business.Interfaces;

public interface IHotelService
{
    Task<HotelDto> CrearAsync(HotelDto dto);
    Task<HotelDto> ActualizarAsync(HotelDto dto);
    Task ActivarAsync(int idHotel);
    Task DesactivarAsync(int idHotel);
    Task<HotelDto> ObtenerPorIdAsync(int idHotel);
    Task<IEnumerable<HotelDto>> ListarAsync();
}
