using System;
using System.Linq;
using HotelManager.Business.Dtos;
using HotelManager.Business.Exceptions;
using HotelManager.Business.Interfaces;
using HotelManager.Business.Seguridad;
using HotelManager.Web.Infrastructure;
using HotelManager.Web.Models;

namespace HotelManager.Web.Controllers;

/// <summary>CU-005 Registrar huesped (RF-005).</summary>
[Autorizar(Roles.Administrador, Roles.Recepcionista)]
public class HuespedesController : BaseController
{
    private static readonly string[] EstadosActivos = { "Pendiente", "Confirmada", "Modificada" };

    private readonly IHuespedService _huespedService;
    private readonly IReservaService _reservaService;

    public HuespedesController(IHuespedService huespedService, IReservaService reservaService)
    {
        _huespedService = huespedService;
        _reservaService = reservaService;
    }

    // GET: /Huespedes?buscar=
    public async Task<ActionResult> Index(string buscar)
    {
        var reservas = (await _reservaService.ListarAsync()).ToList();
        var lista = (await _huespedService.ListarAsync())
            .Where(h => string.IsNullOrWhiteSpace(buscar)
                        || Contiene(h.Nombre, buscar) || Contiene(h.Documento, buscar)
                        || Contiene(h.Correo, buscar) || Contiene(h.Telefono, buscar))
            .Select(h =>
            {
                var vm = ToViewModel(h);
                var suyas = reservas.Where(r => r.HuespedId == h.IdHuesped).ToList();
                vm.TotalReservas = suyas.Count;
                vm.ReservasActivas = suyas.Count(r => EstadosActivos.Contains(r.Estado));
                vm.TotalGastado = suyas.Where(r => r.Estado != "Cancelada").Sum(r => r.CostoTotal);
                return vm;
            })
            .OrderBy(h => h.Nombre)
            .ToList();

        ViewBag.Buscar = buscar;
        return View(lista);
    }

    // GET: /Huespedes/Detalle/5
    public async Task<ActionResult> Detalle(int id)
    {
        HuespedDto huesped;
        try { huesped = await _huespedService.ObtenerPorIdAsync(id); }
        catch (BusinessException ex) { Error(ex.Message); return RedirectToAction("Index"); }

        // CU-010 / RF-013: historial de reservas del huesped
        var reservas = (await _reservaService.ObtenerHistorialPorHuespedAsync(id)).ToList();
        var vm = ToViewModel(huesped);
        vm.TotalReservas = reservas.Count;
        vm.ReservasActivas = reservas.Count(r => EstadosActivos.Contains(r.Estado));
        vm.TotalGastado = reservas.Where(r => r.Estado != "Cancelada").Sum(r => r.CostoTotal);

        ViewBag.Reservas = reservas;
        ViewBag.Contexto = await CargarContextoAsync();
        return View(vm);
    }

    public ActionResult Crear(string returnUrl)
    {
        return View(new HuespedViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<ActionResult> Crear(HuespedViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);

        HuespedDto creado = null;
        if (!await EjecutarAsync(async () => creado = await _huespedService.RegistrarAsync(ToDto(vm))))
            return View(vm);

        Exito("Huésped " + Helpers.TextoHelper.Titulo(creado.Nombre) + " registrado correctamente.");
        if (!string.IsNullOrEmpty(vm.ReturnUrl) && Url.IsLocalUrl(vm.ReturnUrl))
        {
            var url = System.Text.RegularExpressions.Regex.Replace(vm.ReturnUrl, @"([?&])idHuesped=[^&]*&?", "$1").TrimEnd('?', '&');
            var separador = url.Contains("?") ? "&" : "?";
            return Redirect(url + separador + "idHuesped=" + creado.IdHuesped);
        }
        return RedirectToAction("Detalle", new { id = creado.IdHuesped });
    }

    public async Task<ActionResult> Editar(int id)
    {
        try { return View(ToViewModel(await _huespedService.ObtenerPorIdAsync(id))); }
        catch (BusinessException ex) { Error(ex.Message); return RedirectToAction("Index"); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<ActionResult> Editar(HuespedViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);
        if (!await EjecutarAsync(async () => await _huespedService.ActualizarAsync(ToDto(vm))))
            return View(vm);

        Exito("Datos del huésped actualizados.");
        return RedirectToAction("Detalle", new { id = vm.IdHuesped });
    }

    /// <summary>JSON para buscar un huesped por documento desde el formulario de reserva.</summary>
    [HttpGet]
    public async Task<JsonResult> PorDocumento(string documento)
    {
        try
        {
            var h = await _huespedService.BuscarPorDocumentoAsync(documento);
            return Json(h == null ? null : new { id = h.IdHuesped, nombre = Helpers.TextoHelper.Titulo(h.Nombre) });
        }
        catch (BusinessException)
        {
            return Json(null);
        }
    }

    private async Task<ContextoHotel> CargarContextoAsync()
    {
        var r = HttpContext.RequestServices;
        return await ContextoHotel.CargarAsync(r.GetRequiredService<IHotelService>(), r.GetRequiredService<IBloqueService>(),
            r.GetRequiredService<IPisoService>(), r.GetRequiredService<IHabitacionService>(), r.GetRequiredService<ITipoHabitacionService>(), null);
    }

    private static bool Contiene(string valor, string texto)
    {
        return !string.IsNullOrEmpty(valor) && valor.IndexOf(texto.Trim(), StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static HuespedDto ToDto(HuespedViewModel vm)
    {
        return new HuespedDto
        {
            IdHuesped = vm.IdHuesped,
            Nombre = vm.Nombre,
            Documento = vm.Documento,
            Telefono = string.IsNullOrWhiteSpace(vm.Telefono) ? null : vm.Telefono,
            Correo = vm.Correo
        };
    }

    private static HuespedViewModel ToViewModel(HuespedDto h)
    {
        return new HuespedViewModel
        {
            IdHuesped = h.IdHuesped,
            Nombre = h.Nombre,
            Documento = h.Documento,
            Telefono = h.Telefono,
            Correo = h.Correo
        };
    }
}
