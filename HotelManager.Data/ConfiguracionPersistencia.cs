using System;
using System.Collections.Generic;
using Microsoft.Extensions.DependencyInjection;

using HotelManager.Data.Base;
using HotelManager.Data.Repositories;
using HotelManager.Domain.Repositorios;

namespace HotelManager.Data
{
    /// <summary>
    /// Adaptador de persistencia SQL Server (ADO.NET). Registra la implementacion de cada
    /// puerto definido en HotelManager.Domain.Repositorios. Si cambia la forma de guardar
    /// los datos (otra BD, EF, archivos...) se reemplaza esta llamada en la raiz de composicion
    /// y ni el dominio ni los casos de uso se tocan.
    /// </summary>
    public static class ConfiguracionPersistencia
    {
        public static IServiceCollection AddPersistenciaSql(this IServiceCollection services)
        {
            if (services == null) throw new ArgumentNullException(nameof(services));

            services.AddScoped<IHotelRepository, HotelRepository>();
            services.AddScoped<IPisoRepository, PisoRepository>();
            services.AddScoped<IHabitacionRepository, HabitacionRepository>();
            services.AddScoped<IHuespedRepository, HuespedRepository>();
            services.AddScoped<IReservaRepository, ReservaRepository>();
            services.AddScoped<INotificacionRepository, NotificacionRepository>();
            services.AddScoped<ITarifaRepository, TarifaRepository>();
            services.AddScoped<IHistorialReservaRepository, HistorialReservaRepository>();
            services.AddScoped<IBloqueRepository, BloqueRepository>();
            services.AddScoped<ITipoHabitacionRepository, TipoHabitacionRepository>();
            services.AddScoped<IUsuarioRepository, UsuarioRepository>();

            return services;
        }

        /// <summary>
        /// Verifica la base de datos HotelManagerDB al iniciar: la adjunta si sus archivos existen
        /// pero no esta registrada, o la crea con los scripts de HotelManager.Data/Database.
        /// Devuelve las acciones realizadas (vacio si ya estaba lista).
        /// </summary>
        public static IList<string> InicializarBaseDatos()
        {
            return InicializadorBaseDatos.Inicializar();
        }
    }
}
