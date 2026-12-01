# SGRH – Diagnóstico y propuesta de refactor (dominio vs. persistencia)

## 1. Pregunta guía

> *Si cambiara la forma en que el sistema guarda las reservas, ¿qué partes del código se verían afectadas y por qué?*

Hoy se verían afectadas **cuatro capas**, no solo la de datos:

| Parte afectada | Por qué |
|---|---|
| `HotelManager.Data/Repositories/ReservaRepository.cs` | Es lo esperable: SQL, `SqlParameter`, conversión de estados a texto. |
| `HotelManager.Business/Services/ReservaService.cs` y `DisponibilidadService.cs` | Dependen de `HotelManager.Data.Interfaces` y de reglas que **solo existen en SQL** (solapamiento, historial). |
| `HotelManager.Business/DependencyInjection.cs` | La capa de negocio registra directamente las clases concretas `ReservaRepository`, `InicializadorBaseDatos`, etc. |
| Base de datos (triggers) | Varias reglas de negocio viven en `tr_reservas_validaciones` y `tr_reservas_historial`; otro mecanismo de almacenamiento las perdería en silencio. |

## 2. Diagnóstico con ejemplos del repositorio

**a) El dominio es anémico.** `Domain/Entities/Reserva.cs` solo tiene propiedades con `set` público. No sabe validarse, calcular su costo ni cambiar de estado; cualquier código puede poner `Estado = Cancelada` sin control.

**b) Las reglas de negocio están en el servicio, mezcladas con llamadas a repositorios.** En `ReservaService`:
- `ValidarFechas` (líneas 196‑202) usa `DateTime.Today` directamente → los tests dependen del día en que se ejecutan.
- `ObtenerHabitacionReservable` (204‑215) mezcla la regla de capacidad/estado con `_habitaciones.GetById`.
- `CalcularCosto` (224‑235) consulta `_tarifas` dentro del cálculo; además está **duplicado** con `TarifaService.CalcularCostoTotal`.
- Las transiciones de estado (`Confirmar`, `Cancelar`, `Finalizar`) están repartidas en `if` dentro de cada método del servicio.

**c) Reglas que solo existen en la base de datos.**
- Solapamiento (RN‑010/RN‑012): está en el SQL de `ReservaRepository.ExisteSolapamiento` (líneas 65‑75) **y** en el trigger `tr_reservas_validaciones`. No hay versión en C# → imposible probarla sin SQL Server.
- Historial: `ReservaService` línea 78 dice *"El historial lo registra el trigger tr_reservas_historial"*. Si se cambia el almacenamiento, el historial desaparece sin que el código lo note.
- Hotel/piso activo: el trigger lo valida, `DisponibilidadService` también, pero `ReservaService` no → reglas inconsistentes según por dónde se entre.

**d) La dependencia apunta en la dirección equivocada.**
```
Web ──► Business ──► Data ──► Domain
           │                    ▲
           └────────────────────┘
```
Las interfaces (`IReservaRepository`, `IBaseRepository`) están en el proyecto **Data**, así que Business no compila sin Data (y por arrastre sin `System.Data.SqlClient` y `Conexion` con `ConfigurationManager`). Web también referencia Data en su `.csproj`.

**e) No hay proyecto de pruebas.** Con la estructura actual, probar "no se puede finalizar una reserva futura" requiere una base `HotelManagerDB` levantada.

## 3. Alternativas consideradas

