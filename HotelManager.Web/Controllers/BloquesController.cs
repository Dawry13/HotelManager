using System.Linq;
using HotelManager.Business.Dtos;
using HotelManager.Business.Exceptions;
using HotelManager.Business.Interfaces;
using HotelManager.Business.Seguridad;
using HotelManager.Web.Infrastructure;
using HotelManager.Web.Models;

namespace HotelManager.Web.Controllers;

/// <summary>Gestion de bloques (torres / edificios) de cada hotel.</summary>
[Autorizar(Roles.Administrador)]
public class BloquesController : BaseController
{
    private readonly IBloqueService _bloqueService;
    private readonly IHotelService _hotelService;
    private readonly IPisoService _pisoService;

    public BloquesController(IBloqueService bloqueService, IHotelService hotelService, IPisoService pisoService)
    {
        _bloqueService = bloqueService;
        _hotelService = hotelService;
        _pisoService = pisoService;
    }

    // GET: /Bloques?idHotel=1
    public async Task<ActionResult> Index(int? idHotel)
    {
        var hoteles = (await _hotelService.ListarAsync()).ToList();
        var nombres = hoteles.ToDictionary(h => h.IdHotel, h => h.Nombre);
        var pisos = (await _pisoService.ListarAsync()).ToList();

        var bloques = (idHotel.HasValue ? (await _bloqueService.ListarPorHotelAsync(idHotel.Value)) : await _bloqueService.ListarAsync())
            .Select(b =>
            {
                var vm = ToViewModel(b);
                vm.NombreHotel = nombres.ContainsKey(b.IdHotel) ? nombres[b.IdHotel] : "";
                vm.TotalPisos = pisos.Count(p => p.IdBloque == b.IdBloque);
                return vm;
            })
            .OrderBy(b => b.NombreHotel).ThenBy(b => b.Codigo)
            .ToList();

        ViewBag.Hoteles = HotelesSelect(hoteles, idHotel, false);
        ViewBag.IdHotel = idHotel;
        return View(bloques);
    }

    // GET: /Bloques/Crear?idHotel=1
    public async Task<ActionResult> Crear(int? idHotel)
    {
        await CargarHotelesAsync(idHotel, true);
        return View(new BloqueViewModel { IdHotel = idHotel });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<ActionResult> Crear(BloqueViewModel vm, string returnUrl)
    {
        if (ModelState.IsValid)
        {
            var dto = new BloqueDto
            {
                IdHotel = vm.IdHotel.Value,
                Codigo = vm.Codigo,
                Nombre = vm.Nombre,
                Descripcion = vm.Descripcion
            };
            if (await EjecutarAsync(async () => await _bloqueService.CrearAsync(dto)))
            {
                Exito("Bloque \"" + dto.Nombre + "\" registrado correctamente.");
                return VolverA(returnUrl, true) ?? RedirectToAction("Index", new { idHotel = vm.IdHotel });
            }
        }
        var volver = VolverA(returnUrl, false);
        if (volver != null) return volver;
        await CargarHotelesAsync(vm.IdHotel, true);
        return View(vm);
    }

    // GET: /Bloques/Editar/5
    public async Task<ActionResult> Editar(int id)
    {
        try
        {
            var vm = ToViewModel(await _bloqueService.ObtenerPorIdAsync(id));
            vm.NombreHotel = (await _hotelService.ObtenerPorIdAsync(vm.IdHotel.Value)).Nombre;
            return View(vm);
        }
        catch (BusinessException ex) { Error(ex.Message); return RedirectToAction("Index"); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<ActionResult> Editar(BloqueViewModel vm)
    {
        if (ModelState.IsValid)
        {
            var dto = new BloqueDto
            {
                IdBloque = vm.IdBloque,
                IdHotel = vm.IdHotel.Value,
                Codigo = vm.Codigo,
                Nombre = vm.Nombre,
                Descripcion = vm.Descripcion
            };
            if (await EjecutarAsync(async () => await _bloqueService.ActualizarAsync(dto)))
            {
                Exito("Bloque actualizado correctamente.");
                return RedirectToAction("Index", new { idHotel = vm.IdHotel });
            }
        }
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<ActionResult> CambiarEstado(int id, int? idHotel)
    {
        await EjecutarConMensajeAsync(async () =>
        {
            var bloque = await _bloqueService.ObtenerPorIdAsync(id);
            if (EsActivo(bloque.Estado)) await _bloqueService.DesactivarAsync(id);
            else await _bloqueService.ActivarAsync(id);
        }, "Estado del bloque actualizado.");
        return RedirectToAction("Index", new { idHotel });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<ActionResult> Eliminar(int id, int? idHotel)
    {
        await EjecutarConMensajeAsync(async () => await _bloqueService.EliminarAsync(id), "Bloque eliminado.");
        return RedirectToAction("Index", new { idHotel });
    }

    /// <summary>JSON para listas en cascada: bloques activos de un hotel.</summary>
    [HttpGet]
    public async Task<JsonResult> PorHotel(int idHotel)
    {
        var data = (await _bloqueService.ListarPorHotelAsync(idHotel))
            .Where(b => EsActivo(b.Estado))
            .Select(b => new { id = b.IdBloque, texto = b.Codigo + " - " + Helpers.TextoHelper.Titulo(b.Nombre) });
        return Json(data);
    }

    private async Task CargarHotelesAsync(int? seleccionado, bool soloActivos)
    {
        ViewBag.Hoteles = HotelesSelect(await _hotelService.ListarAsync(), seleccionado, soloActivos);
    }

    private static BloqueViewModel ToViewModel(BloqueDto b)
    {
        return new BloqueViewModel
        {
            IdBloque = b.IdBloque,
            IdHotel = b.IdHotel,
            Codigo = b.Codigo,
            Nombre = b.Nombre,
            Descripcion = b.Descripcion,
            Estado = b.Estado
        };
    }
}
