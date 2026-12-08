# RERUM — Guía de instalación y desarrollo

**Proyecto:** RERUM — Sistema de inventario del Conjunto Habitacional Dos Hemisferios  
**Documento:** Guía para desarrolladores  
**Versión:** 1.0 — borrador para revisión  
**Fecha:** 2026-12-04  
**Alcance:** preparar el equipo, ejecutar la solución y mantener las convenciones del repositorio.

> Esta guía describe el entorno verificado y los pasos previstos. La solución ya tiene sus proyectos `.csproj` y la base se crea desde cero con los scripts de `database/` (Pasos 0.1 a 0.3). No contiene contraseñas reales ni cadenas de conexión definitivas.

---

## 1. Requisitos del equipo

### 1.1 Verificados en el equipo de desarrollo

| Herramienta | Versión verificada | Uso |
|---|---|---|
| Windows | Windows 10/11 | Sistema operativo del cliente WPF y del servidor. |
| .NET SDK | `10.0.400` | Compilar API, WPF, bibliotecas y pruebas. |
| Git | `2.51.0.windows.2` | Control de versiones. |
| PostgreSQL | `17.6` | Base de datos. |
| `psql` | `17.6` | Consultas y scripts. |
| `pg_dump` / `pg_restore` | `17.6` | Respaldos y restauración. |

### 1.2 Recomendado

- Visual Studio 2022/2026 con la carga de trabajo **Desarrollo de escritorio de .NET** y **ASP.NET y desarrollo web**, o JetBrains Rider.
- 8 GB de RAM o más.
- Un equipo servidor con UPS y disco para respaldos.
- Un lector de códigos de barras USB en modo teclado (HID) que lea Code 128 y Code 39.

### 1.3 No se necesita

- Node.js, npm ni navegador para producción. El prototipo `App.tsx` es solo referencia visual.
- Internet en el equipo servidor. La instalación y la operación deben funcionar en la red local.

---

## 2. Estructura del repositorio

```text
RERUM/
├─ src/
│  ├─ Rerum.Domain/          Entidades y reglas de negocio.
│  ├─ Rerum.Application/     Casos de uso e interfaces.
│  ├─ Rerum.Infrastructure/  EF Core, archivos, Excel, respaldos, seguridad.
│  ├─ Rerum.Contracts/       DTOs compartidos entre API y WPF.
│  ├─ Rerum.Server/          API ASP.NET Core.
│  └─ Rerum.Desktop/         Cliente WPF (MVVM).
├─ tests/                    Pruebas unitarias, de integración y de concurrencia.
├─ database/                 Esquema, semilla, roles y scripts de respaldo.
├─ installer/                Instaladores de servidor y cliente.
└─ docs/                     Documentación del proyecto.
```

La estructura ya está creada y los proyectos están referenciados en `Rerum.sln`. `Rerum.Domain` contiene las entidades, enums, value objects y reglas del Paso 1.1; `Rerum.Contracts` contiene los DTOs, el envoltorio de error y la paginación; `Rerum.Application` contiene las interfaces de repositorios y la unidad de trabajo.

---

## 3. Primer inicio

### 3.1 Clonar y ubicarse en la rama correcta

```powershell
git clone https://github.com/Eihr404/RERUM.git
cd RERUM
git status --short --branch
```

Reglas de ramas:

- `main`: versiones estables.
- `develop`: integración de actividades mediante PR.
- `feature/*`: ramas de actividades individuales. Cada PR se dirige a `develop`.

Promueve `develop` a `main` únicamente tras validar la integración. Antes de editar, verifica la rama autorizada y coordina cambios en entidades, contratos compartidos, migraciones, `Program.cs`, dependencias, configuración y `AGENTS.md`. Si la rama difiere de la prevista, detente e informa. Commit, push, merge y cambio de rama requieren autorización.

### 3.2 Verificar el SDK

```powershell
dotnet --version
dotnet --list-sdks
```

Debe aparecer `10.0.400` o superior dentro de .NET 10.