| Alternativa | Ventajas | Desventajas | Decisión |
|---|---|---|---|
| **A. Dejar la estructura y usar mocks (Moq) de `IReservaRepository`** | Cambio mínimo | Business sigue atado a Data; el solapamiento sigue sin lógica en C#; los tests prueban el servicio, no las reglas | Descartada |
| **B. Active Record** (la entidad se guarda sola: `reserva.Guardar()`) | Simple | Acopla aún más dominio y SQL; empeora el problema | Descartada |
| **C. Arquitectura limpia completa + EF Core + CQRS** | Muy desacoplada | Cambia tecnología y posiblemente el esquema; excesiva para el alcance; mezcla .NET Framework 4.7.2 y .NET 8 | Descartada |
| **D. Dominio rico + puertos en el dominio (inversión de dependencias) + repositorios ADO.NET actuales como adaptadores** | Reglas probables sin BD; se reutiliza el SQL y el esquema existentes; cambio incremental | Requiere mover interfaces y reescribir parte de `ReservaService` | **Elegida** |

## 4. Solución implementada

### 4.1 Nueva organización y dependencias
```
            ┌──────────────► Domain ◄──────────────┐
            │      (entidades + reglas + puertos)   │
   Business (casos de uso)                     Data (adaptador SQL)
            ▲                                       ▲
            └───────── Web / API (composición) ─────┘
```
- **Domain** no depende de nadie (ni de `System.Data`).
- **Business** depende solo de Domain.
- **Data** depende solo de Domain e implementa sus interfaces.
- **Web/API** es el único lugar que conoce las clases concretas (raíz de composición).

### 4.2 Cambios implementados

| # | Cambio | Archivos |
|---|---|---|
| 1 | **Puertos en el dominio**: las 12 interfaces de repositorio pasan de `HotelManager.Data.Interfaces` a `HotelManager.Domain.Repositorios`. Se elimina la referencia Business → Data. | `HotelManager.Domain/Repositorios/*.cs`, `HotelManager.Business.csproj` |
| 2 | **Entidad `Reserva` rica**: setters `private`; fábrica `Reserva.Crear(...)` (RN‑007 habitación reservable, precio asignado, RN‑011 capacidad, RN‑010/012 solapamiento, RN‑013 costo); `Modificar`, `Confirmar`, `Cancelar`, `Finalizar(hoy)`; `EstaActiva`, `SeSolapaCon`, `HaySolapamiento`; `Reconstituir(...)` para la persistencia y `AsignarId(...)`. | `HotelManager.Domain/Entities/Reserva.cs` |
| 3 | **Objeto de valor `Estadia`** (`Noches`, `NochesCobradas`, `SeSolapaCon`, `ParaReserva(entrada, salida, hoy)`). | `HotelManager.Domain/ValueObjects/Estadia.cs` |
| 4 | **Servicio de dominio `CalculadoraCosto`**: un solo cálculo para reserva, disponibilidad y `TarifaService` (antes duplicado). La regla "gana la tarifa más reciente" ya no depende del `ORDER BY` del SQL. | `HotelManager.Domain/Servicios/CalculadoraCosto.cs` |
| 5 | **`IReloj` / `RelojSistema`**: las reglas reciben "hoy" en lugar de leer `DateTime.Today`. | `HotelManager.Domain/Tiempo/IReloj.cs` |
| 6 | **`DomainException`** en el dominio; `ReservaService` la traduce a `BusinessException` con el **mismo mensaje**, así Web, API y su middleware no cambian. | `HotelManager.Domain/Excepciones/DomainException.cs` |
| 7 | **Solapamiento decidido por el dominio**: el puerto expone `GetVigentesPorHabitacion(idHabitacion, desde)` (solo un filtro de rendimiento) y `Reserva.HaySolapamiento` decide. El trigger `tr_reservas_validaciones` se conserva como última defensa. | `IReservaRepository.cs`, `ReservaRepository.cs`, `DisponibilidadService.cs` |
| 8 | **`ReservaService` orquestador**: carga → dominio → guarda → notifica. Sin `if` de reglas. | `HotelManager.Business/Services/ReservaService.cs` |
| 9 | **Raíz de composición**: `AddHotelManager()` (Business) ya no registra repositorios; `AddPersistenciaSql()` e `InicializarBaseDatos()` viven en Data. Web y API llaman a ambos. | `HotelManager.Data/ConfiguracionPersistencia.cs`, `HotelManager.Web/Program.cs`, `HotelManager.API/Program.cs` |
| 10 | **Proyecto `HotelManager.Tests`** (MSTest, .NET Framework 4.7.2) que referencia **solo Domain y Business**, con repositorios en memoria y reloj fijo. | `HotelManager.Tests/` |

