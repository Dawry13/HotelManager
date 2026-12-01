using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using HotelManager.Domain.Enums;

namespace HotelManager.Domain.Entities
{
    public class Habitacion
    {
        public int IdHabitacion { get; set; }
        public string Numero { get; set; }
        public int Capacidad { get; set; }
        public decimal Tarifa { get; set; }
        public EstadoHabitacion Estado { get; set; }
        public int IdPiso { get; set; }
        public int? IdTipoHabitacion { get; set; }
        /// <summary>Caracteristicas separadas por ';' (Aire acondicionado;TV;Balcon).</summary>
        public string Caracteristicas { get; set; }

        /// <summary>RN-007: solo una habitacion disponible acepta reservas.</summary>
        public bool EsReservable => Estado == EstadoHabitacion.Disponible;

        /// <summary>RN-011: entre 1 huesped y la capacidad de la habitacion.</summary>
        public bool PuedeAlojar(int huespedes) => huespedes > 0 && huespedes <= Capacidad;
    }
}

