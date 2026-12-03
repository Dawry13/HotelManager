using System.Collections.Generic;
using HotelManager.Business.Dtos;

namespace HotelManager.Business.Interfaces;

/// <summary>RNF-001: autenticacion de usuarios y administracion de cuentas y roles.</summary>
public interface IUsuarioService
{
    /// <summary>Valida usuario y clave. Lanza BusinessException si no son validos o la cuenta esta inactiva.</summary>
    Task<UsuarioDto> AutenticarAsync(string nombreUsuario, string clave);

    Task<IEnumerable<UsuarioDto>> ListarAsync();
    Task<UsuarioDto> ObtenerPorIdAsync(int idUsuario);

    /// <summary>El administrador crea una cuenta. La clave inicial obliga a cambiarla en el primer ingreso.</summary>
    Task<UsuarioDto> CrearAsync(UsuarioDto dto, string claveInicial);
    Task<UsuarioDto> ActualizarAsync(UsuarioDto dto, int idUsuarioActual);
    Task ActivarAsync(int idUsuario);
    Task DesactivarAsync(int idUsuario, int idUsuarioActual);
    Task RestablecerClaveAsync(int idUsuario, string claveTemporal);

    /// <summary>El propio usuario cambia su clave.</summary>
    Task CambiarClaveAsync(int idUsuario, string claveActual, string claveNueva);

    /// <summary>ACT-003: un huesped crea su cuenta (y su registro de huesped si no existe).</summary>
    Task<UsuarioDto> RegistrarHuespedAsync(HuespedDto huesped, string nombreUsuario, string clave);

    /// <summary>
    /// Crea las cuentas indicadas que aun no existan (por nombre de usuario).
    /// Una cuenta de huesped se vincula al primer huesped registrado que no tenga cuenta.
    /// Devuelve "usuario (rol)" de las cuentas creadas.
    /// </summary>
    Task<IList<string>> CrearUsuariosInicialesAsync(IEnumerable<CuentaInicialDto> cuentas);
}