### 4.3 Diagramas de dependencias

**Antes** (flecha = "depende de / referencia"):
```
 Web ──────► Business ──────► Data ──────► Domain (entidades anémicas)
  │             │             (SQL, interfaces de repositorio,   ▲
  │             │              reglas en triggers y consultas)   │
  │             └────────────────────────────────────────────────┤
  └──────────► Data, Domain                                      │
 API ───────► Business (arrastra Data y System.Data.SqlClient) ───┘
```
Business no compila sin Data: para probar una regla hace falta SQL Server.

**Después**:
```
                    ┌──────────────────────────────┐
                    │            Domain            │
                    │ Reserva, Estadia,            │
                    │ CalculadoraCosto, IReloj,    │
                    │ IReservaRepository (puerto)  │
                    └─────▲──────────▲───────▲─────┘
                          │          │       │
        Business ─────────┘   Data ──┘       └──── Tests
   (casos de uso; usa       (adaptador SQL;        (solo Domain +
    solo los puertos)        implementa puertos)    Business; sin BD)
          ▲                     ▲
          └───── Web / API ─────┘   raíz de composición: AddHotelManager() + AddPersistenciaSql()
```
Las dependencias apuntan **hacia el dominio** (inversión de dependencias). Data pasa a ser un detalle intercambiable.

### 4.4 Ejemplo de prueba sin base de datos
```csharp
[TestMethod]
public void No_permite_finalizar_una_reserva_que_no_ha_comenzado()
{
    var reserva = Reserva.Reconstituir(1, 7, 1, Hoy.AddDays(3), Hoy.AddDays(5), 2, 200m, EstadoReserva.Confirmada);
    var ex = Assert.ThrowsException<DomainException>(() => reserva.Finalizar(Hoy));
    Assert.AreEqual(Reserva.MensajeFinalizarFutura, ex.Message);
}
```

## 5. Compatibilidad (restricciones del reto)

- **Esquema intacto**: no se modificó ningún script, tabla ni trigger. `ReservaRepository` usa el mismo `INSERT`/`UPDATE`; solo se añadió una consulta de lectura (`GetVigentesPorHabitacion`). La conversión `EstadoReserva` ↔ `'pendiente'/'confirmada'/…` queda solo en Data.
- **Mismo comportamiento**: mismos mensajes de error, mismos estados y mismo orden de validación; el historial lo sigue escribiendo `tr_reservas_historial`.
- **Interfaz pública igual**: `IReservaService` no cambia; los controladores Web y API no se tocaron (solo el registro de dependencias en `Program.cs`).
- **Comportamientos heredados conservados a propósito** (para no alterar el flujo): se puede modificar o cancelar una reserva finalizada, y la validación de hotel/piso activo al reservar sigue solo en el trigger. Quedan como mejoras futuras, ahora fáciles de cambiar en un único lugar (`Reserva.cs`).

## 6. Resultado

Cambiar la forma de guardar reservas (otra BD, EF, archivo, API externa) ahora solo afecta a **Data** (una nueva implementación de `IReservaRepository`) y a la línea `AddPersistenciaSql()` de la raíz de composición. Domain, Business y las pruebas no se tocan.

## 7. Evidencias de verificación

Archivos completos en `docs/evidencias/`.

