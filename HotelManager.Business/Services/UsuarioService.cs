using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using HotelManager.Business.Dtos;
using HotelManager.Business.Exceptions;
using HotelManager.Business.Interfaces;
using HotelManager.Business.Seguridad;
using HotelManager.Domain.Entities;
using HotelManager.Domain.Enums;
using HotelManager.Domain.Repositorios;

namespace HotelManager.Business.Services;

/// <summary>RNF-001: autenticacion, cuentas y roles de los actores del sistema.</summary>
public class UsuarioService : IUsuarioService
{
    private static readonly Regex FormatoUsuario = new Regex(@"^[a-z0-9._-]{3,50}$");

    private readonly IUsuarioRepository _usuarios;
    private readonly IHuespedRepository _huespedes;
    private readonly IHuespedService _huespedService;

    public UsuarioService(IUsuarioRepository usuarios, IHuespedRepository huespedes, IHuespedService huespedService)
    {
        _usuarios = usuarios;
        _huespedes = huespedes;
        _huespedService = huespedService;
    }

    public async Task<UsuarioDto> AutenticarAsync(string nombreUsuario, string clave)
    {
        if (string.IsNullOrWhiteSpace(nombreUsuario) || string.IsNullOrEmpty(clave))
            throw new BusinessException("Ingrese su usuario y contraseña.");

        var usuario = await _usuarios.GetByNombreUsuarioAsync(Normalizar(nombreUsuario));

        // Mismo mensaje si el usuario no existe o la clave es incorrecta (no revela cuentas validas).
        if (usuario == null || !ClaveSegura.Verificar(clave, usuario.ClaveHash))
            throw new BusinessException("Usuario o contraseña incorrectos.");
        if (!usuario.Estado)
            throw new BusinessException("Su cuenta está desactivada. Comuníquese con el administrador.");

        await _usuarios.RegistrarAccesoAsync(usuario.IdUsuario);
        return ToDto(usuario);
    }

    public async Task<IEnumerable<UsuarioDto>> ListarAsync()
    {
        return (await _usuarios.GetAllAsync()).Select(ToDto).ToList();
    }

    public async Task<UsuarioDto> ObtenerPorIdAsync(int idUsuario)
    {
        return ToDto(await ObtenerEntidadAsync(idUsuario));
    }

    public async Task<UsuarioDto> CrearAsync(UsuarioDto dto, string claveInicial)
    {
        await ValidarAsync(dto, null);
        ValidarClave(claveInicial);

        var usuario = new Usuario
        {
            NombreUsuario = Normalizar(dto.NombreUsuario),
            Nombre = dto.Nombre.Trim(),
            Correo = Limpiar(dto.Correo),
            ClaveHash = ClaveSegura.Hash(claveInicial),
            Rol = dto.Rol,
            Estado = true,
            DebeCambiarClave = true,
            IdHuesped = dto.Rol == RolUsuario.Huesped ? dto.IdHuesped : null
        };
        usuario.IdUsuario = await _usuarios.AddAsync(usuario);
        return ToDto(await _usuarios.GetByIdAsync(usuario.IdUsuario));
    }

    public async Task<UsuarioDto> ActualizarAsync(UsuarioDto dto, int idUsuarioActual)
    {
        var usuario = await ObtenerEntidadAsync(dto.IdUsuario);
        await ValidarAsync(dto, usuario.IdUsuario);

        // No dejar el sistema sin administradores activos.
        if (usuario.Rol == RolUsuario.Administrador && dto.Rol != RolUsuario.Administrador
            && (await _usuarios.ContarAdministradoresActivosAsync(usuario.IdUsuario)) == 0)
            throw new BusinessException("Debe existir al menos un administrador activo.");
        if (usuario.IdUsuario == idUsuarioActual && dto.Rol != usuario.Rol)
            throw new BusinessException("No puede cambiar su propio rol.");

        usuario.NombreUsuario = Normalizar(dto.NombreUsuario);
        usuario.Nombre = dto.Nombre.Trim();
        usuario.Correo = Limpiar(dto.Correo);
        usuario.Rol = dto.Rol;
        usuario.IdHuesped = dto.Rol == RolUsuario.Huesped ? dto.IdHuesped : null;
        await _usuarios.UpdateAsync(usuario);
        return ToDto(usuario);
    }

