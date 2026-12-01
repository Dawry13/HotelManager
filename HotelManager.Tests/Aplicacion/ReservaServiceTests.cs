using System;
using System.Linq;
using HotelManager.Business.Dtos;
using HotelManager.Business.Exceptions;
using HotelManager.Business.Services;
using HotelManager.Domain.Entities;
using HotelManager.Domain.Enums;
using HotelManager.Tests.Dobles;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HotelManager.Tests.Aplicacion
{
    /// <summary>
    /// Flujo completo del caso de uso de reservas (el mismo que usan Web y API)
    /// con repositorios en memoria y un reloj fijo: sin SQL Server.
    /// </summary>
    [TestClass]
    public class ReservaServiceTests
    {
        private static readonly DateTime Hoy = new DateTime(2026, 11, 30);

        private ReservaRepositorioEnMemoria _reservas;
        private HabitacionRepositorioEnMemoria _habitaciones;
        private HuespedRepositorioEnMemoria _huespedes;
        private TarifaRepositorioEnMemoria _tarifas;
        private NotificacionesEspia _notificaciones;
        private RelojFijo _reloj;
        private ReservaService _servicio;
        private int _idHabitacion;
        private int _idHuesped;

        [TestInitialize]
        public void Preparar()
        {
            _reservas = new ReservaRepositorioEnMemoria();
            _habitaciones = new HabitacionRepositorioEnMemoria();
            _huespedes = new HuespedRepositorioEnMemoria();
            _tarifas = new TarifaRepositorioEnMemoria();
            _notificaciones = new NotificacionesEspia();
            _reloj = new RelojFijo(Hoy);

            _idHabitacion = _habitaciones.Add(new Habitacion
            {
                Numero = "201", Capacidad = 2, Tarifa = 100m, Estado = EstadoHabitacion.Disponible, IdPiso = 1
            });
            _idHuesped = _huespedes.Add(new Huesped { Nombre = "Huésped de prueba", Correo = "prueba@example.test" });

            _servicio = new ReservaService(_reservas, _habitaciones, _huespedes, _tarifas, _notificaciones, _reloj);
        }

        private CrearReservaDto Solicitud(int desde, int hasta, int huespedes = 2) => new CrearReservaDto
        {
            HuespedId = _idHuesped,
            HabitacionId = _idHabitacion,
            FechaEntrada = Hoy.AddDays(desde),
            FechaSalida = Hoy.AddDays(hasta),
            CantidadHuespedes = huespedes
        };

        // ------------------------------------------------------------------ evidencias pedidas

        [TestMethod]
        public void Reserva_exitosa_se_guarda_confirmada_con_su_costo_y_se_notifica()
        {
            _tarifas.Add(new Tarifa { IdHabitacion = _idHabitacion, PrecioPorNoche = 180m, FechaInicio = Hoy.AddDays(3), FechaFin = null });

            var dto = _servicio.Crear(Solicitud(1, 4));   // noches: +1 y +2 base (100), +3 temporada (180)

            Assert.IsTrue(dto.Id > 0);
            Assert.AreEqual("Confirmada", dto.Estado);
            Assert.AreEqual(380m, dto.CostoTotal);

            var guardada = _reservas.GetById(dto.Id);
            Assert.AreEqual(EstadoReserva.Confirmada, guardada.Estado);
            Assert.AreEqual(380m, guardada.CostoTotal);

            Assert.AreEqual(1, _notificaciones.Enviadas.Count);
            Assert.AreEqual(TipoNotificacion.Confirmacion, _notificaciones.Enviadas[0].Item2);
        }

        [TestMethod]
        public void Reserva_rechazada_por_solapamiento_no_se_guarda_ni_se_notifica()
        {
            _servicio.Crear(Solicitud(1, 4));
            _notificaciones.Enviadas.Clear();

            var ex = Assert.ThrowsException<BusinessException>(() => _servicio.Crear(Solicitud(3, 6)));

            Assert.AreEqual("La habitación ya tiene una reserva activa en esas fechas.", ex.Message);
            Assert.AreEqual(1, _reservas.Inserciones, "La reserva rechazada no debe llegar a la persistencia");
            Assert.AreEqual(0, _notificaciones.Enviadas.Count);
        }

        // ------------------------------------------------------------------ resto del flujo

        [TestMethod]
        public void Reservar_tras_una_cancelacion_libera_la_habitacion()
        {
            var primera = _servicio.Crear(Solicitud(1, 4));
            _servicio.Cancelar(primera.Id);

            var segunda = _servicio.Crear(Solicitud(1, 4));
            Assert.AreEqual("Confirmada", segunda.Estado);
            Assert.AreEqual("Cancelada", _servicio.ObtenerPorId(primera.Id).Estado);
        }

        [TestMethod]
        public void Salida_el_mismo_dia_que_otra_entrada_se_permite()
        {
            _servicio.Crear(Solicitud(1, 4));
            var contigua = _servicio.Crear(Solicitud(4, 6));
            Assert.AreEqual("Confirmada", contigua.Estado);
        }

        [TestMethod]
        public void Solicitud_del_huesped_queda_pendiente_sin_correo_hasta_confirmarla()
        {
            var dto = _servicio.Solicitar(Solicitud(1, 2));
            Assert.AreEqual("Pendiente", dto.Estado);
            Assert.AreEqual(0, _notificaciones.Enviadas.Count);

            _servicio.Confirmar(dto.Id);
            Assert.AreEqual("Confirmada", _servicio.ObtenerPorId(dto.Id).Estado);
            Assert.AreEqual(TipoNotificacion.Confirmacion, _notificaciones.Enviadas.Single().Item2);
        }

        [TestMethod]
        public void Rechaza_fechas_pasadas_segun_el_reloj_inyectado()
        {
            var ex = Assert.ThrowsException<BusinessException>(() => _servicio.Crear(Solicitud(-1, 2)));
            Assert.AreEqual("No se permiten reservas en fechas pasadas.", ex.Message);
        }

        [TestMethod]
        public void Rechaza_huesped_no_registrado()
        {
            var dto = Solicitud(1, 2);
            dto.HuespedId = 999;
            var ex = Assert.ThrowsException<BusinessException>(() => _servicio.Crear(dto));
            Assert.AreEqual("El huésped no está registrado.", ex.Message);
        }

        [TestMethod]
        public void Rechaza_exceso_de_capacidad()
        {
            var ex = Assert.ThrowsException<BusinessException>(() => _servicio.Crear(Solicitud(1, 2, huespedes: 3)));
            Assert.AreEqual("La cantidad de huéspedes excede la capacidad de la habitación.", ex.Message);
        }

        [TestMethod]
        public void Modificar_persiste_el_cambio_y_notifica()
        {
            var dto = _servicio.Crear(Solicitud(1, 3));

            var modificada = _servicio.Modificar(new ModificarReservaDto
            {
                ReservaId = dto.Id, HabitacionId = _idHabitacion,
                FechaEntrada = Hoy.AddDays(1), FechaSalida = Hoy.AddDays(5), CantidadHuespedes = 1
            });

            Assert.AreEqual("Modificada", modificada.Estado);
            Assert.AreEqual(400m, _reservas.GetById(dto.Id).CostoTotal);
            Assert.AreEqual(TipoNotificacion.Modificacion, _notificaciones.Enviadas.Last().Item2);
        }

        [TestMethod]
        public void Finalizar_depende_del_reloj_y_no_de_la_fecha_real()
        {
            var dto = _servicio.Crear(Solicitud(2, 4));

            var ex = Assert.ThrowsException<BusinessException>(() => _servicio.Finalizar(dto.Id));
            Assert.AreEqual("No se puede finalizar una reserva cuya estadía aún no ha comenzado.", ex.Message);

            _reloj.Hoy = Hoy.AddDays(3);   // "pasan" tres dias
            _servicio.Finalizar(dto.Id);
            Assert.AreEqual("Finalizada", _servicio.ObtenerPorId(dto.Id).Estado);
        }

        [TestMethod]
        public void Un_fallo_de_correo_no_impide_la_reserva()
        {
            _notificaciones.Fallar = true;
            var dto = _servicio.Crear(Solicitud(1, 2));
            Assert.AreEqual("Confirmada", dto.Estado);
        }

        [TestMethod]
        public void Listar_activas_excluye_canceladas_y_terminadas()
        {
            var activa = _servicio.Crear(Solicitud(1, 2));
            var cancelada = _servicio.Crear(Solicitud(3, 4));
            _servicio.Cancelar(cancelada.Id);

            var ids = _servicio.ListarActivas().Select(r => r.Id).ToList();
            CollectionAssert.AreEqual(new[] { activa.Id }, ids);
        }
    }
}
