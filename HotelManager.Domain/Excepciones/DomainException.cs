using System;

namespace HotelManager.Domain.Excepciones
{
    /// <summary>
    /// Violacion de una regla de negocio detectada por el dominio.
    /// No depende de ninguna tecnologia: se puede lanzar y probar sin base de datos.
    /// </summary>
    public class DomainException : Exception
    {
        public DomainException(string message) : base(message) { }
    }
}
