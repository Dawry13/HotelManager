using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace HotelManager.Data.Base;

/// <summary>
/// Verifica la base de datos al iniciar: la adjunta si sus archivos existen pero no esta registrada,
/// o la crea con los scripts incrustados de Database/, y aplica solo las extensiones que falten.
/// </summary>
public static partial class InicializadorBaseDatos
{
    private const string Prefijo = "HotelManager.Data.Database.";
    public const string ScriptEstructura = Prefijo + "01_HotelManagerDB.sql";
    public const string ScriptExtension = Prefijo + "02_bloques_tipos_habitacion.sql";
    public const string ScriptUsuarios = Prefijo + "03_usuarios_roles.sql";
    public const string ScriptCategorias = Prefijo + "04_categorias_caracteristicas.sql";
    public const string ScriptSinTriggers = Prefijo + "05_eliminar_triggers.sql";

    // Triggers de versiones anteriores: sus reglas ahora estan en la aplicacion.
    private static readonly string[] TriggersAntiguos =
        ["tr_habitaciones_piso_activo", "tr_reservas_fecha_actual", "tr_reservas_validaciones", "tr_reservas_historial"];

    private static readonly SemaphoreSlim Bloqueo = new(1, 1);

    [GeneratedRegex(@"^\s*go\s*(?:--.*)?\r?$", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex SeparadorGo();

    /// <summary>Prepara la base y devuelve las acciones realizadas (vacio si ya estaba lista).</summary>
    public static async Task<IReadOnlyList<string>> InicializarAsync(string cadenaConexion, CancellationToken ct = default)
    {
        await Bloqueo.WaitAsync(ct);
        try
        {
            var acciones = new List<string>();
            var builder = new SqlConnectionStringBuilder(cadenaConexion);
            var nombre = builder.InitialCatalog;
            var cadenaMaster = new SqlConnectionStringBuilder(cadenaConexion) { InitialCatalog = "master" }.ConnectionString;

            await using (var master = new SqlConnection(cadenaMaster))
            {
                await master.OpenAsync(ct);
                if (!await ExisteBaseAsync(master, nombre, ct))
                {
                    var archivos = await BuscarArchivosAsync(master, nombre, ct);
                    if (archivos is { } a)
                    {
                        await AdjuntarAsync(master, nombre, a.Mdf, a.Ldf, ct);
                        acciones.Add("Base de datos adjuntada desde " + a.Mdf);
                    }
                    else
                    {
                        await EjecutarScriptAsync(master, LeerScript(ScriptEstructura), omitirCreacion: false, ct);
                        acciones.Add("Base de datos creada con 01_HotelManagerDB.sql");
                    }
                }
            }

            await using var db = new SqlConnection(cadenaConexion);
            await db.OpenAsync(ct);

            if (!await ExisteTablaAsync(db, "hoteles", ct))
            {
                // La base existe pero esta vacia: se crean las tablas sin volver a crear la base.
                await EjecutarScriptAsync(db, LeerScript(ScriptEstructura), omitirCreacion: true, ct);
                acciones.Add("Tablas creadas con 01_HotelManagerDB.sql");
            }

            if (!await ExisteTablaAsync(db, "bloques", ct) || !await ExisteTablaAsync(db, "tipos_habitacion", ct)
                || !await ExisteColumnaAsync(db, "pisos", "id_bloque", ct))
            {
                await EjecutarScriptAsync(db, LeerScript(ScriptExtension), omitirCreacion: true, ct);
                acciones.Add("Extension aplicada con 02_bloques_tipos_habitacion.sql");
            }

            if (!await ExisteTablaAsync(db, "usuarios", ct))
            {
                await EjecutarScriptAsync(db, LeerScript(ScriptUsuarios), omitirCreacion: true, ct);
                acciones.Add("Tabla de usuarios creada con 03_usuarios_roles.sql");
            }

            if (!await ExisteColumnaAsync(db, "hoteles", "categoria", ct) || !await ExisteColumnaAsync(db, "hoteles", "caracteristicas", ct)
                || !await ExisteColumnaAsync(db, "hoteles", "descripcion", ct) || !await ExisteColumnaAsync(db, "habitaciones", "caracteristicas", ct))
            {
                await EjecutarScriptAsync(db, LeerScript(ScriptCategorias), omitirCreacion: true, ct);
                acciones.Add("Categorias y caracteristicas agregadas con 04_categorias_caracteristicas.sql");
            }

            foreach (var trigger in TriggersAntiguos)
            {
                if (!await ExisteObjetoAsync(db, trigger, "TR", ct)) continue;
                await EjecutarScriptAsync(db, LeerScript(ScriptSinTriggers), omitirCreacion: true, ct);
                acciones.Add("Triggers eliminados con 05_eliminar_triggers.sql");
                break;
            }

            return acciones;
        }
        finally
        {
            Bloqueo.Release();
        }
    }

    private static async Task<object> EscalarAsync(SqlConnection cn, string sql, CancellationToken ct, params (string Nombre, object Valor)[] parametros)
    {
        await using var cmd = new SqlCommand(sql, cn);
        foreach (var (n, v) in parametros) cmd.Parameters.AddWithValue(n, v);
        return await cmd.ExecuteScalarAsync(ct);
    }

    private static async Task<bool> ExisteBaseAsync(SqlConnection master, string nombre, CancellationToken ct)
        => await EscalarAsync(master, "select db_id(@n)", ct, ("@n", nombre)) is not DBNull;

    private static async Task<bool> ExisteTablaAsync(SqlConnection db, string tabla, CancellationToken ct)
        => await ExisteObjetoAsync(db, tabla, "U", ct);

    private static async Task<bool> ExisteObjetoAsync(SqlConnection db, string objeto, string tipo, CancellationToken ct)
        => await EscalarAsync(db, "select object_id(@o, @t)", ct, ("@o", "dbo." + objeto), ("@t", tipo)) is not DBNull;

    private static async Task<bool> ExisteColumnaAsync(SqlConnection db, string tabla, string columna, CancellationToken ct)
        => await EscalarAsync(db, "select col_length(@t, @c)", ct, ("@t", "dbo." + tabla), ("@c", columna)) is not DBNull;

    /// <summary>Busca HotelManagerDB.mdf / _log.ldf en la carpeta de datos por defecto del servidor.</summary>
    private static async Task<(string Mdf, string Ldf)?> BuscarArchivosAsync(SqlConnection master, string nombre, CancellationToken ct)
    {
        if (await EscalarAsync(master, "select cast(serverproperty('InstanceDefaultDataPath') as nvarchar(400))", ct) is not string carpeta
            || string.IsNullOrEmpty(carpeta))
            return null;

        var mdf = Path.Combine(carpeta, nombre + ".mdf");
        var ldf = Path.Combine(carpeta, nombre + "_log.ldf");
        return File.Exists(mdf) ? (mdf, ldf) : null;
    }

    private static async Task AdjuntarAsync(SqlConnection master, string nombre, string mdf, string ldf, CancellationToken ct)
    {
        static string Literal(string s) => "N'" + s.Replace("'", "''") + "'";
        var sql = File.Exists(ldf)
            ? $"create database [{nombre}] on (filename = {Literal(mdf)}), (filename = {Literal(ldf)}) for attach"
            : $"create database [{nombre}] on (filename = {Literal(mdf)}) for attach_rebuild_log";

        await using var cmd = new SqlCommand(sql, master) { CommandTimeout = 120 };
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static string LeerScript(string recurso)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(recurso)
            ?? throw new InvalidOperationException("No se encontró el script incrustado " + recurso + ".");
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }

    /// <summary>Ejecuta un script con separadores GO, lote por lote, en la misma conexion.</summary>
    private static async Task EjecutarScriptAsync(SqlConnection conexion, string script, bool omitirCreacion, CancellationToken ct)
    {
        var lotes = SeparadorGo().Split(script)
            .Select(s => s.Trim())
            .Where(s => s.Length > 0 && !SoloComentarios(s));

        foreach (var lote in lotes)
        {
            if (omitirCreacion && lote.Contains("create database", StringComparison.OrdinalIgnoreCase))
                continue;

            await using var cmd = new SqlCommand(lote, conexion) { CommandTimeout = 120 };
            await cmd.ExecuteNonQueryAsync(ct);
        }
    }

    private static bool SoloComentarios(string lote)
        => lote.Split('\n').All(l => l.Trim().Length == 0 || l.Trim().StartsWith("--"));
}
