using System;
using System.Linq;
using HotelManager.Business.Dtos;
using HotelManager.Business.Exceptions;
using HotelManager.Business.Interfaces;
using HotelManager.Business.Seguridad;
using HotelManager.Web.Helpers;
using HotelManager.Web.Infrastructure;
using HotelManager.Web.Models;

namespace HotelManager.Web.Controllers;

/// <summary>
/// ACT-003 Huesped: "solicita una reserva y recibe informacion/notificaciones relacionadas con ella".
/// Solo ve sus propias reservas; sus solicitudes quedan Pendientes hasta que recepcion las confirma.
/// </summary>
[Autorizar(Roles.Huesped)]
public class PortalController : BaseController
{
    private readonly IReservaService _reservaService;
    private readonly IDisponibilidadService _disponibilidadService;
    private readonly INotificacionService _notificacionService;
    private readonly ITarifaService _tarifaService;
    private readonly IHotelService _hotelService;
    private readonly IBloqueService _bloqueService;
    private readonly IPisoService _pisoService;
    private readonly IHabitacionService _habitacionService;
    private readonly ITipoHabitacionService _tipoService;
    private readonly IHuespedService _huespedService;

    public PortalController(IReservaService reservaService, IDisponibilidadService disponibilidadService,
                            INotificacionService notificacionService, ITarifaService tarifaService,
                            IHotelService hotelService, IBloqueService bloqueService, IPisoService pisoService,
                            IHabitacionService habitacionService, ITipoHabitacionService tipoService,
                            IHuespedService huespedService)
    {
        _reservaService = reservaService;
        _disponibilidadService = disponibilidadService;
        _notificacionService = notificacionService;
        _tarifaService = tarifaService;
        _hotelService = hotelService;
        _bloqueService = bloqueService;
        _pisoService = pisoService;
        _habitacionService = habitacionService;
        _tipoService = tipoService;
        _huespedService = huespedService;
    }

    private int IdHuesped
    {
        get { return (UsuarioIdentidad.De(User)).IdHuesped ?? 0; }
    }

    private async Task<ContextoHotel> ContextoAsync()
    {
        return await ContextoHotel.CargarAsync(_hotelService, _bloqueService, _pisoService, _habitacionService, _tipoService, null);
    }

    // GET: /Portal  -> mis reservas y mis notificaciones
    public async Task<ActionResult> Index()
    {
        var ctx = await ContextoAsync();
        var reservas = (await _reservaService.ObtenerHistorialPorHuespedAsync(IdHuesped))
            .OrderByDescending(r => r.FechaEntrada)
            .Select(r => ToItem(r, ctx))
            .ToList();
        var ids = reservas.Select(r => r.Id).ToList();

        ViewBag.Notificaciones = (await _notificacionService.ListarAsync())
            .Where(n => ids.Contains(n.IdReserva))
            .OrderByDescending(n => n.Fecha)
            .Take(10)
            .ToList();
        ViewBag.Huesped = await _huespedService.ObtenerPorIdAsync(IdHuesped);
        return View(reservas);
    }

    // GET: /Portal/Detalle/5  -> solo si la reserva es del huesped
    public async Task<ActionResult> Detalle(int id)
    {
        ReservaDto r;
        try { r = await _reservaService.ObtenerPorIdAsync(id); }
        catch (BusinessException) { return NotFound(); }
        if (r.HuespedId != IdHuesped) return RedirectToAction("AccesoDenegado", "Cuenta");

        ViewBag.Notificaciones = (await _notificacionService.ListarPorReservaAsync(id)).ToList();
        return View(ToItem(r, await ContextoAsync()));
    }

    // GET: /Portal/Solicitar  -> buscar habitaciones disponibles (CU-006) y solicitar (ACT-003)
    public async Task<ActionResult> Solicitar(DateTime? entrada, DateTime? salida, int? huespedes, int? idHotel)
    {
        var vm = new DisponibilidadViewModel
        {
            Entrada = (entrada ?? DateTime.Today.AddDays(1)).Date,
            Salida = (salida ?? (entrada ?? DateTime.Today.AddDays(1)).AddDays(1)).Date,
            Huespedes = huespedes ?? 1,
            IdHotel = idHotel,
            IdHuesped = IdHuesped
        };

        if (entrada.HasValue)
        {
            vm.Consultado = true;
            try
            {
                var ctx = await ContextoAsync();
                vm.Resultados = (await _disponibilidadService.ConsultarAsync(new DisponibilidadRequestDto
                {
                    Entrada = vm.Entrada,
                    Salida = vm.Salida,
                    CantidadHuespedes = vm.Huespedes,
                    IdHotel = idHotel
                }))
                .Select(d => new HabitacionDisponibleViewModel
                {
                    IdHabitacion = d.IdHabitacion,
                    Numero = d.Numero,
                    Hotel = ctx.Hotel(d.IdHotel),
                    Ubicacion = ctx.UbicacionHabitacion(d.IdHabitacion),
                    Tipo = ctx.TipoDeHabitacion(d.IdHabitacion),
                    Capacidad = d.Capacidad,
                    TarifaPromedio = d.TarifaPorNoche,
                    CostoTotal = d.CostoEstimado
                })
                .OrderBy(d => d.CostoTotal)
                .ToList();
            }
            catch (BusinessException ex)
            {
                vm.Error = ex.Message;
            }
        }

        ViewBag.Hoteles = HotelesSelect(await _hotelService.ListarAsync(), idHotel, true);
        return View(vm);
    }

