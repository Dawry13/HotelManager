-- =========================================================
-- HotelManagerDB - Extension 05
-- Elimina los triggers de bases creadas con versiones anteriores de 01_HotelManagerDB.sql.
-- Sus reglas ahora viven en la aplicacion:
--   tr_habitaciones_piso_activo -> HabitacionService.Crear
--   tr_reservas_fecha_actual    -> Estadia.ParaReserva
--   tr_reservas_validaciones    -> Reserva (dominio) + ReservaService (hotel/piso activos)
--   tr_reservas_historial       -> ReservaRepository (misma transaccion que el cambio)
-- Se puede ejecutar varias veces sin error.
-- =========================================================

if object_id('dbo.tr_habitaciones_piso_activo', 'TR') is not null
    drop trigger dbo.tr_habitaciones_piso_activo;
go

if object_id('dbo.tr_reservas_fecha_actual', 'TR') is not null
    drop trigger dbo.tr_reservas_fecha_actual;
go

if object_id('dbo.tr_reservas_validaciones', 'TR') is not null
    drop trigger dbo.tr_reservas_validaciones;
go

if object_id('dbo.tr_reservas_historial', 'TR') is not null
    drop trigger dbo.tr_reservas_historial;
go
