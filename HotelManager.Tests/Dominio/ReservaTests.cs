using System;
using HotelManager.Domain.Entities;
using HotelManager.Domain.Enums;
using HotelManager.Domain.Excepciones;
using HotelManager.Domain.ValueObjects;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HotelManager.Tests.Dominio
{
    /// <summary>
    /// Reglas de la entidad Reserva probadas como objetos puros:
    /// ni repositorios, ni servicios, ni base de datos.
    /// </summary>
    [TestClass]
    public class ReservaTests
    {
        private static readonly DateTime Hoy = new DateTime(2026, 11, 30);

        private static Habitacion Habitacion(int capacidad = 2, decimal tarifa = 100m,
            EstadoHabitacion estado = EstadoHabitacion.Disponible)
            => new Habitacion { IdHabitacion = 7, Numero = "101", Capacidad = capacidad, Tarifa = tarifa, Estado = estado };

        private static Estadia Noches(int desde, int hasta) => new Estadia(Hoy.AddDays(desde), Hoy.AddDays(hasta));

        private static Reserva Existente(int id, int desde, int hasta, EstadoReserva estado, int idHabitacion = 7)
            => Reserva.Reconstituir(id, idHabitacion, 1, Hoy.AddDays(desde), Hoy.AddDays(hasta), 2, 200m, estado);

        private static Reserva Nueva(Habitacion h = null, Estadia e = null, int huespedes = 2,
            EstadoReserva estado = EstadoReserva.Confirmada, params Reserva[] existentes)
            => Reserva.Crear(1, h ?? Habitacion(), e ?? Noches(1, 3), huespedes, estado, new Tarifa[0], existentes);

        // ------------------------------------------------------------------ creacion

        [TestMethod]
        public void Crear_reserva_valida_calcula_costo_y_queda_en_el_estado_pedido()
        {
            var reserva = Nueva(e: Noches(1, 4));

            Assert.AreEqual(EstadoReserva.Confirmada, reserva.Estado);
            Assert.AreEqual(300m, reserva.CostoTotal);
            Assert.AreEqual(7, reserva.IdHabitacion);
            Assert.AreEqual(0, reserva.IdReserva, "El id lo asigna la persistencia");
            Assert.IsTrue(reserva.EstaActiva);
        }

        [TestMethod]
        public void RN011_no_admite_mas_huespedes_que_la_capacidad()
        {
            var ex = Assert.ThrowsException<DomainException>(() => Nueva(h: Habitacion(capacidad: 2), huespedes: 3));
            Assert.AreEqual(Reserva.MensajeCapacidad, ex.Message);
        }

        [TestMethod]
        public void RN011_no_admite_cero_huespedes()
        {
            Assert.ThrowsException<DomainException>(() => Nueva(huespedes: 0));
        }

        [DataTestMethod]
        [DataRow(EstadoHabitacion.Mantenimiento)]
        [DataRow(EstadoHabitacion.FueraDeServicio)]
        [DataRow(EstadoHabitacion.Inactiva)]
        public void RN007_no_se_reserva_una_habitacion_no_disponible(EstadoHabitacion estado)
        {
            var ex = Assert.ThrowsException<DomainException>(() => Nueva(h: Habitacion(estado: estado)));
            Assert.AreEqual(Reserva.MensajeHabitacionNoReservable, ex.Message);
        }

        [TestMethod]
        public void No_se_reserva_una_habitacion_sin_precio()
        {
            var ex = Assert.ThrowsException<DomainException>(() => Nueva(h: Habitacion(tarifa: 0m)));
            Assert.AreEqual(Reserva.MensajeSinPrecio, ex.Message);
        }

        [TestMethod]
        public void RN010_rechaza_solapamiento_con_reserva_activa()
        {
            var ocupada = Existente(10, 2, 5, EstadoReserva.Confirmada);
            var ex = Assert.ThrowsException<DomainException>(() => Nueva(e: Noches(1, 3), existentes: ocupada));
            Assert.AreEqual(Reserva.MensajeSolapamiento, ex.Message);
        }

        [DataTestMethod]
        [DataRow(EstadoReserva.Cancelada)]
        [DataRow(EstadoReserva.Finalizada)]
        public void RN012_reservas_canceladas_o_finalizadas_no_bloquean(EstadoReserva estado)
        {
            var inactiva = Existente(10, 1, 3, estado);
            var reserva = Nueva(e: Noches(1, 3), existentes: inactiva);
            Assert.AreEqual(EstadoReserva.Confirmada, reserva.Estado);
        }

        [TestMethod]
        public void Reservas_de_otra_habitacion_no_bloquean()
        {
            var otra = Existente(10, 1, 3, EstadoReserva.Confirmada, idHabitacion: 99);
            Nueva(e: Noches(1, 3), existentes: otra);
        }

        [TestMethod]
        public void Una_reserva_nueva_solo_puede_nacer_pendiente_o_confirmada()
        {
            Assert.ThrowsException<DomainException>(() => Nueva(estado: EstadoReserva.Finalizada));
        }

        // ------------------------------------------------------------------ transiciones

        [TestMethod]
        public void Confirmar_solo_desde_pendiente()
        {
            var pendiente = Nueva(estado: EstadoReserva.Pendiente);
            pendiente.Confirmar();
            Assert.AreEqual(EstadoReserva.Confirmada, pendiente.Estado);

            var ex = Assert.ThrowsException<DomainException>(() => pendiente.Confirmar());
            Assert.AreEqual(Reserva.MensajeConfirmarNoPendiente, ex.Message);
        }

        [TestMethod]
        public void Cancelar_dos_veces_se_rechaza()
        {
            var reserva = Nueva();
            reserva.Cancelar();
            Assert.AreEqual(EstadoReserva.Cancelada, reserva.Estado);
            Assert.IsFalse(reserva.EstaActiva);

            var ex = Assert.ThrowsException<DomainException>(() => reserva.Cancelar());
            Assert.AreEqual(Reserva.MensajeYaCancelada, ex.Message);
        }

        [TestMethod]
        public void No_permite_finalizar_una_reserva_que_no_ha_comenzado()
        {
            var reserva = Existente(1, 3, 5, EstadoReserva.Confirmada);
            var ex = Assert.ThrowsException<DomainException>(() => reserva.Finalizar(Hoy));
            Assert.AreEqual(Reserva.MensajeFinalizarFutura, ex.Message);
        }

        [TestMethod]
        public void Finaliza_una_reserva_confirmada_ya_comenzada()
        {
            var reserva = Existente(1, -2, 1, EstadoReserva.Confirmada);
            reserva.Finalizar(Hoy);
            Assert.AreEqual(EstadoReserva.Finalizada, reserva.Estado);
        }

        [TestMethod]
        public void No_permite_finalizar_una_reserva_pendiente()
        {
            var reserva = Existente(1, -2, 1, EstadoReserva.Pendiente);
            var ex = Assert.ThrowsException<DomainException>(() => reserva.Finalizar(Hoy));
            Assert.AreEqual(Reserva.MensajeFinalizarEstado, ex.Message);
        }

        [TestMethod]
        public void Modificar_recalcula_costo_y_no_choca_consigo_misma()
        {
            var reserva = Existente(1, 1, 3, EstadoReserva.Confirmada);

            // Extiende su propia estadia: la reserva original (id 1) no debe contar como solapamiento.
            reserva.Modificar(Habitacion(), Noches(1, 5), 2, new Tarifa[0], new[] { Existente(1, 1, 3, EstadoReserva.Confirmada) });

            Assert.AreEqual(EstadoReserva.Modificada, reserva.Estado);
            Assert.AreEqual(400m, reserva.CostoTotal);
            Assert.AreEqual(Hoy.AddDays(5), reserva.Salida);
        }

        [TestMethod]
        public void Modificar_una_reserva_cancelada_se_rechaza()
        {
            var reserva = Existente(1, 1, 3, EstadoReserva.Cancelada);
            var ex = Assert.ThrowsException<DomainException>(
                () => reserva.Modificar(Habitacion(), Noches(1, 5), 2, new Tarifa[0], new Reserva[0]));
            Assert.AreEqual(Reserva.MensajeModificarCancelada, ex.Message);
        }

        [TestMethod]
        public void Una_modificacion_rechazada_no_altera_la_reserva()
        {
            var reserva = Existente(1, 1, 3, EstadoReserva.Confirmada);
            var otra = Existente(2, 4, 6, EstadoReserva.Confirmada);

            Assert.ThrowsException<DomainException>(
                () => reserva.Modificar(Habitacion(), Noches(1, 5), 2, new Tarifa[0], new[] { otra }));

            Assert.AreEqual(EstadoReserva.Confirmada, reserva.Estado);
            Assert.AreEqual(Hoy.AddDays(3), reserva.Salida);
        }
    }
}