    public async Task ActivarAsync(int idUsuario)
    {
        var usuario = await ObtenerEntidadAsync(idUsuario);
        if (usuario.Estado) return;
        usuario.Estado = true;
        await _usuarios.UpdateAsync(usuario);
    }

    public async Task DesactivarAsync(int idUsuario, int idUsuarioActual)
    {
        var usuario = await ObtenerEntidadAsync(idUsuario);
        if (!usuario.Estado) return;
        if (usuario.IdUsuario == idUsuarioActual)
            throw new BusinessException("No puede desactivar su propia cuenta.");
        if (usuario.Rol == RolUsuario.Administrador && (await _usuarios.ContarAdministradoresActivosAsync(usuario.IdUsuario)) == 0)
            throw new BusinessException("Debe existir al menos un administrador activo.");

        usuario.Estado = false;
        await _usuarios.UpdateAsync(usuario);
    }

    public async Task RestablecerClaveAsync(int idUsuario, string claveTemporal)
    {
        await ObtenerEntidadAsync(idUsuario);
        ValidarClave(claveTemporal);
        await _usuarios.CambiarClaveAsync(idUsuario, ClaveSegura.Hash(claveTemporal), true);
    }

    public async Task CambiarClaveAsync(int idUsuario, string claveActual, string claveNueva)
    {
        var usuario = await ObtenerEntidadAsync(idUsuario);
        if (!ClaveSegura.Verificar(claveActual ?? string.Empty, usuario.ClaveHash))
            throw new BusinessException("La contraseña actual no es correcta.");
        ValidarClave(claveNueva);
        if (claveNueva == claveActual)
            throw new BusinessException("La nueva contraseña debe ser distinta de la actual.");

        await _usuarios.CambiarClaveAsync(idUsuario, ClaveSegura.Hash(claveNueva), false);
    }

    public async Task<UsuarioDto> RegistrarHuespedAsync(HuespedDto huesped, string nombreUsuario, string clave)
    {
        if (huesped == null) throw new BusinessException("Los datos del huésped son obligatorios.");
        var usuarioNormalizado = Normalizar(nombreUsuario);
        await ValidarNombreUsuarioAsync(usuarioNormalizado, null);
        ValidarClave(clave);

        // Si recepcion ya lo registro (mismo documento), se vincula la cuenta a ese huesped.
        var existente = string.IsNullOrWhiteSpace(huesped.Documento) ? null : await _huespedService.BuscarPorDocumentoAsync(huesped.Documento);
        int idHuesped;
        if (existente != null)
        {
            if ((await _usuarios.GetByHuespedAsync(existente.IdHuesped)) != null)
                throw new BusinessException("Ya existe una cuenta para ese documento. Inicie sesión o comuníquese con recepción.");
            if (!string.Equals((existente.Correo ?? "").Trim(), (huesped.Correo ?? "").Trim(), StringComparison.OrdinalIgnoreCase))
                throw new BusinessException("Ese documento ya está registrado con otro correo. Comuníquese con recepción.");
            idHuesped = existente.IdHuesped;
        }
        else
        {
            idHuesped = (await _huespedService.RegistrarAsync(huesped)).IdHuesped;
        }

        var datos = await _huespedes.GetByIdAsync(idHuesped);
        var usuario = new Usuario
        {
            NombreUsuario = usuarioNormalizado,
            Nombre = datos.Nombre,
            Correo = datos.Correo,
            ClaveHash = ClaveSegura.Hash(clave),
            Rol = RolUsuario.Huesped,
            Estado = true,
            DebeCambiarClave = false,
            IdHuesped = idHuesped
        };
        usuario.IdUsuario = await _usuarios.AddAsync(usuario);
        return ToDto(await _usuarios.GetByIdAsync(usuario.IdUsuario));
    }

