using System;
using System.Collections.Generic;
using System.Linq;
using HotelManager.Business.Dtos;
using HotelManager.Business.Exceptions;
using HotelManager.Business.Interfaces;
using HotelManager.Domain.Entities;
using HotelManager.Domain.Repositorios;

namespace HotelManager.Business.Services;

public class HuespedService : IHuespedService
{
    private readonly IHuespedRepository _huespedRepository;

    public HuespedService(IHuespedRepository huespedRepository)
    {
        _huespedRepository = huespedRepository;
    }

   
    public async Task<HuespedDto> RegistrarAsync(HuespedDto dto)
    {
        Validar(dto);

        if ((await BuscarExactoAsync(dto.Documento.Trim())) != null)
            throw new BusinessException("Ya existe un huésped registrado con ese documento.");

        var huesped = new Huesped
        {
            Nombre = dto.Nombre.Trim(),
            Documento = dto.Documento.Trim(),
            Telefono = dto.Telefono?.Trim(),
            Correo = dto.Correo?.Trim()
        };

        huesped.IdHuesped = await _huespedRepository.AddAsync(huesped);
        return ToDto(huesped);
    }

    public async Task<HuespedDto> ActualizarAsync(HuespedDto dto)
    {
        Validar(dto);

        var huesped = await _huespedRepository.GetByIdAsync(dto.IdHuesped);
        if (huesped == null)
            throw new BusinessException("El huésped no existe.");

        var otro = await BuscarExactoAsync(dto.Documento.Trim());
        if (otro != null && otro.IdHuesped != huesped.IdHuesped)
            throw new BusinessException("Ya existe otro huésped con ese documento.");

        huesped.Nombre = dto.Nombre.Trim();
        huesped.Documento = dto.Documento.Trim();
        huesped.Telefono = dto.Telefono?.Trim();
        huesped.Correo = dto.Correo?.Trim();

        await _huespedRepository.UpdateAsync(huesped);
        return ToDto(huesped);
    }

    public async Task<HuespedDto> ObtenerPorIdAsync(int idHuesped)
    {
        var h = await _huespedRepository.GetByIdAsync(idHuesped);
        if (h == null) throw new BusinessException("El huésped no existe.");
        return ToDto(h);
    }

    public async Task<HuespedDto> BuscarPorDocumentoAsync(string documento)
    {
        if (string.IsNullOrWhiteSpace(documento))
            throw new BusinessException("Debe indicar un documento.");

        var h = await BuscarExactoAsync(documento.Trim());
        return h == null ? null : ToDto(h);
    }

    public async Task<IEnumerable<HuespedDto>> ListarAsync()
    {
        return (await _huespedRepository.GetAllAsync()).Select(ToDto).ToList();
    }

    
    private async Task<Huesped> BuscarExactoAsync(string documento)
    {
        return await _huespedRepository.GetByDocumentoAsync(documento);
    }

    private static void Validar(HuespedDto dto)
    {
        if (dto == null) throw new BusinessException("Los datos del huésped son obligatorios.");
        if (string.IsNullOrWhiteSpace(dto.Nombre)) throw new BusinessException("El nombre es obligatorio.");
        if (string.IsNullOrWhiteSpace(dto.Documento)) throw new BusinessException("El documento es obligatorio.");

        
        if (string.IsNullOrWhiteSpace(dto.Correo))
            throw new BusinessException("El correo es obligatorio para enviar notificaciones.");
        if (!dto.Correo.Contains("@") || dto.Correo.StartsWith("@") || dto.Correo.EndsWith("@"))
            throw new BusinessException("El correo no tiene un formato válido.");
    }

    private static HuespedDto ToDto(Huesped h)
    {
        return new HuespedDto
        {
            IdHuesped = h.IdHuesped,
            Nombre = h.Nombre,
            Documento = h.Documento,
            Telefono = h.Telefono,
            Correo = h.Correo
        };
    }
}