using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HotelManager.Web.Controllers;

/// <summary>
/// Funcionalidad comun de la capa de presentacion: mensajes al usuario,
/// manejo de excepciones de negocio y armado de listas desplegables.
/// </summary>
public abstract class BaseController : Controller
{
    protected void Exito(string mensaje) => TempData["Exito"] = mensaje;
    protected void Error(string mensaje) => TempData["Error"] = mensaje;

    /// <summary>
    /// Ejecuta una operacion de negocio. Si viola una regla (BusinessException o una restriccion
    /// de la base) agrega el mensaje al ModelState y devuelve false.
    /// </summary>
    protected async Task<bool> EjecutarAsync(Func<Task> accion)
    {
        try
        {
            await accion();
            return true;
        }
        catch (BusinessException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return false;
        }
        catch (Exception ex) when (ErrorDeBaseDatos(ex) is { } sql)
        {
            ModelState.AddModelError(string.Empty, MensajeBaseDatos(sql));
            return false;
        }
    }

    /// <summary>Igual que EjecutarAsync, pero muestra el resultado como mensaje temporal (para acciones POST rapidas).</summary>
    protected async Task EjecutarConMensajeAsync(Func<Task> accion, string mensajeExito)
    {
        try
        {
            await accion();
            Exito(mensajeExito);
        }
        catch (BusinessException ex)
        {
            Error(ex.Message);
        }
        catch (Exception ex) when (ErrorDeBaseDatos(ex) is { } sql)
        {
            Error(MensajeBaseDatos(sql));
        }
    }

    /// <summary>
    /// Errores de SQL Server que son reglas de negocio: raiserror de los procedimientos (50000)
    /// y restricciones unique (2627, 2601) o check/fk (547). EF Core los envuelve en DbUpdateException.
    /// </summary>
    private static SqlException ErrorDeBaseDatos(Exception ex)
    {
        var sql = ex as SqlException ?? (ex as DbUpdateException)?.InnerException as SqlException;
        return sql is { Number: 50000 or 2627 or 2601 or 547 } ? sql : null;
    }

    private static string MensajeBaseDatos(SqlException ex)
    {
        switch (ex.Number)
        {
            case 2627:
            case 2601: return "Ya existe un registro con esos datos (valor duplicado).";
            case 547: return "La operación no es válida: el registro está relacionado con otros datos o no cumple una restricción.";
            default:
                var msg = ex.Errors.Count > 0 ? ex.Errors[0].Message : ex.Message;
                return msg.Length > 0 ? char.ToUpper(msg[0]) + msg[1..] : msg;
        }
    }

    /// <summary>Todos los errores del ModelState en un solo texto (para mostrarlos como mensaje temporal).</summary>
    protected string ErroresDelModelo()
    {
        var errores = ModelState.Values.SelectMany(v => v.Errors)
            .Select(e => string.IsNullOrEmpty(e.ErrorMessage) ? e.Exception?.Message ?? "" : e.ErrorMessage)
            .Where(m => m.Length > 0)
            .Distinct();
        var texto = string.Join(" ", errores);
        return texto.Length > 0 ? texto : "Revise los datos ingresados.";
    }

    /// <summary>
    /// Formularios rapidos (ventanas emergentes) que vuelven a la pagina de origen,
    /// por ejemplo el detalle del hotel. Devuelve null si no hay una URL local valida.
    /// </summary>
    protected ActionResult VolverA(string returnUrl, bool exito)
    {
        if (string.IsNullOrEmpty(returnUrl) || !Url.IsLocalUrl(returnUrl)) return null;
        if (!exito) Error(ErroresDelModelo());
        return Redirect(returnUrl);
    }

    protected static bool EsActivo(string estado)
        => string.Equals(estado, "Activo", StringComparison.OrdinalIgnoreCase);

    protected static SelectList HotelesSelect(IEnumerable<HotelDto> hoteles, int? seleccionado, bool soloActivos)
    {
        var items = hoteles
            .Where(h => !soloActivos || EsActivo(h.Estado) || h.IdHotel == seleccionado)
            .OrderBy(h => h.Nombre)
            .Select(h => new { h.IdHotel, Nombre = TextoHelper.Titulo(h.Nombre) });
        return new SelectList(items, "IdHotel", "Nombre", seleccionado);
    }

    protected static string EtiquetaPiso(PisoDto piso, IDictionary<int, BloqueDto> bloques)
        => piso.IdBloque.HasValue && bloques.TryGetValue(piso.IdBloque.Value, out var bloque)
            ? TextoHelper.Titulo(bloque.Nombre) + " - Piso " + piso.Numero
            : "Piso " + piso.Numero;
}
