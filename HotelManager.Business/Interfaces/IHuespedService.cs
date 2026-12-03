using System.Collections.Generic;
using HotelManager.Business.Dtos;

namespace HotelManager.Business.Interfaces;

public interface IHuespedService
{
    Task<HuespedDto> RegistrarAsync(HuespedDto dto);
    Task<HuespedDto> ActualizarAsync(HuespedDto dto);
    Task<HuespedDto> ObtenerPorIdAsync(int idHuesped);
    Task<HuespedDto> BuscarPorDocumentoAsync(string documento);
    Task<IEnumerable<HuespedDto>> ListarAsync();
}