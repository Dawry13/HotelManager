using System;
using System.Linq;
using HotelManager.Business.Dtos;
using HotelManager.Business.Exceptions;
using HotelManager.Business.Services;
using HotelManager.Domain.Entities;
using HotelManager.Domain.Enums;
using HotelManager.Tests.Dobles;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HotelManager.Tests.Aplicacion;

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
    private PisoRepositorioEnMemoria _pisos;
    private HotelRepositorioEnMemoria _hoteles;
    private HuespedRepositorioEnMemoria _huespedes;
    private TarifaRepositorioEnMemoria _tarifas;
    private NotificacionesEspia _notificaciones;
    private RelojFijo _reloj;
    private ReservaService _servicio;
    private int _idHabitacion;
    private int _idPiso;
    private int _idHotel;
    private int _idHuesped;

    [TestInitialize]
    public void Preparar()
    {
        _reservas = new ReservaRepositorioEnMemoria();
        _habitaciones = new HabitacionRepositorioEnMemoria();
        _pisos = new PisoRepositorioEnMemoria();
        _hoteles = new HotelRepositorioEnMemoria();
        _huespedes = new HuespedRepositorioEnMemoria();
        _tarifas = new TarifaRepositorioEnMemoria();
        _notificaciones = new NotificacionesEspia();
        _reloj = new RelojFijo(Hoy);

        _idHotel = _hoteles.Agregar(new Hotel { Nombre = "Hotel de prueba", Estado = true });
        _idPiso = _pisos.Agregar(new Piso { Numero = 2, Estado = true, IdHotel = _idHotel });
        _idHabitacion = _habitaciones.Agregar(new Habitacion
        {
            Numero = "201", Capacidad = 2, Tarifa = 100m, Estado = EstadoHabitacion.Disponible, IdPiso = _idPiso
        });
        _idHuesped = _huespedes.Agregar(new Huesped { Nombre = "Huésped de prueba", Correo = "prueba@example.test" });

        _servicio = new ReservaService(_reservas, _habitaciones, _pisos, _hoteles, _huespedes, _tarifas, _notificaciones, _reloj,
            NullLogger<ReservaService>.Instance);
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
    public async Task Reserva_exitosa_se_guarda_confirmada_con_su_costo_y_se_notifica()
    {
        _tarifas.Agregar(new Tarifa { IdHabitacion = _idHabitacion, PrecioPorNoche = 180m, FechaInicio = Hoy.AddDays(3), FechaFin = null });

        var dto = await _servicio.CrearAsync(Solicitud(1, 4));   // noches: +1 y +2 base (100), +3 temporada (180)

        Assert.IsTrue(dto.Id > 0);
        Assert.AreEqual("Confirmada", dto.Estado);
        Assert.AreEqual(380m, dto.CostoTotal);

        var guardada = _reservas.Obtener(dto.Id);
        Assert.AreEqual(EstadoReserva.Confirmada, guardada.Estado);
        Assert.AreEqual(380m, guardada.CostoTotal);

        Assert.AreEqual(1, _notificaciones.Enviadas.Count);
        Assert.AreEqual(TipoNotificacion.Confirmacion, _notificaciones.Enviadas[0].Tipo);
    }

    [TestMethod]
    public async Task Reserva_rechazada_por_solapamiento_no_se_guarda_ni_se_notifica()
    {
        await _servicio.CrearAsync(Solicitud(1, 4));
        _notificaciones.Enviadas.Clear();

        var ex = await Assert.ThrowsExceptionAsync<BusinessException>(() => _servicio.CrearAsync(Solicitud(3, 6)));

        Assert.AreEqual("La habitación ya tiene una reserva activa en esas fechas.", ex.Message);
        Assert.AreEqual(1, _reservas.Inserciones, "La reserva rechazada no debe llegar a la persistencia");
        Assert.AreEqual(0, _notificaciones.Enviadas.Count);
    }

    // ------------------------------------------------------------------ resto del flujo

    [TestMethod]
    public async Task Reservar_tras_una_cancelacion_libera_la_habitacion()
    {
        var primera = await _servicio.CrearAsync(Solicitud(1, 4));
        await _servicio.CancelarAsync(primera.Id);

        var segunda = await _servicio.CrearAsync(Solicitud(1, 4));
        Assert.AreEqual("Confirmada", segunda.Estado);
        Assert.AreEqual("Cancelada", (await _servicio.ObtenerPorIdAsync(primera.Id)).Estado);
    }

    [TestMethod]
    public async Task Salida_el_mismo_dia_que_otra_entrada_se_permite()
    {
        await _servicio.CrearAsync(Solicitud(1, 4));
        var contigua = await _servicio.CrearAsync(Solicitud(4, 6));
        Assert.AreEqual("Confirmada", contigua.Estado);
    }

    [TestMethod]
    public async Task Solicitud_del_huesped_queda_pendiente_sin_correo_hasta_confirmarla()
    {
        var dto = await _servicio.SolicitarAsync(Solicitud(1, 2));
        Assert.AreEqual("Pendiente", dto.Estado);
        Assert.AreEqual(0, _notificaciones.Enviadas.Count);

        await _servicio.ConfirmarAsync(dto.Id);
        Assert.AreEqual("Confirmada", (await _servicio.ObtenerPorIdAsync(dto.Id)).Estado);
        Assert.AreEqual(TipoNotificacion.Confirmacion, _notificaciones.Enviadas.Single().Tipo);
    }

    // ------------------------------------------------------------------ reglas que antes aplicaban los triggers

    [TestMethod]
    public async Task Rechaza_reservar_en_un_hotel_inactivo()
    {
        _hoteles.Obtener(_idHotel).Estado = false;

        var ex = await Assert.ThrowsExceptionAsync<BusinessException>(() => _servicio.CrearAsync(Solicitud(1, 2)));
        Assert.AreEqual("La habitación no está disponible para reservas.", ex.Message);
        Assert.AreEqual(0, _reservas.Inserciones);
    }

    [TestMethod]
    public async Task Rechaza_reservar_en_un_piso_inactivo()
    {
        _pisos.Obtener(_idPiso).Estado = false;

        var ex = await Assert.ThrowsExceptionAsync<BusinessException>(() => _servicio.CrearAsync(Solicitud(1, 2)));
        Assert.AreEqual("La habitación no está disponible para reservas.", ex.Message);
        Assert.AreEqual(0, _reservas.Inserciones);
    }

    [TestMethod]
    public async Task Rechaza_modificar_hacia_un_hotel_inactivo()
    {
        var dto = await _servicio.CrearAsync(Solicitud(1, 3));
        _hoteles.Obtener(_idHotel).Estado = false;

        var ex = await Assert.ThrowsExceptionAsync<BusinessException>(() => _servicio.ModificarAsync(new ModificarReservaDto
        {
            ReservaId = dto.Id, HabitacionId = _idHabitacion,
            FechaEntrada = Hoy.AddDays(1), FechaSalida = Hoy.AddDays(4), CantidadHuespedes = 1
        }));
        Assert.AreEqual("La habitación no está disponible para reservas.", ex.Message);
        Assert.AreEqual(0, _reservas.Actualizaciones);
    }

    [TestMethod]
    public async Task No_confirma_una_solicitud_si_la_habitacion_paso_a_mantenimiento()
    {
        var dto = await _servicio.SolicitarAsync(Solicitud(1, 2));
        _habitaciones.Obtener(_idHabitacion).Estado = EstadoHabitacion.Mantenimiento;

        var ex = await Assert.ThrowsExceptionAsync<BusinessException>(() => _servicio.ConfirmarAsync(dto.Id));
        Assert.AreEqual("La habitación no está disponible para reservas.", ex.Message);
        Assert.AreEqual("Pendiente", (await _servicio.ObtenerPorIdAsync(dto.Id)).Estado);
        Assert.AreEqual(0, _notificaciones.Enviadas.Count);
    }

    [TestMethod]
    public async Task No_confirma_una_solicitud_si_el_hotel_esta_inactivo()
    {
        var dto = await _servicio.SolicitarAsync(Solicitud(1, 2));
        _hoteles.Obtener(_idHotel).Estado = false;

        await Assert.ThrowsExceptionAsync<BusinessException>(() => _servicio.ConfirmarAsync(dto.Id));
        Assert.AreEqual("Pendiente", (await _servicio.ObtenerPorIdAsync(dto.Id)).Estado);
    }

    [TestMethod]
    public async Task No_confirma_una_solicitud_si_la_capacidad_bajo()
    {
        var dto = await _servicio.SolicitarAsync(Solicitud(1, 2, huespedes: 2));
        _habitaciones.Obtener(_idHabitacion).Capacidad = 1;

        var ex = await Assert.ThrowsExceptionAsync<BusinessException>(() => _servicio.ConfirmarAsync(dto.Id));
        Assert.AreEqual("La cantidad de huéspedes excede la capacidad de la habitación.", ex.Message);
    }

    [TestMethod]
    public async Task Rechaza_fechas_pasadas_segun_el_reloj_inyectado()
    {
        var ex = await Assert.ThrowsExceptionAsync<BusinessException>(() => _servicio.CrearAsync(Solicitud(-1, 2)));
        Assert.AreEqual("No se permiten reservas en fechas pasadas.", ex.Message);
    }

    [TestMethod]
    public async Task Rechaza_huesped_no_registrado()
    {
        var dto = Solicitud(1, 2);
        dto.HuespedId = 999;
        var ex = await Assert.ThrowsExceptionAsync<BusinessException>(() => _servicio.CrearAsync(dto));
        Assert.AreEqual("El huésped no está registrado.", ex.Message);
    }

    [TestMethod]
    public async Task Rechaza_exceso_de_capacidad()
    {
        var ex = await Assert.ThrowsExceptionAsync<BusinessException>(() => _servicio.CrearAsync(Solicitud(1, 2, huespedes: 3)));
        Assert.AreEqual("La cantidad de huéspedes excede la capacidad de la habitación.", ex.Message);
    }

    [TestMethod]
    public async Task Modificar_persiste_el_cambio_y_notifica()
    {
        var dto = await _servicio.CrearAsync(Solicitud(1, 3));

        var modificada = await _servicio.ModificarAsync(new ModificarReservaDto
        {
            ReservaId = dto.Id, HabitacionId = _idHabitacion,
            FechaEntrada = Hoy.AddDays(1), FechaSalida = Hoy.AddDays(5), CantidadHuespedes = 1
        });

        Assert.AreEqual("Modificada", modificada.Estado);
        Assert.AreEqual(400m, _reservas.Obtener(dto.Id).CostoTotal);
        Assert.AreEqual(TipoNotificacion.Modificacion, _notificaciones.Enviadas.Last().Tipo);
    }

    [TestMethod]
    public async Task Finalizar_depende_del_reloj_y_no_de_la_fecha_real()
    {
        var dto = await _servicio.CrearAsync(Solicitud(2, 4));

        var ex = await Assert.ThrowsExceptionAsync<BusinessException>(() => _servicio.FinalizarAsync(dto.Id));
        Assert.AreEqual("No se puede finalizar una reserva cuya estadía aún no ha comenzado.", ex.Message);

        _reloj.Hoy = Hoy.AddDays(3);   // "pasan" tres dias
        await _servicio.FinalizarAsync(dto.Id);
        Assert.AreEqual("Finalizada", (await _servicio.ObtenerPorIdAsync(dto.Id)).Estado);
    }

    [TestMethod]
    public async Task Un_fallo_de_correo_no_impide_la_reserva()
    {
        _notificaciones.Fallar = true;
        var dto = await _servicio.CrearAsync(Solicitud(1, 2));
        Assert.AreEqual("Confirmada", dto.Estado);
    }

    [TestMethod]
    public async Task Listar_activas_excluye_canceladas_y_terminadas()
    {
        var activa = await _servicio.CrearAsync(Solicitud(1, 2));
        var cancelada = await _servicio.CrearAsync(Solicitud(3, 4));
        await _servicio.CancelarAsync(cancelada.Id);

        var ids = (await _servicio.ListarActivasAsync()).Select(r => r.Id).ToList();
        CollectionAssert.AreEqual(new[] { activa.Id }, ids);
    }
}
