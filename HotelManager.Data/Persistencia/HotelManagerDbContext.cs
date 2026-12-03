using HotelManager.Domain.Entities;
using HotelManager.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace HotelManager.Data.Persistencia;

/// <summary>
/// Contexto de Entity Framework Core sobre el esquema existente de HotelManagerDB
/// (los scripts de Database/ crean las tablas; aqui solo se describe como se leen y guardan).
/// Las entidades del dominio no conocen EF: todo el mapeo vive en esta clase.
/// </summary>
public sealed class HotelManagerDbContext(DbContextOptions<HotelManagerDbContext> options) : DbContext(options)
{
    /// <summary>Columna id_hotel de habitaciones: se deduce del piso, el dominio no la necesita.</summary>
    internal const string IdHotelDeHabitacion = "IdHotel";

    public DbSet<Hotel> Hoteles => Set<Hotel>();
    public DbSet<Bloque> Bloques => Set<Bloque>();
    public DbSet<Piso> Pisos => Set<Piso>();
    public DbSet<TipoHabitacion> TiposHabitacion => Set<TipoHabitacion>();
    public DbSet<Habitacion> Habitaciones => Set<Habitacion>();
    public DbSet<Huesped> Huespedes => Set<Huesped>();
    public DbSet<Tarifa> Tarifas => Set<Tarifa>();
    public DbSet<Reserva> Reservas => Set<Reserva>();
    public DbSet<HistorialReserva> HistorialReservas => Set<HistorialReserva>();
    public DbSet<Notificacion> Notificaciones => Set<Notificacion>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();

    // ------------------------------------------------------------------ conversores (texto de la base <-> tipos del dominio)

    /// <summary>'activo' / 'inactivo' &lt;-&gt; bool.</summary>
    private static readonly ValueConverter<bool, string> ActivoTexto =
        new(v => v ? "activo" : "inactivo", v => v.Trim().ToLower() == "activo");

    /// <summary>ck_habitaciones_estado: 'disponible','mantenimiento','fuera_de_servicio','inactiva'.</summary>
    private static readonly ValueConverter<EstadoHabitacion, string> EstadoHabitacionTexto = new(
        v => v == EstadoHabitacion.Disponible ? "disponible"
           : v == EstadoHabitacion.Mantenimiento ? "mantenimiento"
           : v == EstadoHabitacion.FueraDeServicio ? "fuera_de_servicio"
           : "inactiva",
        v => v == "disponible" ? EstadoHabitacion.Disponible
           : v == "mantenimiento" ? EstadoHabitacion.Mantenimiento
           : v == "fuera_de_servicio" ? EstadoHabitacion.FueraDeServicio
           : EstadoHabitacion.Inactiva);

    /// <summary>ck_usuarios_rol: 'administrador','recepcionista','huesped','servicio_notificacion'.</summary>
    private static readonly ValueConverter<RolUsuario, string> RolTexto = new(
        v => v == RolUsuario.Administrador ? "administrador"
           : v == RolUsuario.Recepcionista ? "recepcionista"
           : v == RolUsuario.Huesped ? "huesped"
           : "servicio_notificacion",
        v => v == "administrador" ? RolUsuario.Administrador
           : v == "recepcionista" ? RolUsuario.Recepcionista
           : v == "huesped" ? RolUsuario.Huesped
           : RolUsuario.ServicioNotificacion);

    /// <summary>Enums cuyo texto en la base es su nombre en minuscula ('pendiente', 'confirmacion', ...).</summary>
    private static ValueConverter<TEnum, string> Minuscula<TEnum>() where TEnum : struct, Enum
        => new(v => v.ToString().ToLower(), v => Enum.Parse<TEnum>(v, true));