### 3.3 Crear la base de datos local

> **No usar las contraseñas de demostración de los documentos.** elegir una contraseña nueva y guardarla fuera del repositorio.

Con `psql` como superusuario local, crear el login de ejecución y una base cuyo propietario sea el rol de mantenimiento:

```sql
CREATE ROLE rerum_app LOGIN;
\password rerum_app
CREATE DATABASE rerum OWNER postgres ENCODING 'UTF8' TEMPLATE template0;
```

Luego conectarse a la base y ejecutar el esquema, los catálogos y los productos del Excel:

```powershell
psql -h localhost -p 5432 -U postgres -d rerum -v ON_ERROR_STOP=1 -f database/01_schema.sql
psql -h localhost -p 5432 -U postgres -d rerum -v ON_ERROR_STOP=1 -f database/02_seed.sql
psql -h localhost -p 5432 -U postgres -d rerum -v ON_ERROR_STOP=1 -v rol_ejecucion=rerum_app -f database/03_roles.sql
psql -h localhost -p 5432 -U postgres -d rerum -v ON_ERROR_STOP=1 -f database/04_productos.sql
```

`database/04_productos.sql` carga las 369 filas del Excel real. Cada fila es una unidad física, por eso `CANTIDAD_ACTUAL` queda en 1: la columna B del Excel no se usa porque en varias filas contiene el número del ítem (por ejemplo `Silla color beige 25` con 25), no una cantidad. Al final el script verifica que existan los 369 códigos.

Por último, crear las dos cuentas temporales. Las contraseñas no se guardan en el repositorio: el script genera un hash PBKDF2-HMAC-SHA256 con 600.000 iteraciones y una sal aleatoria de 128 bits. `05_usuarios.sql` recibe esos hashes como variables de `psql`:

```powershell
$admin = .\scripts\Generar-HashPassword.ps1
$pres  = .\scripts\Generar-HashPassword.ps1
psql -h localhost -p 5432 -U postgres -d rerum -v ON_ERROR_STOP=1 `
  -v admin_hash="$admin" -v presidente_hash="$pres" `
  -f database/05_usuarios.sql
```

El script pide la contraseña sin mostrarla. Crea `admin.inicial` y `presidente.inicial`, ambas con `DEBE_CAMBIAR_PASSWORD=TRUE`; solo la segunda queda con `ES_PRESIDENTE=TRUE`. Los nombres, cédulas y teléfonos son provisionales y deben reemplazarse cuando la administración entregue los datos reales.

`database/01_schema.sql` es el script regularizado: crea las 27 tablas desde cero, es idempotente y aplica los cambios del Paso 0.3. `database/RERUM-script-BaseDeDatos.txt` se conserva como fuente histórica, no se ejecuta.

### 3.4 Configurar la conexión sin secretos en el repositorio

En desarrollo, usar variables de entorno:

```powershell
$env:ConnectionStrings__Rerum = "Host=localhost;Port=5432;Database=rerum;Username=rerum_app;Password=TU_CLAVE_LOCAL"
```

En el servidor, definir la misma variable en el servicio o en el archivo de configuración protegido del equipo. `appsettings.json` solo contiene valores vacíos o de ejemplo.

Alternativa recomendada para el equipo de desarrollo:

```powershell
cd src\Rerum.Server
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:Rerum" "Host=localhost;Port=5432;Database=rerum;Username=rerum_app;Password=TU_CLAVE_LOCAL"
```

### 3.5 Crear la solución y los proyectos (Paso 0.1)

```powershell
dotnet new sln -n Rerum

dotnet new classlib -n Rerum.Domain         -o src/Rerum.Domain
dotnet new classlib -n Rerum.Application    -o src/Rerum.Application
dotnet new classlib -n Rerum.Infrastructure -o src/Rerum.Infrastructure
dotnet new classlib -n Rerum.Contracts      -o src/Rerum.Contracts
dotnet new webapi   -n Rerum.Server         -o src/Rerum.Server
dotnet new wpf      -n Rerum.Desktop        -o src/Rerum.Desktop

dotnet new xunit -n Rerum.UnitTests         -o tests/Rerum.UnitTests
dotnet new xunit -n Rerum.IntegrationTests  -o tests/Rerum.IntegrationTests

dotnet sln add (Get-ChildItem -Recurse -Filter *.csproj | ForEach-Object FullName)
```

