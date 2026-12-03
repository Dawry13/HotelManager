# HotelManager

Sistema de gestión de reservas de hoteles sobre **.NET 8**.

| Proyecto | Tecnología | Responsabilidad |
|---|---|---|
| `HotelManager.Domain` | .NET 8, C# 12 | Entidades, reglas de negocio y puertos (interfaces de repositorio). Sin dependencias externas. |
| `HotelManager.Business` | .NET 8, MailKit, Options, Logging | Casos de uso asíncronos y envío de correos. |
| `HotelManager.Data` | Entity Framework Core 8 + SQL Server | Implementación de los puertos y creación de la base al arrancar. |
| `HotelManager.Web` | ASP.NET Core 8 MVC | Aplicación web (gestión, portal del huésped y catálogo público). |
| `HotelManager.API` | ASP.NET Core 8 Web API + Swagger | API REST con errores RFC 7807 (ProblemDetails). |
| `HotelManager.Tests` | MSTest, .NET 8 | Pruebas de dominio y casos de uso sin base de datos. |

## Puesta en marcha

Requisitos: SDK de .NET 8 o superior y SQL Server LocalDB (incluido con Visual Studio).

```powershell
dotnet run --project HotelManager.Web --launch-profile http   # http://localhost:44380
dotnet run --project HotelManager.API --launch-profile http   # http://localhost:5180/swagger
dotnet test
```

La base `HotelManagerDB` se crea o actualiza sola al arrancar con los scripts de `HotelManager.Data/Database`.
La cadena de conexión está en `appsettings.json` (`ConnectionStrings:HotelManagerDB`).

## Correo y secretos

Por defecto los correos se guardan como archivos `.eml` en `App_Data/Correos` (modo `Carpeta`), sin salir a internet.
Para enviarlos de verdad por SMTP, las credenciales **no** se escriben en `appsettings.json`: se guardan con
[User Secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets) en desarrollo:

```powershell
dotnet user-secrets set "Correo:Modo" "Smtp" --project HotelManager.Web
dotnet user-secrets set "Correo:Remitente" "su.cuenta@gmail.com" --project HotelManager.Web
dotnet user-secrets set "Correo:Usuario" "su.cuenta@gmail.com" --project HotelManager.Web
dotnet user-secrets set "Correo:Clave" "contrasena-de-aplicacion" --project HotelManager.Web
```

(Lo mismo con `--project HotelManager.API`.) En producción se usan variables de entorno, por ejemplo `Correo__Clave`.
Gmail exige una *contraseña de aplicación* de 16 letras, no la contraseña normal de la cuenta.
