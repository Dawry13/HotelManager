using System.Collections.Generic;
using HotelManager.Business.Dtos;

namespace HotelManager.Business.Interfaces;

public interface IBloqueService
{
    Task<BloqueDto> CrearAsync(BloqueDto dto);
    Task<BloqueDto> ActualizarAsync(BloqueDto dto);
    Task ActivarAsync(int idBloque);
    Task DesactivarAsync(int idBloque);
    Task EliminarAsync(int idBloque);
    Task<BloqueDto> ObtenerPorIdAsync(int idBloque);
    Task<IEnumerable<BloqueDto>> ListarAsync();
    Task<IEnumerable<BloqueDto>> ListarPorHotelAsync(int idHotel);
}