Referencias permitidas:

```powershell
dotnet add src/Rerum.Application reference src/Rerum.Domain
dotnet add src/Rerum.Infrastructure reference src/Rerum.Application src/Rerum.Domain
dotnet add src/Rerum.Server reference src/Rerum.Application src/Rerum.Infrastructure src/Rerum.Contracts
dotnet add src/Rerum.Desktop reference src/Rerum.Contracts
```

El escritorio **no** referencia `Infrastructure` ni accede a PostgreSQL.

### 3.6 Compilar y probar

```powershell
dotnet restore
dotnet build Rerum.sln
dotnet test Rerum.sln
```

Criterio mínimo: compilar sin errores y con advertencias tratadas como error.

### 3.7 Ejecutar la API

```powershell
cd src\Rerum.Server
dotnet run
```

Comprobar el health check en la URL que indique la consola, por ejemplo:

```text
http://localhost:5080/health
```

La respuesta es JSON estructurado:

```json
{
  "status": "ok",
  "checks": {},
  "duracionMs": 0.8
}
```

La API registra en consola con formato JSON y devuelve los errores no controlados como `ProblemDetails`. En desarrollo, las carpetas de imágenes, documentos y respaldos se crean bajo `src/Rerum.Server/storage/`; en producción se usan las rutas configuradas en `appsettings.json` o en variables de entorno.

#### Verificar PostgreSQL desde la API

`GET /health` comprueba el proceso y responde 200 aunque PostgreSQL esté inaccesible. `GET /health/ready` comprueba la conexión con el proveedor EF Core/Npgsql y responde 200 con `postgresql: Healthy` o 503 con `postgresql: Unhealthy`. La respuesta contiene el estado y la duración. La comprobación abre una conexión y no opera sobre tablas.

Desde la raíz del repositorio, configura la variable en la sesión que inicia la API. El siguiente ejemplo solicita la contraseña sin mostrarla y retira la variable al detener el servidor.

```powershell
$rerumSecreto = Read-Host 'Contraseña de rerum_app' -AsSecureString
$rerumConfiguracion = [System.Data.Common.DbConnectionStringBuilder]::new()
$rerumConfiguracion['Host'] = 'localhost'
$rerumConfiguracion['Port'] = 5432
$rerumConfiguracion['Database'] = 'rerum'
$rerumConfiguracion['Username'] = 'rerum_app'
$rerumConfiguracion['Password'] = [System.Net.NetworkCredential]::new('', $rerumSecreto).Password
try {
    $env:ConnectionStrings__Rerum = $rerumConfiguracion.ConnectionString
    dotnet run --project src/Rerum.Server
} finally {
    Remove-Item Env:ConnectionStrings__Rerum -ErrorAction SilentlyContinue
    $rerumConfiguracion.Clear()
    $rerumSecreto.Dispose()
}
```

En una segunda consola, comprueba ambos estados. `-SkipHttpErrorCheck` está disponible en PowerShell 7.

```powershell
Invoke-WebRequest 'http://localhost:5246/health' -SkipHttpErrorCheck |
    Select-Object StatusCode, Content
Invoke-WebRequest 'http://localhost:5246/health/ready' -SkipHttpErrorCheck |
    Select-Object StatusCode, Content
```

Para comprobar el 503 sin detener PostgreSQL, inicia otra ejecución con `ConnectionStrings__Rerum` ausente. Si se configuró la clave mediante otro proveedor, sobrescríbela para ese proceso con un destino local de prueba inaccesible. Verifica que `/health` conserve el 200.

