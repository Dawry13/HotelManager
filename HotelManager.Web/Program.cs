using System.Globalization;
using HotelManager.Business;
using HotelManager.Data;
using HotelManager.Domain.Enums;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Localization;

var builder = WebApplication.CreateBuilder(args);

var cadenaConexion = builder.Configuration.GetConnectionString("HotelManagerDB")
    ?? throw new InvalidOperationException("Falta ConnectionStrings:HotelManagerDB en appsettings.json.");

// ------------------------------------------------------------------ servicios

builder.Services
    .AddControllersWithViews(o =>
    {
        // Toda la gestion exige iniciar sesion; el catalogo publico usa [AllowAnonymous].
        o.Filters.Add(new AutorizarAttribute());
        o.Filters.Add<LayoutDataFilter>();
    })
    // Mismos nombres de propiedad que en C# (PascalCase), como esperaba site.js.
    .AddJsonOptions(o => o.JsonSerializerOptions.PropertyNamingPolicy = null);

// RNF-001: sesion con cookie cifrada (Data Protection), HttpOnly, 8 horas con renovacion deslizante.
builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.Cookie.Name = ".HotelManager.Sesion";
        o.Cookie.HttpOnly = true;
        o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        o.ExpireTimeSpan = TimeSpan.FromHours(8);
        o.SlidingExpiration = true;
        o.LoginPath = "/Cuenta/Login";
        o.AccessDeniedPath = "/Cuenta/AccesoDenegado";
    });

builder.Services.AddHotelManager(builder.Configuration, builder.Environment.ContentRootPath); // casos de uso
builder.Services.AddPersistenciaSql(cadenaConexion);                                        // EF Core + SQL Server
builder.Services.AddScoped<SolicitudesPendientes>();

var app = builder.Build();

// ------------------------------------------------------------------ base de datos y cuentas iniciales

try
{
    foreach (var accion in await ConfiguracionPersistencia.InicializarBaseDatosAsync(cadenaConexion))
        app.Logger.LogInformation("HotelManagerDB: {Accion}", accion);

    await using var scope = app.Services.CreateAsyncScope();
    var usuarios = scope.ServiceProvider.GetRequiredService<IUsuarioService>();
    foreach (var creado in await usuarios.CrearUsuariosInicialesAsync(CuentasIniciales.Todas))
        app.Logger.LogInformation("Usuario inicial creado: {Usuario}", creado);
}
catch (Exception ex)
{
    // La aplicacion arranca igual y la pagina de error muestra el motivo.
    EstadoAplicacion.ErrorBaseDatos = ex.Message;
    app.Logger.LogError(ex, "No se pudo preparar HotelManagerDB");
}

// ------------------------------------------------------------------ canal de peticiones

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

var cultura = new CultureInfo("es-DO");
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(cultura),
    SupportedCultures = [cultura],
    SupportedUICultures = [cultura]
});

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");

await app.RunAsync();

/// <summary>Cuentas que se crean al arrancar si no existen (deben cambiar la clave en el primer ingreso).</summary>
internal static class CuentasIniciales
{
    public static readonly IReadOnlyList<CuentaInicialDto> Todas =
    [
        new() { Usuario = "admin", Clave = "Admin2026", Rol = RolUsuario.Administrador, Nombre = "Administrador del sistema" },
        new() { Usuario = "recepcion", Clave = "Recepcion2026", Rol = RolUsuario.Recepcionista, Nombre = "Recepción" }
    ];
}
