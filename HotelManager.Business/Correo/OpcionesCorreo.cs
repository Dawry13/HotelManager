namespace HotelManager.Business.Correo;

/// <summary>
/// Configuracion del envio de correos, seccion "Correo" de appsettings.json (patron Options).
/// Las credenciales (Usuario, Clave) NO van en appsettings.json: se guardan con
/// "dotnet user-secrets" en desarrollo o en variables de entorno en produccion (Correo__Clave).
/// </summary>
public sealed class OpcionesCorreo
{
    public const string Seccion = "Correo";

    /// <summary>false: las notificaciones se registran pero no se envian.</summary>
    public bool Habilitado { get; set; } = true;

    /// <summary>"Smtp" envia por el servidor indicado; "Carpeta" guarda cada correo como .eml (pruebas).</summary>
    public string Modo { get; set; } = "Carpeta";

    /// <summary>Carpeta de los .eml en modo Carpeta. Relativa a la raiz de la aplicacion.</summary>
    public string Carpeta { get; set; } = "App_Data/Correos";

    public string Remitente { get; set; } = "reservas@hotelmanager.local";
    public string NombreRemitente { get; set; } = "HotelManager Reservas";
    public string Servidor { get; set; } = "smtp.gmail.com";
    public int Puerto { get; set; } = 587;
    public bool Ssl { get; set; } = true;
    public string Usuario { get; set; }
    public string Clave { get; set; }

    public bool UsarSmtp => string.Equals(Modo, "Smtp", StringComparison.OrdinalIgnoreCase);

    /// <summary>Texto para mostrar en pantalla como esta configurado el envio.</summary>
    public string Descripcion
    {
        get
        {
            if (!Habilitado) return "Envío de correos deshabilitado (las notificaciones quedan pendientes).";
            return UsarSmtp
                ? $"SMTP {Servidor}:{Puerto}{(Ssl ? " (SSL)" : "")} · remitente {Remitente}"
                : "Modo de prueba: los correos NO se envían a internet; se guardan como archivos .eml en " + Carpeta;
        }
    }

    /// <summary>Convierte una carpeta relativa en absoluta respecto de la raiz de la aplicacion.</summary>
    public void ResolverCarpeta(string raiz)
    {
        if (!string.IsNullOrWhiteSpace(Carpeta) && !Path.IsPathRooted(Carpeta))
            Carpeta = Path.GetFullPath(Path.Combine(raiz, Carpeta.TrimStart('~', '/', '\\')));
    }
}
