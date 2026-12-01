// HotelManager.Domain/Repositorios/IReservaRepository.cs
using System;
using System.Collections.Generic;
using HotelManager.Domain.Entities;

namespace HotelManager.Domain.Repositorios
{
    /// <summary>
    /// Puerto de persistencia de reservas. Lo define el dominio (lo que necesita) y lo
    /// implementa la capa Data (como lo guarda). Solo expone consultas: las reglas
    /// (solapamiento, estados, costo) se evaluan en la entidad <see cref="Reserva"/>.
    /// </summary>
    public interface IReservaRepository : IBaseRepository<Reserva>
    {
        IEnumerable<Reserva> GetByHuesped(int idHuesped);

        /// <summary>
        /// Reservas de la habitacion cuya salida es posterior a <paramref name="desde"/>.
        /// Es solo un filtro de rendimiento: el dominio decide cuales bloquean (RN-010/RN-012).
        /// </summary>
        IEnumerable<Reserva> GetVigentesPorHabitacion(int idHabitacion, DateTime desde);
    }
}
