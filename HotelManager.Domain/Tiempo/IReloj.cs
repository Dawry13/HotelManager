using System;

namespace HotelManager.Domain.Tiempo
{
    /// <summary>
    /// Abstraccion de la fecha actual. Las reglas que dependen de "hoy" la reciben
    /// en lugar de leer DateTime.Today, para poder probarlas con una fecha fija.
    /// </summary>
    public interface IReloj
    {
        DateTime Hoy { get; }
    }

    /// <summary>Reloj real del sistema (se registra en la raiz de composicion).</summary>
    public sealed class RelojSistema : IReloj
    {
        public DateTime Hoy => DateTime.Today;
    }
}
