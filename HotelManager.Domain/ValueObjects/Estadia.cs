using System;
using System.Collections.Generic;
using HotelManager.Domain.Excepciones;

namespace HotelManager.Domain.ValueObjects
{
    /// <summary>
    /// Objeto de valor: periodo [Entrada, Salida) de una reserva.
    /// Centraliza RN-009 (salida posterior a la entrada, sin fechas pasadas)
    /// y RN-010 (solapamiento), que antes estaban repetidas en servicio, SQL y trigger.
    /// </summary>
    public sealed class Estadia : IEquatable<Estadia>
    {
        public const string MensajeSalidaInvalida = "La fecha de salida debe ser posterior a la de entrada.";
        public const string MensajeFechaPasada = "No se permiten reservas en fechas pasadas.";

        public DateTime Entrada { get; }
        public DateTime Salida { get; }

        // Sin validacion: solo para reconstruir datos ya guardados.
        internal Estadia(DateTime entrada, DateTime salida, bool sinValidar)
        {
            Entrada = entrada.Date;
            Salida = salida.Date;
        }

        /// <summary>Crea una estadia valida (salida posterior a la entrada).</summary>
        public Estadia(DateTime entrada, DateTime salida) : this(entrada, salida, true)
        {
            if (Salida <= Entrada)
                throw new DomainException(MensajeSalidaInvalida);
        }

        /// <summary>Estadia para una reserva nueva o modificada: tampoco puede empezar antes de hoy.</summary>
        public static Estadia ParaReserva(DateTime entrada, DateTime salida, DateTime hoy)
        {
            var estadia = new Estadia(entrada, salida);
            if (estadia.Entrada < hoy.Date)
                throw new DomainException(MensajeFechaPasada);
            return estadia;
        }

        public int Noches => (Salida - Entrada).Days;

        /// <summary>Cada noche de la estadia (la noche de salida no se cobra).</summary>
        public IEnumerable<DateTime> NochesCobradas()
        {
            for (var noche = Entrada; noche < Salida; noche = noche.AddDays(1))
                yield return noche;
        }

        /// <summary>
        /// RN-010: dos estadias se solapan si comparten al menos una noche.
        /// Una salida el mismo dia que otra entrada NO es solapamiento.
        /// </summary>
        public bool SeSolapaCon(Estadia otra)
            => otra != null && Entrada < otra.Salida && Salida > otra.Entrada;

        public bool Equals(Estadia other)
            => other != null && Entrada == other.Entrada && Salida == other.Salida;

        public override bool Equals(object obj) => Equals(obj as Estadia);

        public override int GetHashCode() => Entrada.GetHashCode() * 397 ^ Salida.GetHashCode();

        public override string ToString() => $"{Entrada:yyyy-MM-dd} -> {Salida:yyyy-MM-dd} ({Noches} noches)";
    }
}
