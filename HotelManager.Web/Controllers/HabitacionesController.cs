using System.Collections.Generic;
using System.Linq;
using HotelManager.Business.Dtos;
using HotelManager.Business.Exceptions;
using HotelManager.Business.Interfaces;
using HotelManager.Business.Seguridad;
using HotelManager.Domain.Enums;
using HotelManager.Web.Helpers;
using HotelManager.Web.Infrastructure;
using HotelManager.Web.Models;

namespace HotelManager.Web.Controllers;

/// <summary>
/// CU-003 Gestionar habitaciones y CU-004 Actualizar estado de habitacion
/// (RF-003, RF-004) - RN-004, RN-005, RN-006, RN-007.
/// </summary>
[Autorizar(Roles.Administrador)]
public class HabitacionesController : BaseController
{
    private readonly IHabitacionService _habitacionService;
    private readonly IHotelService _hotelService;
    private readonly IPisoService _pisoService;
    private readonly IBloqueService _bloqueService;
    private readonly ITipoHabitacionService _tipoService;

    public HabitacionesController(IHabitacionService habitacionService, IHotelService hotelService,
                                  IPisoService pisoService, IBloqueService bloqueService,
                                  ITipoHabitacionService tipoService)
    {
        _habitacionService = habitacionService;
        _hotelService = hotelService;
        _pisoService = pisoService;
        _bloqueService = bloqueService;
        _tipoService = tipoService;
    }

    // GET: /Habitaciones?idHotel=1&idTipo=2&estado=Disponible
    public async Task<ActionResult> Index(int? idHotel, int? idTipo, EstadoHabitacion? estado)
    {
        var hoteles = (await _hotelService.ListarAsync()).ToList();
        var tipos = (await _tipoService.ListarAsync()).ToList();

        var habitaciones = (idHotel.HasValue ? (await _habitacionService.ListarPorHotelAsync(idHotel.Value)) : await _habitacionService.ListarAsync())
            .Where(h => !idTipo.HasValue || h.IdTipoHabitacion == idTipo)
            .Where(h => !estado.HasValue || EstadoHelper.Parse(h.Estado) == estado.Value);

        var lista = await ConstruirListadoAsync(habitaciones, hoteles, tipos);

        ViewBag.Hoteles = HotelesSelect(hoteles, idHotel, false);
        ViewBag.Tipos = new SelectList(
            tipos.OrderBy(t => t.Nombre).Select(t => new { t.IdTipoHabitacion, Nombre = TextoHelper.Titulo(t.Nombre) }),
            "IdTipoHabitacion", "Nombre", idTipo);
        ViewBag.Estados = EstadoHelper.OpcionesHabitacion(estado);
        ViewBag.IdHotel = idHotel;
        return View(lista);
    }

