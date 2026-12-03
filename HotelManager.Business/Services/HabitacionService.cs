using System.Collections.Generic;
using System.Linq;
using HotelManager.Business.Catalogos;
using HotelManager.Business.Dtos;
using HotelManager.Business.Exceptions;
using HotelManager.Business.Interfaces;
using HotelManager.Domain.Entities;
using HotelManager.Domain.Enums;
using HotelManager.Domain.Repositorios;

namespace HotelManager.Business.Services;

public class HabitacionService : IHabitacionService
{
    private readonly IHabitacionRepository _habitacionRepository;
    private readonly IPisoRepository _pisoRepository;
    private readonly ITipoHabitacionRepository _tipoRepository;

    public HabitacionService(IHabitacionRepository habitacionRepository,
                             IPisoRepository pisoRepository,
                             ITipoHabitacionRepository tipoRepository)
    {
        _habitacionRepository = habitacionRepository;
        _pisoRepository = pisoRepository;
        _tipoRepository = tipoRepository;
    }

    // CU-003: RN-004, RN-005, RN-006
    public async Task<HabitacionDto> CrearAsync(HabitacionDto dto)
    {
        ValidarDatos(dto);

        var piso = await _pisoRepository.GetByIdAsync(dto.IdPiso);
        if (piso == null)
            throw new BusinessException("El piso indicado no existe.");

        if (!piso.Estado)
            throw new BusinessException("Un piso inactivo no puede recibir nuevas habitaciones.");

        await ValidarTipoAsync(dto.IdTipoHabitacion, dto.Capacidad, null);

        if (await _habitacionRepository.ExisteNumeroEnHotelAsync(piso.IdHotel, dto.Numero, null))
            throw new BusinessException("Ya existe una habitación con ese número en el hotel.");

        var habitacion = new Habitacion
        {
            Numero = dto.Numero,
            Capacidad = dto.Capacidad,
            Tarifa = dto.Tarifa,
            Estado = EstadoHabitacion.Disponible,
            IdPiso = dto.IdPiso,
            IdTipoHabitacion = dto.IdTipoHabitacion,
            Caracteristicas = Caracteristicas.Unir(dto.Caracteristicas)
        };

        habitacion.IdHabitacion = await _habitacionRepository.AddAsync(habitacion);
        return ToDto(habitacion);
    }

    public async Task<HabitacionDto> ActualizarAsync(HabitacionDto dto)
    {
        ValidarDatos(dto);

        var habitacion = await ObtenerEntidadAsync(dto.IdHabitacion);
        var piso = await _pisoRepository.GetByIdAsync(habitacion.IdPiso);

        await ValidarTipoAsync(dto.IdTipoHabitacion, dto.Capacidad, habitacion.IdTipoHabitacion);

        if (await _habitacionRepository.ExisteNumeroEnHotelAsync(piso.IdHotel, dto.Numero, habitacion.IdHabitacion))
            throw new BusinessException("Ya existe una habitación con ese número en el hotel.");

        habitacion.Numero = dto.Numero;
        habitacion.Capacidad = dto.Capacidad;
        habitacion.Tarifa = dto.Tarifa;
        habitacion.IdTipoHabitacion = dto.IdTipoHabitacion;
        habitacion.Caracteristicas = Caracteristicas.Unir(dto.Caracteristicas);

        await _habitacionRepository.UpdateAsync(habitacion);
        return ToDto(habitacion);
    }

    // CU-004: RN-007
    public async Task CambiarEstadoAsync(int idHabitacion, EstadoHabitacion nuevoEstado)
    {
        var habitacion = await ObtenerEntidadAsync(idHabitacion);
        if (habitacion.Estado == nuevoEstado) return;

        if (nuevoEstado == EstadoHabitacion.Disponible)
        {
            var piso = await _pisoRepository.GetByIdAsync(habitacion.IdPiso);
            if (piso != null && !piso.Estado)
                throw new BusinessException("No se puede marcar como disponible una habitación de un piso inactivo.");
        }

        habitacion.Estado = nuevoEstado;
        await _habitacionRepository.UpdateAsync(habitacion);
    }

