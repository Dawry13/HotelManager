using HotelManager.API.Errores;
using HotelManager.API.Extensions;
using HotelManager.Business;
using HotelManager.Data;

var builder = WebApplication.CreateBuilder(args);

var cadenaConexion = builder.Configuration.GetConnectionString("HotelManagerDB")
    ?? throw new InvalidOperationException("Falta ConnectionStrings:HotelManagerDB en appsettings.json.");

// Controllers, Swagger, CORS y ProblemDetails (ver Extensions/ServiceCollectionExtensions.cs)
builder.Services.AddApiServices(builder.Configuration);
builder.Services.AddExceptionHandler<ManejadorErrores>();
builder.Services.AddHotelManager(builder.Configuration, builder.Environment.ContentRootPath); // casos de uso
builder.Services.AddPersistenciaSql(cadenaConexion);                                        // EF Core + SQL Server

var app = builder.Build();

// Verifica/crea la base de datos al arrancar
try
{
    foreach (var accion in await ConfiguracionPersistencia.InicializarBaseDatosAsync(cadenaConexion))
        app.Logger.LogInformation("BD: {Accion}", accion);
}
catch (Exception ex)
{
    app.Logger.LogCritical(ex, "No se pudo inicializar la base de datos");
    throw;
}

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseCors("DefaultCors");
app.UseAuthorization();
app.MapControllers();

await app.RunAsync();