### 3.8 Ejecutar el cliente WPF

```powershell
cd src\Rerum.Desktop
dotnet run
```

El cliente debe apuntar a la URL de la API configurada. No se conecta directo a la base.

---

El cliente permite configurar el destino antes del inicio de sesión. Para el acceso real en una instalación de desarrollo, sigue la [guía HTTPS de autenticación](seguridad/integracion-auth-https.md). Consulta [Configuración de la conexión y cliente HTTP](Conexion_Cliente_WPF.md) para probar disponibilidad y preparar la integración de autenticación.

## 4. Configuración de la aplicación

| Clave | Ejemplo | Obligatoria | Nota |
|---|---|---|---|
| `ConnectionStrings:Rerum` | `Host=localhost;Port=5432;Database=rerum;...` | Sí | Por variable de entorno o user secrets. |
| `ConnectionStrings:RerumMantenimiento` | `Host=localhost;Port=5432;Database=postgres;...` | Para restaurar en prueba | Credencial separada con permiso `CREATEDB`; no otorgar ese permiso a la cuenta normal de la API. Configurar en User Secrets o en el almacén protegido del servidor. |
| `%LOCALAPPDATA%\Rerum\conexion.json` | HTTPS, `inventario.local`, puerto configurado | Cliente | Destino persistido por el diálogo Configurar servidor. |
| `Auth:TokenHoras` | `8` | Sí | Expiración de sesión. |
| `Auth:InactividadMinutos` | `30` | Sí | Cierre por inactividad. |
| `BajaFisica:Horas` | `48` | Sí | Plazo de baja física; `0` la desactiva. |
| `Prestamos:HoraLimite` | `17:30` | Sí | Valor inicial; en ejecución se lee de `CONFIGURACION` y solo el presidente lo cambia. |
| `ZonaHoraria` | `America/Guayaquil` | Sí | Cálculos de fechas y atrasos. |
| `Archivos:Imagenes` | `C:\Rerum\imagenes` | Sí | Carpeta de imágenes de producto. |
| `Archivos:Documentos` | `\\SERVIDOR\RERUM\Documentos` | Sí | Raíz UNC de la carpeta compartida; la base guarda rutas relativas. |
| `Respaldos:Carpeta` | `D:\Rerum\respaldos` | Sí | Preferible en otro disco. |
| `Respaldos:Prefijo` | `respaldo` | Sí | El nombre final es `respaldo001-DD-MM-YYYY-HH-MM.dump`. |
| `Respaldos:RetencionDias` | `30` | No | Retención propuesta. |
| `Importacion:Hoja` | `Inventario Fisico (2)` | Sí | Hoja del Excel real. |

Las carpetas deben existir o crearse al iniciar, con permisos solo para la cuenta del servicio.

La carpeta de documentos debe ser accesible desde los equipos cliente por UNC. No usar letras de unidad (`Z:`) porque cada equipo puede mapearlas distinto. La aplicación resuelve la ruta relativa contra `Archivos:Documentos` y verifica que el archivo exista antes de abrirlo.

---

## 5. Base de datos y migraciones

### 5.1 Scripts

| Archivo | Contenido |
|---|---|
| `database/01_schema.sql` | Esquema regularizado e idempotente. |
| `database/02_seed.sql` | Catálogos, áreas y datos mínimos. |
| `database/03_roles.sql` | Roles `r_admin` y `r_asistente` y privilegios. |
| `database/06_actualizar_privilegios_auditoria.sql` | Actualización transaccional de instalaciones existentes. Requiere base y rol explícitos. |
| `database/privilegios_auditoria.sql` | Verificación y privilegios compartidos por instalación y actualización. |
| `database/04_productos.sql` | 369 productos del Excel real, una unidad por código. |
| `database/05_usuarios.sql` | Cuentas temporales de administrador y presidente. |
| `scripts/Generar-HashPassword.ps1` | Hash PBKDF2 para las contraseñas temporales. |
| `database/backup.ps1` | Respaldo con `pg_dump` (previsto en el Paso 2.11). |
| `database/restore.ps1` | Restauración controlada (prevista en el Paso 2.11). |

