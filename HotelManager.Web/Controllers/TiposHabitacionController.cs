using System.Linq;
using HotelManager.Business.Dtos;
using HotelManager.Business.Exceptions;
using HotelManager.Business.Interfaces;
using HotelManager.Business.Seguridad;
using HotelManager.Web.Infrastructure;
using HotelManager.Web.Models;

namespace HotelManager.Web.Controllers;

/// <summary>Mantenimiento del catalogo de tipos de habitacion.</summary>
[Autorizar(Roles.Administrador)]
public class TiposHabitacionController : BaseController
{
    private readonly ITipoHabitacionService _tipoService;
    private readonly IHabitacionService _habitacionService;

    public TiposHabitacionController(ITipoHabitacionService tipoService, IHabitacionService habitacionService)
    {
        _tipoService = tipoService;
        _habitacionService = habitacionService;
    }

    public async Task<ActionResult> Index()
    {
        var habitaciones = (await _habitacionService.ListarAsync()).ToList();
        var tipos = (await _tipoService.ListarAsync())
            .Select(t =>
            {
                var vm = ToViewModel(t);
                vm.TotalHabitaciones = habitaciones.Count(h => h.IdTipoHabitacion == t.IdTipoHabitacion);
                return vm;
            })
            .ToList();
        return View(tipos);
    }

    public ActionResult Crear()
    {
        return View(new TipoHabitacionViewModel { CapacidadMaxima = 1 });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<ActionResult> Crear(TipoHabitacionViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);

        if (!await EjecutarAsync(async () => await _tipoService.CrearAsync(ToDto(vm))))
            return View(vm);

        Exito("Tipo de habitación \"" + vm.Nombre + "\" registrado.");
        return RedirectToAction("Index");
    }

    public async Task<ActionResult> Editar(int id)
    {
        try { return View(ToViewModel(await _tipoService.ObtenerPorIdAsync(id))); }
        catch (BusinessException ex) { Error(ex.Message); return RedirectToAction("Index"); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<ActionResult> Editar(TipoHabitacionViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);

        if (!await EjecutarAsync(async () => await _tipoService.ActualizarAsync(ToDto(vm))))
            return View(vm);

        Exito("Tipo de habitación actualizado.");
        return RedirectToAction("Index");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<ActionResult> CambiarEstado(int id)
    {
        await EjecutarConMensajeAsync(async () =>
        {
            var tipo = await _tipoService.ObtenerPorIdAsync(id);
            if (EsActivo(tipo.Estado)) await _tipoService.DesactivarAsync(id);
            else await _tipoService.ActivarAsync(id);
        }, "Estado del tipo de habitación actualizado.");
        return RedirectToAction("Index");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<ActionResult> Eliminar(int id)
    {
        await EjecutarConMensajeAsync(async () => await _tipoService.EliminarAsync(id), "Tipo de habitación eliminado.");
        return RedirectToAction("Index");
    }

    private static TipoHabitacionDto ToDto(TipoHabitacionViewModel vm)
    {
        return new TipoHabitacionDto
        {
            IdTipoHabitacion = vm.IdTipoHabitacion,
            Nombre = vm.Nombre,
            Descripcion = vm.Descripcion,
            CapacidadMaxima = vm.CapacidadMaxima.Value,
            TarifaBase = 0   // el precio se asigna en cada habitacion
        };
    }

    private static TipoHabitacionViewModel ToViewModel(TipoHabitacionDto t)
    {
        return new TipoHabitacionViewModel
        {
            IdTipoHabitacion = t.IdTipoHabitacion,
            Nombre = t.Nombre,
            Descripcion = t.Descripcion,
            CapacidadMaxima = t.CapacidadMaxima,
            Estado = t.Estado
        };
    }
}
