using System.Collections.Generic;
using System.Linq;
using HotelManager.Business.Dtos;
using HotelManager.Business.Exceptions;
using HotelManager.Business.Interfaces;
using HotelManager.Domain.Entities;
using HotelManager.Domain.Repositorios;

namespace HotelManager.Business.Services;

public class BloqueService : IBloqueService
{
    private readonly IBloqueRepository _bloqueRepository;
    private readonly IHotelRepository _hotelRepository;

    public BloqueService(IBloqueRepository bloqueRepository, IHotelRepository hotelRepository)
    {
        _bloqueRepository = bloqueRepository;
        _hotelRepository = hotelRepository;
    }

    public async Task<BloqueDto> CrearAsync(BloqueDto dto)
    {
        Validar(dto);

        var hotel = await _hotelRepository.GetByIdAsync(dto.IdHotel);
        if (hotel == null) throw new BusinessException("El hotel indicado no existe.");
        if (!hotel.Estado) throw new BusinessException("No se pueden agregar bloques a un hotel inactivo.");

        var codigo = dto.Codigo.Trim().ToUpper();
        if (await _bloqueRepository.ExisteCodigoAsync(dto.IdHotel, codigo, null))
            throw new BusinessException("Ya existe un bloque con ese código en el hotel.");

        var bloque = new Bloque
        {
            IdHotel = dto.IdHotel,
            Codigo = codigo,
            Nombre = dto.Nombre.Trim(),
            Descripcion = Limpiar(dto.Descripcion),
            Estado = true
        };

        bloque.IdBloque = await _bloqueRepository.AddAsync(bloque);
        return ToDto(bloque);
    }

    public async Task<BloqueDto> ActualizarAsync(BloqueDto dto)
    {
        Validar(dto);
        var bloque = await ObtenerEntidadAsync(dto.IdBloque);

        var codigo = dto.Codigo.Trim().ToUpper();
        if (await _bloqueRepository.ExisteCodigoAsync(bloque.IdHotel, codigo, bloque.IdBloque))
            throw new BusinessException("Ya existe un bloque con ese código en el hotel.");

        // El hotel de un bloque no se cambia: sus pisos pertenecen a ese hotel.
        bloque.Codigo = codigo;
        bloque.Nombre = dto.Nombre.Trim();
        bloque.Descripcion = Limpiar(dto.Descripcion);

        await _bloqueRepository.UpdateAsync(bloque);
        return ToDto(bloque);
    }

    public async Task ActivarAsync(int idBloque)
    {
        var bloque = await ObtenerEntidadAsync(idBloque);
        if (bloque.Estado) return;

        var hotel = await _hotelRepository.GetByIdAsync(bloque.IdHotel);
        if (hotel != null && !hotel.Estado)
            throw new BusinessException("No se puede activar un bloque de un hotel inactivo.");

        bloque.Estado = true;
        await _bloqueRepository.UpdateAsync(bloque);
    }

    public async Task DesactivarAsync(int idBloque)
    {
        var bloque = await ObtenerEntidadAsync(idBloque);
        if (!bloque.Estado) return;
        bloque.Estado = false;
        await _bloqueRepository.UpdateAsync(bloque);
    }

    public async Task EliminarAsync(int idBloque)
    {
        await ObtenerEntidadAsync(idBloque);
        if ((await _bloqueRepository.ContarPisosAsync(idBloque)) > 0)
            throw new BusinessException("No se puede eliminar: el bloque tiene pisos asociados. Desactívelo en su lugar.");
        await _bloqueRepository.DeleteAsync(idBloque);
    }

    public async Task<BloqueDto> ObtenerPorIdAsync(int idBloque) => ToDto(await ObtenerEntidadAsync(idBloque));

    public async Task<IEnumerable<BloqueDto>> ListarAsync()
        => (await _bloqueRepository.GetAllAsync()).Select(ToDto).ToList();

    public async Task<IEnumerable<BloqueDto>> ListarPorHotelAsync(int idHotel)
        => (await _bloqueRepository.GetByHotelAsync(idHotel)).Select(ToDto).ToList();

    private async Task<Bloque> ObtenerEntidadAsync(int idBloque)
    {
        var bloque = await _bloqueRepository.GetByIdAsync(idBloque);
        if (bloque == null) throw new BusinessException("El bloque no existe.");
        return bloque;
    }

    private static void Validar(BloqueDto dto)
    {
        if (dto == null) throw new BusinessException("Los datos del bloque son obligatorios.");
        if (string.IsNullOrWhiteSpace(dto.Codigo)) throw new BusinessException("El código del bloque es obligatorio.");
        if (dto.Codigo.Trim().Length > 10) throw new BusinessException("El código no puede superar 10 caracteres.");
        if (string.IsNullOrWhiteSpace(dto.Nombre)) throw new BusinessException("El nombre del bloque es obligatorio.");
    }

    private static string Limpiar(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static BloqueDto ToDto(Bloque b) => new BloqueDto
    {
        IdBloque = b.IdBloque,
        IdHotel = b.IdHotel,
        Codigo = b.Codigo,
        Nombre = b.Nombre,
        Descripcion = b.Descripcion,
        Estado = b.Estado ? "Activo" : "Inactivo"
    };
}
