using System.Collections.Generic;
using HotelManager.Business.Dtos;

namespace HotelManager.Business.Interfaces;

public interface IDisponibilidadService
{
    Task<IEnumerable<HabitacionDisponibleDto>> ConsultarAsync(DisponibilidadRequestDto request);
}