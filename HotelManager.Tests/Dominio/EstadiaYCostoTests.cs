using System;
using HotelManager.Domain.Entities;
using HotelManager.Domain.Excepciones;
using HotelManager.Domain.Servicios;
using HotelManager.Domain.ValueObjects;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HotelManager.Tests.Dominio
{
    [TestClass]
    public class EstadiaTests
    {
        private static readonly DateTime Hoy = new DateTime(2026, 11, 30);

        [TestMethod]
        public void Salida_igual_o_anterior_a_la_entrada_se_rechaza()
        {
            var ex = Assert.ThrowsException<DomainException>(() => new Estadia(Hoy.AddDays(3), Hoy.AddDays(3)));
            Assert.AreEqual("La fecha de salida debe ser posterior a la de entrada.", ex.Message);
        }

        [TestMethod]
        public void Reserva_en_fecha_pasada_se_rechaza()
        {
            var ex = Assert.ThrowsException<DomainException>(() => Estadia.ParaReserva(Hoy.AddDays(-1), Hoy.AddDays(2), Hoy));
            Assert.AreEqual("No se permiten reservas en fechas pasadas.", ex.Message);
        }

        [TestMethod]
        public void Reserva_que_empieza_hoy_es_valida_y_cuenta_noches()
        {
            var estadia = Estadia.ParaReserva(Hoy, Hoy.AddDays(3), Hoy);
            Assert.AreEqual(3, estadia.Noches);
        }

        [TestMethod]
        public void Ignora_la_hora_del_dia()
        {
            var estadia = new Estadia(Hoy.AddHours(15), Hoy.AddDays(1).AddHours(11));
            Assert.AreEqual(Hoy, estadia.Entrada);
            Assert.AreEqual(1, estadia.Noches);
        }

        [DataTestMethod]
        [DataRow(1, 3, 2, 4, true,  DisplayName = "Cruce parcial")]
        [DataRow(1, 5, 2, 3, true,  DisplayName = "Una contiene a la otra")]
        [DataRow(1, 3, 3, 5, false, DisplayName = "Salida el mismo dia que la otra entrada")]
        [DataRow(3, 5, 1, 3, false, DisplayName = "Entrada el mismo dia que la otra salida")]
        [DataRow(1, 2, 5, 6, false, DisplayName = "Separadas")]
        public void RN010_solapamiento_de_estadias(int e1, int s1, int e2, int s2, bool esperado)
        {
            var a = new Estadia(Hoy.AddDays(e1), Hoy.AddDays(s1));
            var b = new Estadia(Hoy.AddDays(e2), Hoy.AddDays(s2));
            Assert.AreEqual(esperado, a.SeSolapaCon(b));
            Assert.AreEqual(esperado, b.SeSolapaCon(a), "La relacion debe ser simetrica");
        }
    }

    [TestClass]
    public class CalculadoraCostoTests
    {
        private static readonly DateTime Dia = new DateTime(2026, 12, 20);

        [TestMethod]
        public void Sin_tarifas_cobra_la_tarifa_base_por_noche()
        {
            var costo = CalculadoraCosto.Calcular(new Estadia(Dia, Dia.AddDays(3)), 100m, null);
            Assert.AreEqual(300m, costo);
        }

        [TestMethod]
        public void Tarifa_de_temporada_solo_aplica_a_sus_noches()
        {
            // Temporada del 22 al 31: noches 20 y 21 a precio base, 22 a precio de temporada.
            var temporada = new Tarifa { IdHabitacion = 1, PrecioPorNoche = 250m, FechaInicio = Dia.AddDays(2), FechaFin = Dia.AddDays(11) };
            var costo = CalculadoraCosto.Calcular(new Estadia(Dia, Dia.AddDays(3)), 100m, new[] { temporada });
            Assert.AreEqual(100m + 100m + 250m, costo);
        }

        [TestMethod]
        public void RN013_si_varias_tarifas_aplican_gana_la_mas_reciente()
        {
            var antigua = new Tarifa { PrecioPorNoche = 120m, FechaInicio = Dia.AddDays(-30), FechaFin = null };
            var reciente = new Tarifa { PrecioPorNoche = 150m, FechaInicio = Dia.AddDays(-1), FechaFin = null };
            // El orden de entrada no importa: la regla no depende de como ordene el repositorio.
            var costo = CalculadoraCosto.Calcular(new Estadia(Dia, Dia.AddDays(2)), 100m, new[] { antigua, reciente });
            Assert.AreEqual(300m, costo);
        }

        [TestMethod]
        public void La_noche_de_salida_no_se_cobra()
        {
            var soloSalida = new Tarifa { PrecioPorNoche = 999m, FechaInicio = Dia.AddDays(1), FechaFin = Dia.AddDays(1) };
            var costo = CalculadoraCosto.Calcular(new Estadia(Dia, Dia.AddDays(1)), 100m, new[] { soloSalida });
            Assert.AreEqual(100m, costo);
        }
    }
}
