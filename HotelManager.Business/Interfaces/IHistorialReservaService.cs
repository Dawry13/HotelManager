using System;
using System.Collections.Generic;
using HotelManager.Business.Dtos;

namespace HotelManager.Business.Interfaces;

public interface IHistorialReservaService
{
    Task<IEnumerable<HistorialReservaDto>> ConsultarPorReservaAsync(int idReserva);
    Task<IEnumerable<HistorialReservaDto>> ConsultarAsync(DateTime? desde, DateTime? hasta);
}