using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace HotelManager.Business.Correo;

/// <summary>
/// Envia correos con MailKit (la libreria que Microsoft recomienda en lugar de System.Net.Mail.SmtpClient)
/// o, en modo "Carpeta", los guarda como archivos .eml para probar sin internet.
/// </summary>
public sealed class EnviadorCorreoMailKit(IOptions<OpcionesCorreo> opciones, ILogger<EnviadorCorreoMailKit> logger) : IEnviadorCorreo
{
    public OpcionesCorreo Configuracion { get; } = opciones.Value;

    public async Task EnviarAsync(MensajeCorreo mensaje, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(mensaje);
        if (!Configuracion.Habilitado)
            throw new InvalidOperationException("El envío de correos está deshabilitado (Correo:Habilitado = false).");

        var correo = Construir(mensaje);

        if (!Configuracion.UsarSmtp)
        {
            Directory.CreateDirectory(Configuracion.Carpeta);
            var archivo = Path.Combine(Configuracion.Carpeta, $"{Guid.NewGuid()}.eml");
            await correo.WriteToAsync(archivo, ct);
            logger.LogInformation("Correo guardado en {Archivo} (modo prueba)", archivo);
            return;
        }

        if (string.IsNullOrWhiteSpace(Configuracion.Usuario) || string.IsNullOrWhiteSpace(Configuracion.Clave))
            throw new InvalidOperationException("Falta configurar Correo:Usuario y Correo:Clave para enviar por SMTP.");

        using var smtp = new SmtpClient { Timeout = 20_000 };
        try
        {
            var seguridad = !Configuracion.Ssl ? SecureSocketOptions.None
                : Configuracion.Puerto == 465 ? SecureSocketOptions.SslOnConnect
                : SecureSocketOptions.StartTls;

            await smtp.ConnectAsync(Configuracion.Servidor, Configuracion.Puerto, seguridad, ct);
            await smtp.AuthenticateAsync(Configuracion.Usuario, Configuracion.Clave, ct);
            await smtp.SendAsync(correo, ct);
            await smtp.DisconnectAsync(quit: true, ct);
            logger.LogInformation("Correo enviado a {Destinatario}: {Asunto}", mensaje.Para, mensaje.Asunto);
        }
        catch (Exception ex) when (ex is AuthenticationException or SmtpCommandException or SmtpProtocolException
                                   or IOException or System.Net.Sockets.SocketException)
        {
            throw new InvalidOperationException(ExplicarError(ex), ex);
        }
    }

    private MimeMessage Construir(MensajeCorreo mensaje)
    {
        var correo = new MimeMessage();
        correo.From.Add(new MailboxAddress(Configuracion.NombreRemitente, Configuracion.Remitente));
        correo.To.Add(new MailboxAddress(mensaje.NombrePara ?? string.Empty, mensaje.Para));
        correo.Subject = mensaje.Asunto;

        // Texto plano + HTML: cada cliente de correo muestra la version que soporte.
        correo.Body = new BodyBuilder
        {
            TextBody = mensaje.CuerpoTexto ?? string.Empty,
            HtmlBody = mensaje.CuerpoHtml ?? string.Empty
        }.ToMessageBody();
        return correo;
    }

    /// <summary>Traduce los errores SMTP mas comunes a un mensaje que indique que hacer.</summary>
    private string ExplicarError(Exception ex)
    {
        var detalle = ex.InnerException is null ? ex.Message : $"{ex.Message} {ex.InnerException.Message}";
        var esGmail = (Configuracion.Servidor ?? string.Empty).Contains("gmail", StringComparison.OrdinalIgnoreCase);
        var autenticacion = ex is AuthenticationException
            || (ex is SmtpCommandException cmd && (int)cmd.StatusCode is 530 or 534 or 535);

        if (esGmail && autenticacion)
            return $"Gmail rechazó el inicio de sesión de {Configuracion.Usuario}. En Correo:Clave debe ir una " +
                   "\"contraseña de aplicación\" de 16 letras (Cuenta de Google > Seguridad > Verificación en 2 pasos > " +
                   "Contraseñas de aplicaciones), no la contraseña normal de la cuenta. Detalle: " + detalle;
        if (autenticacion)
            return "El servidor SMTP rechazó el usuario o la clave (Correo:Usuario / Correo:Clave). Detalle: " + detalle;
        if (ex is IOException or System.Net.Sockets.SocketException)
            return $"No se pudo conectar con {Configuracion.Servidor}:{Configuracion.Puerto}. Revise el servidor, el puerto " +
                   "(587 con Ssl=true) y que ningún antivirus o firewall bloquee el envío. Detalle: " + detalle;
        return detalle;
    }
}