La publicación e instalación preliminar del servidor están en `scripts/Publicar-Servidor.ps1` e `scripts/Instalar-Servidor.ps1`; consulta [Instalación y recuperación del servidor](Instalacion_Servidor_RERUM.md). La tarea programada de Windows no es un servicio nativo. El paquete `artifacts/servidor` es autocontenido para Windows x64 y no incluye secretos, base de datos ni certificado.

### 5.2 Migraciones de EF Core

El proyecto `Rerum.Infrastructure` ya incluye la migración inicial `20261206013632_Inicial`, que reproduce `database/01_schema.sql`. La herramienta `dotnet-ef` está declarada como herramienta local en `.config/dotnet-tools.json` (10.0.15); restaurarla con `dotnet tool restore`.

La fábrica de diseño usa `RERUM_CONNECTION` y tiene una configuración local de respaldo. Configura el acceso autorizado fuera del repositorio. En tiempo de ejecución la API registra la persistencia con `ConnectionStrings:Rerum` cuando la clave está configurada.

#### Comprobación de la línea base en solo lectura

El paso 1.2.1 confirmó que SQL y la inicial definen los mismos 27 nombres de tabla. El snapshot registra EF Core 10.0.15 y las identidades Npgsql. El contexto carga los mapeos por ensamblado y desactiva los índices implícitos de FK. La equivalencia del esquema instalado y el historial actual quedan por comprobar.

1. Genera el SQL inicial para revisión con la herramienta local ya disponible. Este comando genera texto.

```powershell
dotnet ef migrations script 0 20261206013632_Inicial --project src/Rerum.Infrastructure --startup-project src/Rerum.Infrastructure
```

2. Abre una conexión autorizada con un servicio libpq configurado fuera del repositorio. Sustituye el nombre del servicio por el que corresponda. Usa la sesión interactiva para comprobar que el destino sea `rerum` y que la transacción esté en solo lectura. En la consola interactiva, ejecuta el segundo `SELECT` solo cuando el primero confirme la existencia del historial.

```powershell
psql -X -v ON_ERROR_STOP=1 "service=rerum_metadatos dbname=rerum"
```

```sql
BEGIN READ ONLY;
SELECT current_database(), current_setting('transaction_read_only'),
       to_regclass('public."__EFMigrationsHistory"') AS historial;
SELECT "MigrationId", "ProductVersion"
FROM public."__EFMigrationsHistory"
ORDER BY "MigrationId";
ROLLBACK;
```

3. Desde un directorio fuera del repositorio, exporta únicamente el DDL. Usa una referencia aislada ya provisionada con la inicial. Si no existe, compara manualmente la exportación de `rerum` con el SQL del primer paso hasta que se autorice preparar la referencia.

```powershell
pg_dump --schema-only --schema=public --no-owner --no-privileges --exclude-table='public."__EFMigrationsHistory"' --file=rerum-esquema.sql "service=rerum_metadatos dbname=rerum"
pg_dump --schema-only --schema=public --no-owner --no-privileges --exclude-table='public."__EFMigrationsHistory"' --file=rerum-referencia.sql "service=rerum_referencia"
git diff --no-index -- rerum-referencia.sql rerum-esquema.sql
```

Compara columnas, tipos, nulabilidad, valores por defecto, identidades, secuencias, PK, FK y acciones de borrado, restricciones e índices con sus predicados. Distingue diferencias de orden y cabeceras de cambios de estructura. Revisa por separado los propietarios y privilegios visibles con `\dp public.*` y la pertenencia a roles con `\du`, frente a `03_roles.sql`. Limita las consultas a metadatos y al historial de EF Core.

#### Decisión posterior a la comprobación

