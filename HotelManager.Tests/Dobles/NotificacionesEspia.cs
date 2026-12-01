using System;
using System.Collections.Generic;
using HotelManager.Business.Dtos;
using HotelManager.Business.Interfaces;
using HotelManager.Domain.Enums;

namespace HotelManager.Tests.Dobles
{
    /// <summary>Registra las notificaciones pedidas en lugar de enviar correos.</summary>
    public sealed class NotificacionesEspia : INotificacionService
    {
        public List<Tuple<int, TipoNotificacion>> Enviadas { get; } = new List<Tuple<int, TipoNotificacion>>();
        public bool Fallar { get; set; }

        public int Notificar(int idReserva, TipoNotificacion tipo)
        {
            if (Fallar) throw new InvalidOperationException("SMTP caido");
            Enviadas.Add(Tuple.Create(idReserva, tipo));
            return Enviadas.Count;
        }

        public bool Enviar(int idNotificacion) => throw new NotSupportedException();
        public int EnviarPendientes() => throw new NotSupportedException();
        public void RegistrarResultado(int idNotificacion, bool enviada, string detalleError = null) => throw new NotSupportedException();
        public void Reintentar(int idNotificacion) => throw new NotSupportedException();
        public int ContarPendientes() => 0;
        public IEnumerable<NotificacionDto> Listar() => new NotificacionDto[0];
        public IEnumerable<NotificacionDto> ListarPorReserva(int idReserva) => new NotificacionDto[0];
        public string DescripcionEnvio => "espia de pruebas";
        public bool ModoPrueba => true;
    }
}