    public async Task<IList<string>> CrearUsuariosInicialesAsync(IEnumerable<CuentaInicialDto> cuentas)
    {
        var creados = new List<string>();
        if (cuentas == null) return creados;

        foreach (var cuenta in cuentas)
        {
            var nombreUsuario = Normalizar(cuenta.Usuario);
            if (string.IsNullOrEmpty(nombreUsuario) || await _usuarios.ExisteNombreUsuarioAsync(nombreUsuario, null))
                continue;

            int? idHuesped = null;
            var nombre = cuenta.Nombre;
            if (cuenta.Rol == RolUsuario.Huesped)
            {
                // Huesped de ejemplo: el primer huesped registrado que aun no tenga cuenta.
                Huesped huesped = null;
                foreach (var candidato in (await _huespedes.GetAllAsync()).OrderBy(h => h.IdHuesped))
                {
                    if (await _usuarios.GetByHuespedAsync(candidato.IdHuesped) != null) continue;
                    huesped = candidato;
                    break;
                }
                if (huesped == null) continue;
                idHuesped = huesped.IdHuesped;
                nombre = huesped.Nombre;
            }

            await _usuarios.AddAsync(new Usuario
            {
                NombreUsuario = nombreUsuario,
                Nombre = nombre,
                ClaveHash = ClaveSegura.Hash(cuenta.Clave),
                Rol = cuenta.Rol,
                Estado = true,
                DebeCambiarClave = cuenta.DebeCambiarClave,
                IdHuesped = idHuesped
            });
            creados.Add(nombreUsuario + " (" + Roles.Descripcion(cuenta.Rol) + ")");
        }

        return creados;
    }

    private async Task ValidarAsync(UsuarioDto dto, int? excluirIdUsuario)
    {
        if (dto == null) throw new BusinessException("Los datos del usuario son obligatorios.");
        await ValidarNombreUsuarioAsync(Normalizar(dto.NombreUsuario), excluirIdUsuario);
        if (string.IsNullOrWhiteSpace(dto.Nombre)) throw new BusinessException("El nombre es obligatorio.");
        if (!Enum.IsDefined(typeof(RolUsuario), dto.Rol)) throw new BusinessException("Seleccione un rol válido.");

        if (dto.Rol == RolUsuario.Huesped)
        {
            if (!dto.IdHuesped.HasValue || (await _huespedes.GetByIdAsync(dto.IdHuesped.Value)) == null)
                throw new BusinessException("Una cuenta de huésped debe estar vinculada a un huésped registrado.");
            var otro = await _usuarios.GetByHuespedAsync(dto.IdHuesped.Value);
            if (otro != null && otro.IdUsuario != excluirIdUsuario)
                throw new BusinessException("Ese huésped ya tiene una cuenta de usuario (" + otro.NombreUsuario + ").");
        }
    }

    private async Task ValidarNombreUsuarioAsync(string nombreUsuario, int? excluirIdUsuario)
    {
        if (!FormatoUsuario.IsMatch(nombreUsuario))
            throw new BusinessException("El usuario debe tener entre 3 y 50 caracteres: letras, números, punto, guion o guion bajo.");
        if (await _usuarios.ExisteNombreUsuarioAsync(nombreUsuario, excluirIdUsuario))
            throw new BusinessException("Ya existe una cuenta con ese nombre de usuario.");
    }

    private static void ValidarClave(string clave)
    {
        var error = ClaveSegura.ValidarPolitica(clave);
        if (error != null) throw new BusinessException(error);
    }

    private async Task<Usuario> ObtenerEntidadAsync(int idUsuario)
    {
        var u = await _usuarios.GetByIdAsync(idUsuario);
        if (u == null) throw new BusinessException("El usuario no existe.");
        return u;
    }

    private static string Normalizar(string nombreUsuario)
    {
        return (nombreUsuario ?? string.Empty).Trim().ToLowerInvariant();
    }

    private static string Limpiar(string s)
    {
        return string.IsNullOrWhiteSpace(s) ? null : s.Trim();
    }

    private static UsuarioDto ToDto(Usuario u)
    {
        return new UsuarioDto
        {
            IdUsuario = u.IdUsuario,
            NombreUsuario = u.NombreUsuario,
            Nombre = u.Nombre,
            Correo = u.Correo,
            Rol = u.Rol,
            RolDescripcion = Roles.Descripcion(u.Rol),
            Activo = u.Estado,
            DebeCambiarClave = u.DebeCambiarClave,
            IdHuesped = u.IdHuesped,
            FechaCreacion = u.FechaCreacion,
            UltimoAcceso = u.UltimoAcceso
        };
    }
}
