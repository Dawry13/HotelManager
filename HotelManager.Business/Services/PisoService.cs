using System.Collections.Generic;
using System.Linq;
using HotelManager.Business.Dtos;
using HotelManager.Business.Exceptions;
using HotelManager.Business.Interfaces;
using HotelManager.Domain.Entities;
using HotelManager.Domain.Repositorios;

namespace HotelManager.Business.Services;

public class PisoService : IPisoService
{
    private readonly IPisoRepository _pisoRepository;
    private readonly IHotelRepository _hotelRepository;
    private readonly IBloqueRepository _bloqueRepository;

    public PisoService(IPisoRepository pisoRepository, IHotelRepository hotelRepository, IBloqueRepository bloqueRepository)
    {
        _pisoRepository = pisoRepository;
        _hotelRepository = hotelRepository;
        _bloqueRepository = bloqueRepository;
    }

    // CU-002: RN-001, RN-002
    public async Task<PisoDto> CrearAsync(PisoDto dto)
    {
        if (dto == null) throw new BusinessException("Los datos del piso son obligatorios.");
        if (dto.Numero < 0) throw new BusinessException("El número de piso no es válido.");

        var hotel = await _hotelRepository.GetByIdAsync(dto.IdHotel);
        if (hotel == null) throw new BusinessException("El hotel indicado no existe.");
        if (!hotel.Estado) throw new BusinessException("No se pueden agregar pisos a un hotel inactivo.");

        await ValidarBloqueAsync(dto.IdBloque, dto.IdHotel);

        if (await _pisoRepository.ExisteNumeroActivoAsync(dto.IdHotel, dto.Numero, null))
            throw new BusinessException("Ya existe un piso activo con ese número en el hotel.");

        var piso = new Piso
        {
            Numero = dto.Numero,
            IdHotel = dto.IdHotel,
            IdBloque = dto.IdBloque,
            Estado = true
        };

        piso.IdPiso = await _pisoRepository.AddAsync(piso);
        return ToDto(piso);
    }

    public async Task<PisoDto> ActualizarAsync(PisoDto dto)
    {
        if (dto == null) throw new BusinessException("Los datos del piso son obligatorios.");
        if (dto.Numero < 0) throw new BusinessException("El número de piso no es válido.");

        var piso = await ObtenerEntidadAsync(dto.IdPiso);

        // RN-001: el piso no cambia de hotel; solo puede moverse entre bloques del mismo hotel.
        await ValidarBloqueAsync(dto.IdBloque, piso.IdHotel);

        if (piso.Estado &&
            await _pisoRepository.ExisteNumeroActivoAsync(piso.IdHotel, dto.Numero, piso.IdPiso))
            throw new BusinessException("Ya existe un piso activo con ese número en el hotel.");

        piso.Numero = dto.Numero;
        piso.IdBloque = dto.IdBloque;
        await _pisoRepository.UpdateAsync(piso);
        return ToDto(piso);
    }

    public async Task ActivarAsync(int idPiso)
    {
        var piso = await ObtenerEntidadAsync(idPiso);
        if (piso.Estado) return;

        if (await _pisoRepository.ExisteNumeroActivoAsync(piso.IdHotel, piso.Numero, piso.IdPiso))
            throw new BusinessException("No se puede activar: ya existe un piso activo con ese número.");

        piso.Estado = true;
        await _pisoRepository.UpdateAsync(piso);
    }

    public async Task DesactivarAsync(int idPiso)
    {
        var piso = await ObtenerEntidadAsync(idPiso);
        if (!piso.Estado) return;

        piso.Estado = false;
        await _pisoRepository.UpdateAsync(piso);
    }

    public async Task EliminarAsync(int idPiso)
    {
        await ObtenerEntidadAsync(idPiso);
        if ((await _pisoRepository.ContarHabitacionesAsync(idPiso)) > 0)
            throw new BusinessException("No se puede eliminar: el piso tiene habitaciones. Desactívelo en su lugar.");
        await _pisoRepository.DeleteAsync(idPiso);
    }

    public async Task<PisoDto> ObtenerPorIdAsync(int idPiso)
    {
        return ToDto(await ObtenerEntidadAsync(idPiso));
    }

    public async Task<IEnumerable<PisoDto>> ListarAsync()
    {
        return (await _pisoRepository.GetAllAsync()).Select(ToDto).ToList();
    }

    public async Task<IEnumerable<PisoDto>> ListarPorHotelAsync(int idHotel)
    {
        return (await _pisoRepository.GetByHotelAsync(idHotel)).Select(ToDto).ToList();
    }

    private async Task ValidarBloqueAsync(int? idBloque, int idHotel)
    {
        if (!idBloque.HasValue) return;

        var bloque = await _bloqueRepository.GetByIdAsync(idBloque.Value);
        if (bloque == null) throw new BusinessException("El bloque indicado no existe.");
        if (bloque.IdHotel != idHotel) throw new BusinessException("El bloque no pertenece al hotel seleccionado.");
        if (!bloque.Estado) throw new BusinessException("No se pueden asignar pisos a un bloque inactivo.");
    }

    private async Task<Piso> ObtenerEntidadAsync(int idPiso)
    {
        var piso = await _pisoRepository.GetByIdAsync(idPiso);
        if (piso == null) throw new BusinessException("El piso no existe.");
        return piso;
    }

    private static PisoDto ToDto(Piso p)
    {
        return new PisoDto
        {
            IdPiso = p.IdPiso,
            Numero = p.Numero,
            Estado = p.Estado ? "Activo" : "Inactivo",
            IdHotel = p.IdHotel,
            IdBloque = p.IdBloque
        };
    }
}
