using HotelManager.Domain.Entities;

namespace HotelManager.Domain.Repositorios;

public interface IUsuarioRepository : IBaseRepository<Usuario>
{
    Task<Usuario> GetByNombreUsuarioAsync(string nombreUsuario);
    Task<Usuario> GetByHuespedAsync(int idHuesped);
    Task<bool> ExisteNombreUsuarioAsync(string nombreUsuario, int? excluirIdUsuario = null);
    Task<int> ContarAdministradoresActivosAsync(int? excluirIdUsuario = null);
    Task RegistrarAccesoAsync(int idUsuario);
    Task CambiarClaveAsync(int idUsuario, string claveHash, bool debeCambiarClave);
}
