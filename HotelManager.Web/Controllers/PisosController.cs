using System.Collections.Generic;
using System.Linq;
using HotelManager.Business.Dtos;
using HotelManager.Business.Exceptions;
using HotelManager.Business.Interfaces;
using HotelManager.Business.Seguridad;
using HotelManager.Web.Infrastructure;
using HotelManager.Web.Models;

namespace HotelManager.Web.Controllers;

/// <summary>CU-002 Gestionar pisos (RF-002) - RN-001, RN-002.</summary>
[Autorizar(Roles.Administrador)]
public class PisosController : BaseController
{
    private readonly IPisoService _pisoService;
    private readonly IHotelService _hotelService;
    private readonly IBloqueService _bloqueService;
    private readonly IHabitacionService _habitacionService;

    public PisosController(IPisoService pisoService, IHotelService hotelService,
                           IBloqueService bloqueService, IHabitacionService habitacionService)
    {
        _pisoService = pisoService;
        _hotelService = hotelService;
        _bloqueService = bloqueService;
        _habitacionService = habitacionService;
    }

    // GET: /Pisos?idHotel=1&idBloque=2
    public async Task<ActionResult> Index(int? idHotel, int? idBloque)
    {
        var hoteles = (await _hotelService.ListarAsync()).ToList();
        var nombresHotel = hoteles.ToDictionary(h => h.IdHotel, h => h.Nombre);
        var bloques = (await _bloqueService.ListarAsync()).ToDictionary(b => b.IdBloque);
        var habitaciones = (await _habitacionService.ListarAsync()).ToList();

        var pisos = (idHotel.HasValue ? (await _pisoService.ListarPorHotelAsync(idHotel.Value)) : await _pisoService.ListarAsync())
            .Where(p => !idBloque.HasValue || p.IdBloque == idBloque)
            .Select(p =>
            {
                var vm = ToViewModel(p);
                vm.NombreHotel = nombresHotel.ContainsKey(p.IdHotel) ? nombresHotel[p.IdHotel] : "";
                vm.NombreBloque = p.IdBloque.HasValue && bloques.ContainsKey(p.IdBloque.Value)
                    ? bloques[p.IdBloque.Value].Codigo + " - " + bloques[p.IdBloque.Value].Nombre : "—";
                vm.TotalHabitaciones = habitaciones.Count(h => h.IdPiso == p.IdPiso);
                return vm;
            })
            .OrderBy(p => p.NombreHotel).ThenBy(p => p.NombreBloque).ThenBy(p => p.Numero)
            .ToList();

        ViewBag.Hoteles = HotelesSelect(hoteles, idHotel, false);
        ViewBag.Bloques = new SelectList(
            bloques.Values.Where(b => !idHotel.HasValue || b.IdHotel == idHotel)
                   .OrderBy(b => b.Codigo)
                   .Select(b => new { b.IdBloque, Texto = b.Codigo + " - " + Helpers.TextoHelper.Titulo(b.Nombre) }),
            "IdBloque", "Texto", idBloque);
        ViewBag.IdHotel = idHotel;
        ViewBag.IdBloque = idBloque;
        return View(pisos);
    }

    // GET: /Pisos/Crear?idHotel=1&idBloque=2
    public async Task<ActionResult> Crear(int? idHotel, int? idBloque)
    {
        var vm = new PisoViewModel { IdHotel = idHotel, IdBloque = idBloque };
        await CargarListasAsync(vm, true);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<ActionResult> Crear(PisoViewModel vm, string returnUrl)
    {
        if (ModelState.IsValid)
        {
            var dto = new PisoDto
            {
                IdHotel = vm.IdHotel.Value,
                IdBloque = vm.IdBloque,
                Numero = vm.Numero.Value
            };
            if (await EjecutarAsync(async () => await _pisoService.CrearAsync(dto)))
            {
                Exito("Piso " + dto.Numero + " registrado correctamente.");
                return VolverA(returnUrl, true) ?? RedirectToAction("Index", new { idHotel = vm.IdHotel });
            }
        }
        var volver = VolverA(returnUrl, false);
        if (volver != null) return volver;
        await CargarListasAsync(vm, true);
        return View(vm);
    }

    // GET: /Pisos/Editar/5
    public async Task<ActionResult> Editar(int id)
    {
        try
        {
            var vm = ToViewModel(await _pisoService.ObtenerPorIdAsync(id));
            vm.NombreHotel = (await _hotelService.ObtenerPorIdAsync(vm.IdHotel.Value)).Nombre;
            await CargarListasAsync(vm, false);
            return View(vm);
        }
        catch (BusinessException ex) { Error(ex.Message); return RedirectToAction("Index"); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<ActionResult> Editar(PisoViewModel vm)
    {
        if (ModelState.IsValid)
        {
            var dto = new PisoDto
            {
                IdPiso = vm.IdPiso,
                IdHotel = vm.IdHotel.Value,
                IdBloque = vm.IdBloque,
                Numero = vm.Numero.Value
            };
            if (await EjecutarAsync(async () => await _pisoService.ActualizarAsync(dto)))
            {
                Exito("Piso actualizado correctamente.");
                return RedirectToAction("Index", new { idHotel = vm.IdHotel });
            }
        }
        await CargarListasAsync(vm, false);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<ActionResult> CambiarEstado(int id, int? idHotel)
    {
        await EjecutarConMensajeAsync(async () =>
        {
            var piso = await _pisoService.ObtenerPorIdAsync(id);
            if (EsActivo(piso.Estado)) await _pisoService.DesactivarAsync(id);
            else await _pisoService.ActivarAsync(id);
        }, "Estado del piso actualizado.");
        return RedirectToAction("Index", new { idHotel });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<ActionResult> Eliminar(int id, int? idHotel)
    {
        await EjecutarConMensajeAsync(async () => await _pisoService.EliminarAsync(id), "Piso eliminado.");
        return RedirectToAction("Index", new { idHotel });
    }

    /// <summary>JSON para listas en cascada: pisos activos de un hotel (RN-006).</summary>
    [HttpGet]
    public async Task<JsonResult> PorHotel(int idHotel)
    {
        var bloques = (await _bloqueService.ListarPorHotelAsync(idHotel)).ToDictionary(b => b.IdBloque);
        var data = (await _pisoService.ListarPorHotelAsync(idHotel))
            .Where(p => EsActivo(p.Estado))
            .Select(p => new { id = p.IdPiso, texto = EtiquetaPiso(p, bloques) })
            .OrderBy(p => p.texto);
        return Json(data);
    }

    private async Task CargarListasAsync(PisoViewModel vm, bool soloHotelesActivos)
    {
        ViewBag.Hoteles = HotelesSelect(await _hotelService.ListarAsync(), vm.IdHotel, soloHotelesActivos);

        IEnumerable<BloqueDto> bloques = vm.IdHotel.HasValue
            ? (await _bloqueService.ListarPorHotelAsync(vm.IdHotel.Value))
            : Enumerable.Empty<BloqueDto>();
        ViewBag.Bloques = new SelectList(
            bloques.Where(b => EsActivo(b.Estado) || b.IdBloque == vm.IdBloque)
                   .Select(b => new { b.IdBloque, Texto = b.Codigo + " - " + Helpers.TextoHelper.Titulo(b.Nombre) }),
            "IdBloque", "Texto", vm.IdBloque);
    }

    private static PisoViewModel ToViewModel(PisoDto p)
    {
        return new PisoViewModel
        {
            IdPiso = p.IdPiso,
            IdHotel = p.IdHotel,
            IdBloque = p.IdBloque,
            Numero = p.Numero,
            Estado = p.Estado
        };
    }
}
