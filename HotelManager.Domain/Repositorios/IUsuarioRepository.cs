using HotelManager.Domain.Entities;

namespace HotelManager.Domain.Repositorios
{
    public interface IUsuarioRepository : IBaseRepository<Usuario>
    {
        Usuario GetByNombreUsuario(string nombreUsuario);
        Usuario GetByHuesped(int idHuesped);
        bool ExisteNombreUsuario(string nombreUsuario, int? excluirIdUsuario = null);
        int ContarAdministradoresActivos(int? excluirIdUsuario = null);
        void RegistrarAcceso(int idUsuario);
        void CambiarClave(int idUsuario, string claveHash, bool debeCambiarClave);
    }
}
