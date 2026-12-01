using System.Collections.Generic;
using System.Linq;
using HotelManager.Domain.Entities;
using HotelManager.Domain.ValueObjects;

namespace HotelManager.Domain.Servicios
{
    /// <summary>
    /// Servicio de dominio (RN-013): costo de una estadia noche por noche.
    /// Para cada noche se usa la tarifa vigente mas reciente; si ninguna aplica,
    /// se cobra la tarifa base de la habitacion.
    /// Antes este calculo estaba duplicado en ReservaService y TarifaService y
    /// consultaba la base de datos en medio del calculo.
    /// </summary>
    public static class CalculadoraCosto
    {
        public static decimal Calcular(Estadia estadia, decimal tarifaBase, IEnumerable<Tarifa> tarifas)
        {
            var ordenadas = (tarifas ?? Enumerable.Empty<Tarifa>())
                .OrderByDescending(t => t.FechaInicio)   // la mas reciente gana (igual que GetVigente)
                .ToList();

            decimal total = 0m;
            foreach (var noche in estadia.NochesCobradas())
            {
                var tarifa = ordenadas.FirstOrDefault(t => t.AplicaEn(noche));
                total += tarifa != null ? tarifa.PrecioPorNoche : tarifaBase;
            }
            return total;
        }
    }
}
