namespace HotelManager.Business.Correo;

/// <summary>Mensaje de correo listo para enviar.</summary>
public sealed class MensajeCorreo
{
    public string Para { get; set; }
    public string NombrePara { get; set; }
    public string Asunto { get; set; }
    public string CuerpoHtml { get; set; }
    public string CuerpoTexto { get; set; }
}

public interface IEnviadorCorreo
{
    OpcionesCorreo Configuracion { get; }

    /// <summary>Envia el mensaje. Lanza una excepcion si el envio falla.</summary>
    Task EnviarAsync(MensajeCorreo mensaje, CancellationToken ct = default);
}