    protected override void ConfigureConventions(ModelConfigurationBuilder configuration)
    {
        // Todas las columnas de texto del esquema son varchar (no nvarchar).
        configuration.Properties<string>().AreUnicode(false);
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Hotel>(e =>
        {
            e.ToTable("hoteles");
            e.HasKey(x => x.IdHotel);
            e.Property(x => x.IdHotel).HasColumnName("id_hotel");
            e.Property(x => x.Nombre).HasColumnName("nombre").HasMaxLength(150);
            e.Property(x => x.Direccion).HasColumnName("direccion").HasMaxLength(250);
            e.Property(x => x.Estado).HasColumnName("estado").HasConversion(ActivoTexto);
            e.Property(x => x.Categoria).HasColumnName("categoria");
            e.Property(x => x.Caracteristicas).HasColumnName("caracteristicas").HasMaxLength(500);
            e.Property(x => x.Descripcion).HasColumnName("descripcion").HasMaxLength(500);
        });

        model.Entity<Bloque>(e =>
        {
            e.ToTable("bloques");
            e.HasKey(x => x.IdBloque);
            e.Property(x => x.IdBloque).HasColumnName("id_bloque");
            e.Property(x => x.IdHotel).HasColumnName("id_hotel");
            e.Property(x => x.Codigo).HasColumnName("codigo").HasMaxLength(10);
            e.Property(x => x.Nombre).HasColumnName("nombre").HasMaxLength(100);
            e.Property(x => x.Descripcion).HasColumnName("descripcion").HasMaxLength(250);
            e.Property(x => x.Estado).HasColumnName("estado").HasConversion(ActivoTexto);
        });

        model.Entity<Piso>(e =>
        {
            e.ToTable("pisos");
            e.HasKey(x => x.IdPiso);
            e.Property(x => x.IdPiso).HasColumnName("id_piso");
            e.Property(x => x.Numero).HasColumnName("numero");
            e.Property(x => x.Estado).HasColumnName("estado").HasConversion(ActivoTexto);
            e.Property(x => x.IdHotel).HasColumnName("id_hotel");
            e.Property(x => x.IdBloque).HasColumnName("id_bloque");
        });

        model.Entity<TipoHabitacion>(e =>
        {
            e.ToTable("tipos_habitacion");
            e.HasKey(x => x.IdTipoHabitacion);
            e.Property(x => x.IdTipoHabitacion).HasColumnName("id_tipo_habitacion");
            e.Property(x => x.Nombre).HasColumnName("nombre").HasMaxLength(50);
            e.Property(x => x.Descripcion).HasColumnName("descripcion").HasMaxLength(250);
            e.Property(x => x.CapacidadMaxima).HasColumnName("capacidad_maxima");
            e.Property(x => x.TarifaBase).HasColumnName("tarifa_base").HasPrecision(10, 2);
            e.Property(x => x.Estado).HasColumnName("estado").HasConversion(ActivoTexto);
        });

        model.Entity<Habitacion>(e =>
        {
            e.ToTable("habitaciones");
            e.HasKey(x => x.IdHabitacion);
            e.Property(x => x.IdHabitacion).HasColumnName("id_habitacion");
            e.Property(x => x.Numero).HasColumnName("numero").HasMaxLength(10);
            e.Property(x => x.Capacidad).HasColumnName("capacidad");
            e.Property(x => x.Tarifa).HasColumnName("tarifa").HasPrecision(10, 2);
            e.Property(x => x.Estado).HasColumnName("estado").HasConversion(EstadoHabitacionTexto);
            e.Property(x => x.IdPiso).HasColumnName("id_piso");
            e.Property(x => x.IdTipoHabitacion).HasColumnName("id_tipo_habitacion");
            e.Property(x => x.Caracteristicas).HasColumnName("caracteristicas").HasMaxLength(500);
            e.Property<int>(IdHotelDeHabitacion).HasColumnName("id_hotel");
            e.Ignore(x => x.EsReservable);
        });

        model.Entity<Huesped>(e =>
        {
            e.ToTable("huespedes");
            e.HasKey(x => x.IdHuesped);
            e.Property(x => x.IdHuesped).HasColumnName("id_huesped");
            e.Property(x => x.Nombre).HasColumnName("nombre").HasMaxLength(150);
            e.Property(x => x.Documento).HasColumnName("documento").HasMaxLength(30);
            e.Property(x => x.Telefono).HasColumnName("telefono").HasMaxLength(20);
            e.Property(x => x.Correo).HasColumnName("correo").HasMaxLength(150);
        });

        model.Entity<Tarifa>(e =>
        {
            e.ToTable("tarifas");
            e.HasKey(x => x.IdTarifa);
            e.Property(x => x.IdTarifa).HasColumnName("id_tarifa");
            e.Property(x => x.IdHabitacion).HasColumnName("id_habitacion");
            e.Property(x => x.PrecioPorNoche).HasColumnName("valor_noche").HasPrecision(10, 2);
            e.Property(x => x.FechaInicio).HasColumnName("vigencia_desde").HasColumnType("date");
            e.Property(x => x.FechaFin).HasColumnName("vigencia_hasta").HasColumnType("date");
        });

        model.Entity<Reserva>(e =>
        {
            e.ToTable("reservas");
            e.HasKey(x => x.IdReserva);
            e.Property(x => x.IdReserva).HasColumnName("id_reserva");
            e.Property(x => x.Entrada).HasColumnName("fecha_entrada").HasColumnType("date");
            e.Property(x => x.Salida).HasColumnName("fecha_salida").HasColumnType("date");
            e.Property(x => x.Huespedes).HasColumnName("cantidad_huespedes");
            e.Property(x => x.CostoTotal).HasColumnName("costo_total").HasPrecision(12, 2);
            e.Property(x => x.Estado).HasColumnName("estado").HasConversion(Minuscula<EstadoReserva>());
            e.Property(x => x.IdHabitacion).HasColumnName("id_habitacion");
            e.Property(x => x.IdHuesped).HasColumnName("id_huesped");
            e.Ignore(x => x.Estadia);
            e.Ignore(x => x.EstaActiva);
        });

        model.Entity<HistorialReserva>(e =>
        {
            e.ToTable("historial_reservas");
            e.HasKey(x => x.IdHistorial);
            e.Property(x => x.IdHistorial).HasColumnName("id_historial");
            e.Property(x => x.IdReserva).HasColumnName("id_reserva");
            e.Property(x => x.FechaCambio).HasColumnName("fecha").HasDefaultValueSql("sysdatetime()");
            e.Property(x => x.Accion).HasColumnName("accion").HasMaxLength(50);
            e.Property(x => x.EstadoAnterior).HasColumnName("estado_anterior").HasConversion(Minuscula<EstadoReserva>());
            e.Property(x => x.EstadoNuevo).HasColumnName("estado_nuevo").HasConversion(Minuscula<EstadoReserva>());
        });

        model.Entity<Notificacion>(e =>
        {
            e.ToTable("notificaciones");
            e.HasKey(x => x.IdNotificacion);
            e.Property(x => x.IdNotificacion).HasColumnName("id_notificacion");
            e.Property(x => x.IdReserva).HasColumnName("id_reserva");
            e.Property(x => x.Tipo).HasColumnName("tipo").HasConversion(Minuscula<TipoNotificacion>());
            e.Property(x => x.Fecha).HasColumnName("fecha").HasDefaultValueSql("sysdatetime()");
            e.Property(x => x.Estado).HasColumnName("estado").HasConversion(Minuscula<EstadoNotificacion>());
            e.Property(x => x.DetalleError).HasColumnName("detalle_error").HasMaxLength(500);
        });

        model.Entity<Usuario>(e =>
        {
            e.ToTable("usuarios");
            e.HasKey(x => x.IdUsuario);
            e.Property(x => x.IdUsuario).HasColumnName("id_usuario");
            e.Property(x => x.NombreUsuario).HasColumnName("nombre_usuario").HasMaxLength(50);
            e.Property(x => x.Nombre).HasColumnName("nombre").HasMaxLength(150);
            e.Property(x => x.Correo).HasColumnName("correo").HasMaxLength(150);
            e.Property(x => x.ClaveHash).HasColumnName("clave_hash").HasMaxLength(300);
            e.Property(x => x.Rol).HasColumnName("rol").HasConversion(RolTexto);
            e.Property(x => x.Estado).HasColumnName("estado").HasConversion(ActivoTexto);
            e.Property(x => x.DebeCambiarClave).HasColumnName("debe_cambiar_clave");
            e.Property(x => x.IdHuesped).HasColumnName("id_huesped");
            e.Property(x => x.FechaCreacion).HasColumnName("fecha_creacion").HasDefaultValueSql("sysdatetime()");
            e.Property(x => x.UltimoAcceso).HasColumnName("ultimo_acceso");
        });
    }
}