- Si el historial ya registra la inicial y el esquema coincide, úsala como punto de partida.
- Si falta la inicial y el esquema es equivalente, ensaya en una copia el reconocimiento de la línea base. Si hay diferencias, prepara primero una reconciliación específica.
- Reconciliar el historial o aplicar DDL requiere aprobación independiente. La inicial crea tablas y el script idempotente de EF decide qué ejecutar según el historial. Reserva `01_schema.sql` para bases desechables por sus operaciones `DROP`.
- Crea una migración incremental por cambio coherente. Conserva las ya aplicadas, revisa el SQL y prueba en una base limpia y en una copia representativa. Separa la cuenta de mantenimiento del rol operativo y el aprovisionamiento de roles y semillas del historial del esquema.

### 5.3 Pruebas de integración con PostgreSQL

Cada desarrollador dispone de su propia base local y su entorno de pruebas, con conexiones y configuración independientes. Verifica el destino antes de ejecutar el fixture o comandos de mantenimiento. Comunica en el PR cualquier cambio de esquema y su orden de aplicación. Coordina el snapshot y las migraciones antes de generar cambios desde ambos entornos.

Las pruebas de `Rerum.IntegrationTests` crean una base temporal, aplican la migración y la eliminan al terminar. Requieren una base de mantenimiento accesible en la variable `RERUM_TEST_CONNECTION`; si la variable no existe, las pruebas de persistencia se omiten.

```powershell
$env:RERUM_TEST_CONNECTION = "Host=127.0.0.1;Port=5432;Database=postgres;Username=postgres;Password=..."
dotnet test Rerum.sln
```

Las pruebas cubren la forma del esquema, la idempotencia de la migración, repositorios, unidad de trabajo, auditoría con datos ocultos y consultas de préstamos atrasados.

### 5.4 Codificación de la base

- Base de datos `UTF8`.
- `client_encoding = 'UTF8'`.
- Zona horaria de sesión: `America/Guayaquil`.
- Fechas con hora en `TIMESTAMPTZ`.

---

## 6. Importación del Excel real

Archivo de trabajo: `Inventario Fisico 2026 (Para codificar).xlsx`, hoja `Inventario Fisico (2)`.

Reglas de desarrollo:

- No modificar el archivo original.
- Trabajar con una copia en `tests/datos/`.
- La columna F es el código canónico.
- Las columnas G y H son referencias; la fórmula de Code 128 está rota.
- Normalizar cantidad a 1 para activos.
- Validar 369 códigos únicos antes de insertar.
- La importación debe ser transaccional.

---

## 7. Respaldos en desarrollo

Generar:

```powershell
$numero = "001"  # en producción se toma del consecutivo de RESPALDO
$fecha = Get-Date -Format "dd-MM-yyyy-HH-mm"
$nombre = "respaldo$numero-$fecha.dump"
pg_dump -h localhost -p 5432 -U rerum_app -d rerum `
  -F c -f "respaldos\$nombre"
