using System.Collections.Generic;
using System.Linq;
using HotelManager.Business.Dtos;
using HotelManager.Business.Exceptions;
using HotelManager.Business.Interfaces;
using HotelManager.Domain.Entities;
using HotelManager.Domain.Repositorios;

namespace HotelManager.Business.Services;

public class TipoHabitacionService : ITipoHabitacionService
{
    private readonly ITipoHabitacionRepository _tipoRepository;

    public TipoHabitacionService(ITipoHabitacionRepository tipoRepository)
    {
        _tipoRepository = tipoRepository;
    }

    public async Task<TipoHabitacionDto> CrearAsync(TipoHabitacionDto dto)
    {
        Validar(dto);
        var nombre = dto.Nombre.Trim();
        if (await _tipoRepository.ExisteNombreAsync(nombre, null))
            throw new BusinessException("Ya existe un tipo de habitación con ese nombre.");

        var tipo = new TipoHabitacion
        {
            Nombre = nombre,
            Descripcion = string.IsNullOrWhiteSpace(dto.Descripcion) ? null : dto.Descripcion.Trim(),
            CapacidadMaxima = dto.CapacidadMaxima,
            TarifaBase = dto.TarifaBase,
            Estado = true
        };

        tipo.IdTipoHabitacion = await _tipoRepository.AddAsync(tipo);
        return ToDto(tipo);
    }

    public async Task<TipoHabitacionDto> ActualizarAsync(TipoHabitacionDto dto)
    {
        Validar(dto);
        var tipo = await ObtenerEntidadAsync(dto.IdTipoHabitacion);

        var nombre = dto.Nombre.Trim();
        if (await _tipoRepository.ExisteNombreAsync(nombre, tipo.IdTipoHabitacion))
            throw new BusinessException("Ya existe un tipo de habitación con ese nombre.");

        tipo.Nombre = nombre;
        tipo.Descripcion = string.IsNullOrWhiteSpace(dto.Descripcion) ? null : dto.Descripcion.Trim();
        tipo.CapacidadMaxima = dto.CapacidadMaxima;
        tipo.TarifaBase = dto.TarifaBase;

        await _tipoRepository.UpdateAsync(tipo);
        return ToDto(tipo);
    }

    public async Task ActivarAsync(int idTipoHabitacion)
    {
        var tipo = await ObtenerEntidadAsync(idTipoHabitacion);
        if (tipo.Estado) return;
        tipo.Estado = true;
        await _tipoRepository.UpdateAsync(tipo);
    }

    public async Task DesactivarAsync(int idTipoHabitacion)
    {
        var tipo = await ObtenerEntidadAsync(idTipoHabitacion);
        if (!tipo.Estado) return;
        tipo.Estado = false;
        await _tipoRepository.UpdateAsync(tipo);
    }

    public async Task EliminarAsync(int idTipoHabitacion)
    {
        await ObtenerEntidadAsync(idTipoHabitacion);
        if ((await _tipoRepository.ContarHabitacionesAsync(idTipoHabitacion)) > 0)
            throw new BusinessException("No se puede eliminar: hay habitaciones de este tipo. Desactívelo en su lugar.");
        await _tipoRepository.DeleteAsync(idTipoHabitacion);
    }

    public async Task<TipoHabitacionDto> ObtenerPorIdAsync(int idTipoHabitacion) => ToDto(await ObtenerEntidadAsync(idTipoHabitacion));

    public async Task<IEnumerable<TipoHabitacionDto>> ListarAsync()
        => (await _tipoRepository.GetAllAsync()).Select(ToDto).ToList();

    private async Task<TipoHabitacion> ObtenerEntidadAsync(int id)
    {
        var tipo = await _tipoRepository.GetByIdAsync(id);
        if (tipo == null) throw new BusinessException("El tipo de habitación no existe.");
        return tipo;
    }

    private static void Validar(TipoHabitacionDto dto)
    {
        if (dto == null) throw new BusinessException("Los datos del tipo de habitación son obligatorios.");
        if (string.IsNullOrWhiteSpace(dto.Nombre)) throw new BusinessException("El nombre es obligatorio.");
        if (dto.CapacidadMaxima <= 0) throw new BusinessException("La capacidad máxima debe ser mayor que cero.");
        if (dto.TarifaBase < 0) throw new BusinessException("La tarifa base no puede ser negativa.");
    }

    private static TipoHabitacionDto ToDto(TipoHabitacion t) => new TipoHabitacionDto
    {
        IdTipoHabitacion = t.IdTipoHabitacion,
        Nombre = t.Nombre,
        Descripcion = t.Descripcion,
        CapacidadMaxima = t.CapacidadMaxima,
        TarifaBase = t.TarifaBase,
        Estado = t.Estado ? "Activo" : "Inactivo"
    };
}