    // GET: /Habitaciones/Crear?idHotel=1&idPiso=3
    public async Task<ActionResult> Crear(int? idHotel, int? idPiso)
    {
        if (!idHotel.HasValue && idPiso.HasValue)
        {
            try { idHotel = (await _pisoService.ObtenerPorIdAsync(idPiso.Value)).IdHotel; }
            catch (BusinessException) { idPiso = null; }
        }

        var vm = new HabitacionViewModel { IdHotel = idHotel, IdPiso = idPiso, Capacidad = 1 };
        await CargarListasAsync(vm);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<ActionResult> Crear(HabitacionViewModel vm, string returnUrl)
    {
        if (ModelState.IsValid)
        {
            var dto = new HabitacionDto
            {
                IdPiso = vm.IdPiso.Value,
                IdTipoHabitacion = vm.IdTipoHabitacion,
                Numero = vm.Numero,
                Capacidad = vm.Capacidad.Value,
                Tarifa = vm.Tarifa.Value,
                Caracteristicas = vm.TodasLasCaracteristicas()
            };
            if (await EjecutarAsync(async () => await _habitacionService.CrearAsync(dto)))
            {
                Exito("Habitación " + dto.Numero + " registrada correctamente.");
                return VolverA(returnUrl, true) ?? RedirectToAction("Index", new { idHotel = vm.IdHotel });
            }
        }
        var volver = VolverA(returnUrl, false);
        if (volver != null) return volver;
        await CargarListasAsync(vm);
        return View(vm);
    }

    // GET: /Habitaciones/Editar/5
    public async Task<ActionResult> Editar(int id)
    {
        try
        {
            var vm = ToViewModel(await _habitacionService.ObtenerPorIdAsync(id));
            await CompletarUbicacionAsync(vm);
            await CargarListasAsync(vm);
            return View(vm);
        }
        catch (BusinessException ex) { Error(ex.Message); return RedirectToAction("Index"); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<ActionResult> Editar(HabitacionViewModel vm)
    {
        if (ModelState.IsValid)
        {
            var dto = new HabitacionDto
            {
                IdHabitacion = vm.IdHabitacion,
                IdPiso = vm.IdPiso.Value,
                IdTipoHabitacion = vm.IdTipoHabitacion,
                Numero = vm.Numero,
                Capacidad = vm.Capacidad.Value,
                Tarifa = vm.Tarifa.Value,
                Caracteristicas = vm.TodasLasCaracteristicas()
            };
            if (await EjecutarAsync(async () => await _habitacionService.ActualizarAsync(dto)))
            {
                Exito("Habitación actualizada correctamente.");
                return RedirectToAction("Index", new { idHotel = vm.IdHotel });
            }
        }
        await CompletarUbicacionAsync(vm);
        await CargarListasAsync(vm);
        return View(vm);
    }

    // POST: /Habitaciones/CambiarEstado  (CU-004)
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<ActionResult> CambiarEstado(int id, EstadoHabitacion nuevoEstado, string returnUrl)
    {
        await EjecutarConMensajeAsync(async () => await _habitacionService.CambiarEstadoAsync(id, nuevoEstado),
            "Estado cambiado a \"" + EstadoHelper.Texto(nuevoEstado) + "\".");

        if (Url.IsLocalUrl(returnUrl)) return Redirect(returnUrl);
        return RedirectToAction("Index");
    }

    private async Task<List<HabitacionViewModel>> ConstruirListadoAsync(IEnumerable<HabitacionDto> habitaciones,
                                                       List<HotelDto> hoteles, List<TipoHabitacionDto> tipos)
    {
        var nombresHotel = hoteles.ToDictionary(h => h.IdHotel, h => h.Nombre);
        var nombresTipo = tipos.ToDictionary(t => t.IdTipoHabitacion, t => t.Nombre);
        var pisos = (await _pisoService.ListarAsync()).ToDictionary(p => p.IdPiso);
        var bloques = (await _bloqueService.ListarAsync()).ToDictionary(b => b.IdBloque);

        return habitaciones.Select(h =>
        {
            var vm = ToViewModel(h);
            PisoDto piso;
            if (pisos.TryGetValue(h.IdPiso, out piso))
            {
                vm.IdHotel = piso.IdHotel;
                vm.DescripcionPiso = EtiquetaPiso(piso, bloques);
                vm.NombreHotel = nombresHotel.ContainsKey(piso.IdHotel) ? nombresHotel[piso.IdHotel] : "";
            }
            vm.NombreTipo = h.IdTipoHabitacion.HasValue && nombresTipo.ContainsKey(h.IdTipoHabitacion.Value)
                ? nombresTipo[h.IdTipoHabitacion.Value] : "—";
            return vm;
        })
        .OrderBy(h => h.NombreHotel).ThenBy(h => h.Numero)
        .ToList();
    }

    private async Task CompletarUbicacionAsync(HabitacionViewModel vm)
    {
        var piso = await _pisoService.ObtenerPorIdAsync(vm.IdPiso.Value);
        var bloques = (await _bloqueService.ListarPorHotelAsync(piso.IdHotel)).ToDictionary(b => b.IdBloque);
        vm.IdHotel = piso.IdHotel;
        vm.DescripcionPiso = EtiquetaPiso(piso, bloques);
        vm.NombreHotel = (await _hotelService.ObtenerPorIdAsync(piso.IdHotel)).Nombre;
    }

    private async Task CargarListasAsync(HabitacionViewModel vm)
    {
        ViewBag.Hoteles = HotelesSelect(await _hotelService.ListarAsync(), vm.IdHotel, true);

        var pisos = new List<SelectListItem>();
        if (vm.IdHotel.HasValue)
        {
            var bloques = (await _bloqueService.ListarPorHotelAsync(vm.IdHotel.Value)).ToDictionary(b => b.IdBloque);
            pisos = (await _pisoService.ListarPorHotelAsync(vm.IdHotel.Value))
                .Where(p => EsActivo(p.Estado) || p.IdPiso == vm.IdPiso)
                .Select(p => new SelectListItem
                {
                    Value = p.IdPiso.ToString(),
                    Text = EtiquetaPiso(p, bloques),
                    Selected = p.IdPiso == vm.IdPiso
                })
                .OrderBy(i => i.Text)
                .ToList();
        }
        ViewBag.Pisos = pisos;

        // Los tipos llevan capacidad y tarifa base para autocompletar el formulario.
        ViewBag.Tipos = (await _tipoService.ListarAsync())
            .Where(t => EsActivo(t.Estado) || t.IdTipoHabitacion == vm.IdTipoHabitacion)
            .OrderBy(t => t.Nombre)
            .ToList();
    }

    private static HabitacionViewModel ToViewModel(HabitacionDto h)
    {
        return new HabitacionViewModel
        {
            IdHabitacion = h.IdHabitacion,
            IdPiso = h.IdPiso,
            IdTipoHabitacion = h.IdTipoHabitacion,
            Numero = h.Numero,
            Capacidad = h.Capacidad,
            Tarifa = h.Tarifa,
            Estado = EstadoHelper.Parse(h.Estado),
            Caracteristicas = h.Caracteristicas.Where(c => CatalogoHelper.CaracteristicasHabitacion.ContainsKey(c)).ToList(),
            OtrasCaracteristicas = CatalogoHelper.Otras(h.Caracteristicas, CatalogoHelper.CaracteristicasHabitacion)
        };
    }
}