    // GET: /Portal/Confirmar?idHabitacion=&entrada=&salida=&huespedes=
    // Resumen de la estadia elegida en el catalogo antes de enviar la solicitud.
    public async Task<ActionResult> Confirmar(int idHabitacion, DateTime entrada, DateTime salida, int huespedes)
    {
        var ctx = await ContextoAsync();
        var idHotel = ctx.IdHotelDeHabitacion(idHabitacion);
        if (idHotel == 0) return NotFound();

        HabitacionDisponibleDto disponible = null;
        try
        {
            disponible = (await _disponibilidadService.ConsultarAsync(new DisponibilidadRequestDto
            {
                Entrada = entrada.Date,
                Salida = salida.Date,
                CantidadHuespedes = huespedes,
                IdHotel = idHotel
            })).FirstOrDefault(d => d.IdHabitacion == idHabitacion);
        }
        catch (BusinessException ex)
        {
            Error(ex.Message);
            return VolverAlHotel(idHotel, entrada, salida, huespedes);
        }

        if (disponible == null)
        {
            Error("La habitación ya no está disponible para esas fechas. Elija otra opción.");
            return VolverAlHotel(idHotel, entrada, salida, huespedes);
        }

        var hotel = ctx.Hoteles[idHotel];
        var vm = new ConfirmarReservaViewModel
        {
            IdHotel = idHotel,
            Hotel = TextoHelper.Titulo(hotel.Nombre),
            Categoria = hotel.Categoria,
            Direccion = TextoHelper.Titulo(hotel.Direccion),
            IdHabitacion = idHabitacion,
            Habitacion = disponible.Numero,
            Tipo = ctx.TipoDeHabitacion(idHabitacion),
            Ubicacion = ctx.UbicacionHabitacion(idHabitacion),
            Caracteristicas = ctx.Habitaciones[idHabitacion].Caracteristicas,
            Entrada = entrada.Date,
            Salida = salida.Date,
            Huespedes = huespedes,
            TarifaPromedio = disponible.TarifaPorNoche,
            CostoTotal = disponible.CostoEstimado,
            Huesped = (await _huespedService.ObtenerPorIdAsync(IdHuesped))
        };
        return View(vm);
    }

    private ActionResult VolverAlHotel(int idHotel, DateTime entrada, DateTime salida, int huespedes)
    {
        return RedirectToAction("Hotel", "Explorar", new
        {
            id = idHotel,
            entrada = entrada.ToString("yyyy-MM-dd"),
            salida = salida.ToString("yyyy-MM-dd"),
            huespedes
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<ActionResult> Solicitar(int idHabitacion, DateTime entrada, DateTime salida, int huespedes)
    {
        ReservaDto solicitada = null;
        var dto = new CrearReservaDto
        {
            HuespedId = IdHuesped,       // siempre el huesped de la sesion
            HabitacionId = idHabitacion,
            FechaEntrada = entrada.Date,
            FechaSalida = salida.Date,
            CantidadHuespedes = huespedes
        };

        if (await EjecutarAsync(async () => solicitada = await _reservaService.SolicitarAsync(dto)))
        {
            Exito("Solicitud #" + solicitada.Id + " enviada. Le avisaremos por correo cuando recepción la confirme.");
            return RedirectToAction("Detalle", new { id = solicitada.Id });
        }

        Error(ErroresDelModelo());
        var idHotelHabitacion = (await ContextoAsync()).IdHotelDeHabitacion(idHabitacion);
        if (idHotelHabitacion > 0) return VolverAlHotel(idHotelHabitacion, entrada, salida, huespedes);
        return RedirectToAction("Solicitar", new
        {
            entrada = entrada.ToString("yyyy-MM-dd"),
            salida = salida.ToString("yyyy-MM-dd"),
            huespedes
        });
    }

    private static ReservaItemViewModel ToItem(ReservaDto r, ContextoHotel ctx)
    {
        var idHotel = ctx.IdHotelDeHabitacion(r.HabitacionId);
        return new ReservaItemViewModel
        {
            Id = r.Id,
            IdHuesped = r.HuespedId,
            IdHabitacion = r.HabitacionId,
            Habitacion = ctx.NumeroHabitacion(r.HabitacionId),
            Ubicacion = ctx.UbicacionHabitacion(r.HabitacionId),
            Tipo = ctx.TipoDeHabitacion(r.HabitacionId),
            IdHotel = idHotel,
            Hotel = ctx.Hotel(idHotel),
            Entrada = r.FechaEntrada,
            Salida = r.FechaSalida,
            Huespedes = r.CantidadHuespedes,
            Costo = r.CostoTotal,
            Estado = r.Estado
        };
    }
}
