# RERUM

Sistema de inventario del **Conjunto Habitacional Dos Hemisferios**. Administra productos, compras, movimientos, préstamos, devoluciones, bajas, alertas, indicadores, importación desde Excel y respaldos de la base de datos.

La solución es cliente-servidor dentro de la red local:

- **Cliente de escritorio:** WPF sobre .NET 10, patrón MVVM.
- **Servidor de aplicación:** ASP.NET Core Web API.
- **Base de datos:** PostgreSQL 17.
- **Archivos:** imágenes de producto en el servidor; documentos de movimientos y préstamos **solo por ruta** a una carpeta compartida.

No depende de Internet.

## Requisitos

| Herramienta | Versión usada |
|---|---|
| .NET SDK | 10.0.400 |
| Git | 2.51.0 |
| PostgreSQL | 17.6 (`psql`, `pg_dump`, `pg_restore`) |

## Estructura

```text
Rerum.sln
src/
  Rerum.Domain/          Entidades y reglas de negocio.
  Rerum.Application/     Casos de uso e interfaces.
  Rerum.Infrastructure/  EF Core, archivos, Excel, respaldos, seguridad.
  Rerum.Contracts/       DTOs compartidos entre API y WPF.
  Rerum.Server/          API ASP.NET Core.
  Rerum.Desktop/         Cliente WPF.
tests/
  Rerum.UnitTests/
  Rerum.IntegrationTests/
docs/                    Documentación del proyecto.
database/                Script de base de datos.
installer/               Recursos de instalación.
```

Reglas de dependencia: `Desktop` solo referencia `Contracts`; `Server` referencia `Application`, `Infrastructure` y `Contracts`; `Infrastructure` referencia `Application` y `Domain`; `Application` referencia `Domain`. El escritorio no accede a PostgreSQL.

## Comandos básicos

```powershell
dotnet restore
dotnet build Rerum.sln
dotnet test Rerum.sln
```

Ejecutar la API:

```powershell
dotnet run --project src/Rerum.Server
```

La API expone `GET /health` para comprobar que está viva. Responde JSON, registra con formato estructurado y devuelve los errores como `ProblemDetails`.

## Documentación

- [Contexto y arquitectura](docs/01_Contexto_Y_Arquitectura.md)
- [Plan de implementación](docs/02_Plan_Implementacion.md)
- [Guía de progreso](docs/03_Guia_Progreso.md)
- [Guía de desarrollo](docs/04_Guia_Desarrollo.md)
- [Seguridad y codificación](docs/05_Seguridad_Y_Codificacion.md)

## Seguridad

- No subir contraseñas, cadenas de conexión reales, certificados ni respaldos al repositorio.
- La configuración sensible va en variables de entorno o `dotnet user-secrets`.
- Solo existen dos roles de base de datos: `r_admin` y `r_asistente`. El modo de solo lectura y la cuenta del presidente son banderas de aplicación, no roles nuevos.

## Estado

Fase 0 y pasos 1.1 (dominio y contratos) y 1.2 (persistencia) completados. El paso 1.2.1 consolidó la documentación y la base transversal. El paso **1.3.1 — Integración de persistencia con la API** está validado con 38 pruebas aprobadas y conexión satisfactoria a PostgreSQL. El paso 1.3.2 queda pendiente de aprobación y la reconciliación del historial de EF Core sigue pendiente por separado.

Persona A y Persona B continúan en paralelo. Persona A puede iniciar el diseño visual común de WPF y el análisis de auditoría y errores (1.5). Persona B retomará autenticación y sesión única desde 1.3.2. Los criterios de instalación, LAN y recuperación de 1.3.1.A se conservan y el descubrimiento automático sigue pendiente.

Las actividades se desarrollan en `feature/*` mediante PR hacia `develop`. Tras la validación se integra `develop` en `main`. Cada persona usa su propia base local y su entorno de pruebas.

Consulta [AGENTS.md](AGENTS.md), la [hoja de ruta](docs/02_Plan_Implementacion.md) y el [procedimiento de migraciones](docs/04_Guia_Desarrollo.md).
