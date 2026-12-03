using System;
using System.Collections.Generic;
using System.Linq;
using HotelManager.Business.Dtos;
using HotelManager.Business.Exceptions;
using HotelManager.Business.Interfaces;
using HotelManager.Domain.Entities;
using HotelManager.Domain.Repositorios;

namespace HotelManager.Business.Services;

public class HistorialReservaService : IHistorialReservaService
{
    private readonly IHistorialReservaRepository _historialRepository;

    public HistorialReservaService(IHistorialReservaRepository historialRepository)
    {
        _historialRepository = historialRepository;
    }

    
    public async Task<IEnumerable<HistorialReservaDto>> ConsultarPorReservaAsync(int idReserva)
    {
        if (idReserva <= 0)
            throw new BusinessException("La reserva indicada no es válida.");

        return (await _historialRepository.GetByReservaAsync(idReserva))
            .OrderBy(h => h.FechaCambio)
            .Select(ToDto)
            .ToList();
    }

    public async Task<IEnumerable<HistorialReservaDto>> ConsultarAsync(DateTime? desde, DateTime? hasta)
    {
        if (desde.HasValue && hasta.HasValue && hasta.Value < desde.Value)
            throw new BusinessException("La fecha final no puede ser anterior a la inicial.");

        return (await _historialRepository.GetEntreAsync(desde, hasta)).Select(ToDto).ToList();
    }

    private static HistorialReservaDto ToDto(HistorialReserva h)
    {
        return new HistorialReservaDto
        {
            IdHistorial = h.IdHistorial,
            IdReserva = h.IdReserva,
            Fecha = h.FechaCambio,
            Accion = h.Accion,
            EstadoAnterior = h.EstadoAnterior.ToString(),
            EstadoNuevo = h.EstadoNuevo.ToString()
        };
    }
}