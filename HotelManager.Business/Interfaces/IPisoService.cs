using System.Collections.Generic;
using HotelManager.Business.Dtos;

namespace HotelManager.Business.Interfaces;

public interface IPisoService
{
    Task<PisoDto> CrearAsync(PisoDto dto);
    Task<PisoDto> ActualizarAsync(PisoDto dto);
    Task ActivarAsync(int idPiso);
    Task DesactivarAsync(int idPiso);
    Task EliminarAsync(int idPiso);
    Task<PisoDto> ObtenerPorIdAsync(int idPiso);
    Task<IEnumerable<PisoDto>> ListarAsync();
    Task<IEnumerable<PisoDto>> ListarPorHotelAsync(int idHotel);
}
