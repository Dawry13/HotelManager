using System;
using System.Collections.Generic;
using System.Linq;
using HotelManager.Business.Dtos;
using HotelManager.Business.Exceptions;
using HotelManager.Business.Interfaces;
using HotelManager.Domain.Entities;
using HotelManager.Domain.Repositorios;
using HotelManager.Domain.Servicios;
using HotelManager.Domain.ValueObjects;

namespace HotelManager.Business.Services;

public class TarifaService : ITarifaService
{
    private readonly ITarifaRepository _tarifaRepository;
    private readonly IHabitacionRepository _habitacionRepository;

    public TarifaService(ITarifaRepository tarifaRepository, IHabitacionRepository habitacionRepository)
    {
        _tarifaRepository = tarifaRepository;
        _habitacionRepository = habitacionRepository;
    }

    public async Task<decimal> ObtenerTarifaAplicableAsync(int idHabitacion, DateTime fecha)
    {
        var habitacion = await _habitacionRepository.GetByIdAsync(idHabitacion);
        if (habitacion == null)
            throw new BusinessException("La habitación no existe.");

        var tarifa = await _tarifaRepository.GetVigenteAsync(idHabitacion, fecha.Date);
        return tarifa != null ? tarifa.PrecioPorNoche : habitacion.Tarifa;
    }

    public async Task<decimal> CalcularCostoTotalAsync(int idHabitacion, DateTime entrada, DateTime salida)
    {
        if (salida.Date <= entrada.Date)
            throw new BusinessException("La fecha de salida debe ser posterior a la de entrada.");

        var habitacion = await _habitacionRepository.GetByIdAsync(idHabitacion);
        if (habitacion == null)
            throw new BusinessException("La habitación no existe.");

        // Misma regla que usa la reserva (RN-013), centralizada en el dominio.
        return CalculadoraCosto.Calcular(
            new Estadia(entrada, salida),
            habitacion.Tarifa,
            await _tarifaRepository.GetByHabitacionAsync(idHabitacion));
    }

    public async Task<IEnumerable<TarifaDto>> ListarAsync()
    {
        return (await _tarifaRepository.GetAllAsync())
            .OrderBy(t => t.IdHabitacion).ThenByDescending(t => t.FechaInicio)
            .Select(ToDto).ToList();
    }

    public async Task<IEnumerable<TarifaDto>> ListarPorHabitacionAsync(int idHabitacion)
    {
        return (await _tarifaRepository.GetByHabitacionAsync(idHabitacion)).Select(ToDto).ToList();
    }

    public async Task<TarifaDto> ObtenerPorIdAsync(int idTarifa)
    {
        return ToDto(await ObtenerEntidadAsync(idTarifa));
    }

    public async Task<TarifaDto> CrearAsync(TarifaDto dto)
    {
        await ValidarAsync(dto, null);
        var tarifa = new Tarifa
        {
            IdHabitacion = dto.IdHabitacion,
            PrecioPorNoche = dto.ValorNoche,
            FechaInicio = dto.VigenciaDesde.Date,
            FechaFin = dto.VigenciaHasta.HasValue ? dto.VigenciaHasta.Value.Date : (DateTime?)null
        };
        tarifa.IdTarifa = await _tarifaRepository.AddAsync(tarifa);
        return ToDto(tarifa);
    }

    public async Task<TarifaDto> ActualizarAsync(TarifaDto dto)
    {
        var tarifa = await ObtenerEntidadAsync(dto.IdTarifa);
        dto.IdHabitacion = tarifa.IdHabitacion;   // la tarifa no cambia de habitacion
        await ValidarAsync(dto, tarifa.IdTarifa);

        tarifa.PrecioPorNoche = dto.ValorNoche;
        tarifa.FechaInicio = dto.VigenciaDesde.Date;
        tarifa.FechaFin = dto.VigenciaHasta.HasValue ? dto.VigenciaHasta.Value.Date : (DateTime?)null;
        await _tarifaRepository.UpdateAsync(tarifa);
        return ToDto(tarifa);
    }

    public async Task EliminarAsync(int idTarifa)
    {
        await ObtenerEntidadAsync(idTarifa);
        await _tarifaRepository.DeleteAsync(idTarifa);
    }

    private async Task ValidarAsync(TarifaDto dto, int? excluirIdTarifa)
    {
        if (dto == null) throw new BusinessException("Los datos de la tarifa son obligatorios.");
        if ((await _habitacionRepository.GetByIdAsync(dto.IdHabitacion)) == null)
            throw new BusinessException("La habitación indicada no existe.");
        if (dto.ValorNoche <= 0)
            throw new BusinessException("El valor por noche debe ser mayor que cero.");
        if (dto.VigenciaHasta.HasValue && dto.VigenciaHasta.Value.Date < dto.VigenciaDesde.Date)
            throw new BusinessException("La vigencia final no puede ser anterior a la inicial.");

        // Dos tarifas de la misma habitacion no pueden tener vigencias que se crucen.
        var desde = dto.VigenciaDesde.Date;
        var hasta = dto.VigenciaHasta.HasValue ? dto.VigenciaHasta.Value.Date : DateTime.MaxValue.Date;
        var cruce = (await _tarifaRepository.GetByHabitacionAsync(dto.IdHabitacion))
            .Where(t => !excluirIdTarifa.HasValue || t.IdTarifa != excluirIdTarifa.Value)
            .FirstOrDefault(t => t.FechaInicio.Date <= hasta && (t.FechaFin ?? DateTime.MaxValue).Date >= desde);
        if (cruce != null)
            throw new BusinessException("La vigencia se cruza con otra tarifa de la habitación (desde " +
                cruce.FechaInicio.ToString("dd/MM/yyyy") + ").");
    }

    private async Task<Tarifa> ObtenerEntidadAsync(int idTarifa)
    {
        var t = await _tarifaRepository.GetByIdAsync(idTarifa);
        if (t == null) throw new BusinessException("La tarifa no existe.");
        return t;
    }

    private static TarifaDto ToDto(Tarifa t)
    {
        return new TarifaDto
        {
            IdTarifa = t.IdTarifa,
            IdHabitacion = t.IdHabitacion,
            ValorNoche = t.PrecioPorNoche,
            VigenciaDesde = t.FechaInicio,
            VigenciaHasta = t.FechaFin
        };
    }
}