    public async Task ActualizarTarifaAsync(int idHabitacion, decimal tarifa)
    {
        ValidarTarifa(tarifa);
        var habitacion = await ObtenerEntidadAsync(idHabitacion);
        if (habitacion.Tarifa == tarifa) return;
        habitacion.Tarifa = tarifa;
        await _habitacionRepository.UpdateAsync(habitacion);
    }

    public async Task<int> ActualizarTarifaHotelAsync(int idHotel, decimal tarifa)
    {
        ValidarTarifa(tarifa);
        var cambiadas = 0;
        foreach (var habitacion in (await _habitacionRepository.GetByHotelAsync(idHotel)).Where(h => h.Tarifa != tarifa))
        {
            habitacion.Tarifa = tarifa;
            await _habitacionRepository.UpdateAsync(habitacion);
            cambiadas++;
        }
        return cambiadas;
    }

    private static void ValidarTarifa(decimal tarifa)
    {
        if (tarifa <= 0) throw new BusinessException("La tarifa debe ser mayor que cero.");
        if (tarifa > 1000000) throw new BusinessException("La tarifa no puede superar RD$ 1,000,000.");
    }

    public async Task<HabitacionDto> ObtenerPorIdAsync(int idHabitacion)
    {
        return ToDto(await ObtenerEntidadAsync(idHabitacion));
    }

    public async Task<IEnumerable<HabitacionDto>> ListarAsync()
    {
        return (await _habitacionRepository.GetAllAsync()).Select(ToDto).ToList();
    }

    public async Task<IEnumerable<HabitacionDto>> ListarPorHotelAsync(int idHotel)
    {
        return (await _habitacionRepository.GetByHotelAsync(idHotel)).Select(ToDto).ToList();
    }

    private async Task ValidarTipoAsync(int? idTipo, int capacidad, int? idTipoActual)
    {
        if (!idTipo.HasValue) return;

        var tipo = await _tipoRepository.GetByIdAsync(idTipo.Value);
        if (tipo == null)
            throw new BusinessException("El tipo de habitación indicado no existe.");

        // Un tipo inactivo no se puede asignar, pero se respeta si la habitación ya lo tenía.
        if (!tipo.Estado && idTipo != idTipoActual)
            throw new BusinessException("El tipo de habitación seleccionado está inactivo.");

        if (capacidad > tipo.CapacidadMaxima)
            throw new BusinessException(
                "La capacidad (" + capacidad + ") supera la máxima del tipo " + tipo.Nombre + " (" + tipo.CapacidadMaxima + ").");
    }

    private async Task<Habitacion> ObtenerEntidadAsync(int idHabitacion)
    {
        var h = await _habitacionRepository.GetByIdAsync(idHabitacion);
        if (h == null) throw new BusinessException("La habitación no existe.");
        return h;
    }

    private static void ValidarDatos(HabitacionDto dto)
    {
        if (dto == null) throw new BusinessException("Los datos de la habitación son obligatorios.");
        if (string.IsNullOrWhiteSpace(dto.Numero)) throw new BusinessException("El número de habitación es obligatorio.");
        dto.Numero = dto.Numero.Trim();
        if (dto.Numero.Length > 10) throw new BusinessException("El número de habitación no puede superar 10 caracteres.");
        if (dto.Capacidad <= 0) throw new BusinessException("La capacidad debe ser mayor que cero.");
        if (dto.Tarifa <= 0) throw new BusinessException("La tarifa debe ser mayor que cero.");
    }

    private static HabitacionDto ToDto(Habitacion h)
    {
        return new HabitacionDto
        {
            IdHabitacion = h.IdHabitacion,
            Numero = h.Numero,
            Capacidad = h.Capacidad,
            Tarifa = h.Tarifa,
            Estado = h.Estado.ToString(),
            IdPiso = h.IdPiso,
            IdTipoHabitacion = h.IdTipoHabitacion,
            Caracteristicas = Caracteristicas.Separar(h.Caracteristicas)
        };
    }
}
