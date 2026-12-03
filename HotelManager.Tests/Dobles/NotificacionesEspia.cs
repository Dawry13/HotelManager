using HotelManager.Business.Dtos;
using HotelManager.Business.Interfaces;
using HotelManager.Domain.Enums;

namespace HotelManager.Tests.Dobles;

/// <summary>Registra las notificaciones pedidas en lugar de enviar correos.</summary>
public sealed class NotificacionesEspia : INotificacionService
{
    public List<(int IdReserva, TipoNotificacion Tipo)> Enviadas { get; } = [];
    public bool Fallar { get; set; }

    public Task<int> NotificarAsync(int idReserva, TipoNotificacion tipo)
    {
        if (Fallar) throw new InvalidOperationException("SMTP caido");
        Enviadas.Add((idReserva, tipo));
        return Task.FromResult(Enviadas.Count);
    }

    public Task<bool> EnviarAsync(int idNotificacion) => throw new NotSupportedException();
    public Task<int> EnviarPendientesAsync() => throw new NotSupportedException();
    public Task RegistrarResultadoAsync(int idNotificacion, bool enviada, string detalleError = null) => throw new NotSupportedException();
    public Task ReintentarAsync(int idNotificacion) => throw new NotSupportedException();
    public Task<int> ContarPendientesAsync() => Task.FromResult(0);
    public Task<IEnumerable<NotificacionDto>> ListarAsync() => Task.FromResult(Enumerable.Empty<NotificacionDto>());
    public Task<IEnumerable<NotificacionDto>> ListarPorReservaAsync(int idReserva) => Task.FromResult(Enumerable.Empty<NotificacionDto>());
    public string DescripcionEnvio => "espia de pruebas";
    public bool ModoPrueba => true;
}