### 7.1 Compilación (`compilacion.txt`)
`MSBuild HotelManager.sln -restore`: **0 errores**, 6 proyectos.
```
HotelManager.Domain   -> HotelManager.Domain\bin\Debug\HotelManager.Domain.dll
HotelManager.Data     -> HotelManager.Data\bin\Debug\HotelManager.Data.dll
HotelManager.Business -> HotelManager.Business\bin\Debug\HotelManager.Business.dll
HotelManager.API      -> HotelManager.API\bin\Debug\net8.0\HotelManager.API.dll
HotelManager.Web      -> HotelManager.Web\bin\HotelManager.Web.dll
HotelManager.Tests    -> HotelManager.Tests\bin\Debug\net472\HotelManager.Tests.dll
```

### 7.2 Pruebas (`pruebas.txt`)
`dotnet test HotelManager.Tests`: **48 pruebas, 48 correctas**, sin conexión a SQL Server.

| Grupo | Qué verifica |
|---|---|
| `Dominio/EstadiaTests` | RN‑009 fechas, fechas pasadas, RN‑010 solapamiento (incluye salida el mismo día que otra entrada) |
| `Dominio/CalculadoraCostoTests` | Tarifa base, temporada, RN‑013 "gana la más reciente", la noche de salida no se cobra |
| `Dominio/ReservaTests` | RN‑007, RN‑011, RN‑010/012, transiciones de estado, modificación que no choca consigo misma |
| `Aplicacion/ReservaServiceTests` | Flujo completo con repositorios en memoria: **reserva exitosa** (guardada, costo 380, notificada) y **reserva rechazada** por solapamiento (no se guarda ni se notifica); pendiente → confirmada; modificar; finalizar con reloj fijo; fallo de correo |
| `Arquitectura/DependenciasTests` | Business no referencia `HotelManager.Data`; Domain no referencia `System.Data` |

### 7.3 Cómo se verificó que las reglas se prueban sin base de datos
1. `HotelManager.Tests.csproj` **solo referencia Domain y Business**. Si el negocio volviera a depender de Data, el proyecto de pruebas no compilaría.
2. En `HotelManager.Tests\bin\Debug\net472` **no existe** `HotelManager.Data.dll` ni `System.Data.SqlClient`: las pruebas no pueden abrir una conexión.
3. Las pruebas de arquitectura revisan por reflexión las referencias de los ensamblados.
4. Los puertos se implementan con `Dobles/RepositoriosEnMemoria.cs` y la fecha con `RelojFijo`, así los resultados no dependen del día de ejecución.

### 7.4 Compatibilidad con el esquema actual (`api_reservas.txt`)
Se ejecutó la API refactorizada contra la base `HotelManagerDB` existente en LocalDB, sin migraciones ni cambios de script. Se usó el endpoint de solicitudes para no enviar correos reales.

| Operación | Resultado |
|---|---|
| `POST /api/reservas/solicitudes` hab. 7, 10→13/03/2027, 2 huéspedes | **201 Created**, id 11, costo 13 500, `Pendiente` |
| Misma habitación, 12→15/03/2027 | **400** "La habitación ya tiene una reserva activa en esas fechas." (RN‑010) |
| Hab. 7 (capacidad 4) con 5 huéspedes | **400** "La cantidad de huéspedes excede la capacidad de la habitación." (RN‑011) |

Verificación en SQL Server después de las llamadas:
```
id_reserva id_habitacion id_huesped fecha_entrada fecha_salida cantidad_huespedes costo_total estado
11         7             1          2027-03-10    2027-03-13   2                  13500.00    pendiente

id_reserva accion   estado_anterior estado_nuevo
11         creacion NULL            pendiente        <- escrito por el trigger tr_reservas_historial
```
La fila la escribió el adaptador ADO.NET con el mismo `INSERT`; el estado se guardó como texto `'pendiente'`; los triggers aceptaron la operación y registraron el historial; las reservas rechazadas no llegaron a la base.

### 7.5 Cómo reproducir
```powershell
& "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe" HotelManager.sln -restore -v:minimal
dotnet test HotelManager.Tests\HotelManager.Tests.csproj --no-build
```