```

Verificar:

```powershell
pg_restore --list "respaldos\respaldo001-04-12-2026-22-15.dump"
```

> En Windows no se puede usar `:` en el nombre del archivo. Por eso la hora se escribe `22-15` y no `22:15`. “Aumentar hora” significa agregar la hora al nombre; no cambia la frecuencia ni la programación del respaldo.

Restaurar en una base de prueba, nunca sobre la base de trabajo:

```powershell
createdb -h localhost -p 5432 -U rerum_app rerum_prueba
pg_restore -h localhost -p 5432 -U rerum_app -d rerum_prueba "respaldos\archivo.dump"
```

La API expone esta operación como `POST /respaldos/{id}/restaurar-prueba`. Usa `ConnectionStrings:RerumMantenimiento` para crear una base temporal con nombre aleatorio, restaurar y contar sus tablas, y eliminarla al terminar. La cuenta normal de la aplicación no requiere `CREATEDB`. La restauración sobre la base vigente permanece deshabilitada y requiere un procedimiento operativo aprobado.

---

## 8. Convenciones de código

### 8.1 Nombres

| Elemento | Convención | Ejemplo |
|---|---|---|
| Proyectos | PascalCase con prefijo `Rerum.` | `Rerum.Application` |
| Clases, records, enums | PascalCase | `RegistrarPrestamoHandler` |
| Interfaces | `I` + PascalCase | `IPrestamoRepository` |
| Métodos y propiedades | PascalCase | `CalcularFechaLimite` |
| Campos privados | `_camelCase` | `_unitOfWork` |
| Variables y parámetros | camelCase | `codigoBarras` |
| Tablas y columnas SQL | MAYÚSCULAS_CON_GUION_BAJO | `PREST_D_PRODUC` |
| Archivos C# | Igual que la clase principal | `PrestamoService.cs` |
| Carpetas | PascalCase | `Modules/Prestamos/Views` |

- Español para nombres de dominio y mensajes al usuario.
- Sin acentos ni `ñ` en nombres de archivos, tablas, columnas o identificadores.
- Acentos y `ñ` permitidos en textos visibles y datos.

### 8.2 Estilo C#

- `Nullable` habilitado.
- Advertencias tratadas como error.
- Archivos con `using` ordenados y namespaces de archivo (`file-scoped`).
- Métodos cortos y una responsabilidad.
- Sin lógica de negocio en los code-behind de WPF.
- Sin `async void` salvo en manejadores de eventos.
- Cancelación con `CancellationToken` en operaciones de red.

### 8.3 WPF

- MVVM: `Views`, `ViewModels`, `Models` y `Services` por módulo.
- Comandos en lugar de eventos para acciones.
- Estilos y colores en recursos centralizados.
- Tipografía grande y escalable.
- No duplicar componentes: botones, campos, tablas, modales, badges y toasts reutilizables.
- No incluir textos de demostración ni credenciales falsas.

### 8.4 Commits

Formato:

```text
tipo(alcance): descripción breve en imperativo
```

Tipos: `feat`, `fix`, `docs`, `test`, `chore`, `db`, `refactor`.

Ejemplos:

```text
feat(prestamos): registrar devolución y calcular atraso
fix(auth): impedir segunda sesión activa
docs: actualizar guía de progreso
```

---

## 9. Problemas frecuentes

| Síntoma | Causa probable | Solución |
|---|---|---|
| `password authentication failed` | Contraseña o usuario incorrectos. | Revisar `ConnectionStrings__Rerum`; no usar las claves de demostración. |
| `relation does not exist` | Script no ejecutado o base equivocada. | Ejecutar el esquema en la base correcta. |
| `dotnet ef` no se reconoce | Falta la herramienta. | `dotnet tool install --global dotnet-ef`. |
| Error al crear WPF | SDK o carga de trabajo incompleta. | Instalar .NET Desktop Runtime/SDK en Windows. |
| Acentos dañados en consola | Codificación de la consola. | `chcp 65001` y revisar `client_encoding`. |
| `psql` no está en PATH | PostgreSQL no agregó `bin`. | Agregar `C:\Program Files\PostgreSQL\17\bin` al PATH. |
| El cliente no conecta a la API | URL, firewall o certificado. | Revisar el destino en Configurar servidor, puerto, certificado y reglas del cortafuegos local. |

---

## 10. Lista de verificación antes de cada commit

- [ ] `dotnet build` sin errores.
- [ ] `dotnet test` pasa.
- [ ] No hay secretos, contraseñas ni cadenas reales.
- [ ] No hay datos de demostración en pantallas de producción.
- [ ] Los permisos por rol se probaron en servidor y cliente.
- [ ] La operación sensible genera auditoría.
- [ ] La documentación y `docs/03_Guia_Progreso.md` están actualizadas.
- [ ] El mensaje de commit describe el cambio.

---

## 11. Referencias

- `docs/01_Contexto_Y_Arquitectura.md`
- `docs/02_Plan_Implementacion.md`
- `docs/03_Guia_Progreso.md`
- `docs/05_Seguridad_Y_Codificacion.md`
- `docs/EstructuraProyecto.txt`
