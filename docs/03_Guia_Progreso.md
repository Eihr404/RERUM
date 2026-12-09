# RERUM — Guía de progreso

**Proyecto:** RERUM — Sistema de inventario del Conjunto Habitacional Dos Hemisferios  
**Documento:** Bitácora y estado del avance  
**Versión:** 1.0 — borrador para revisión  
**Fecha:** 2026-12-05  
**Rama del paso 1.2.1:** `feature/base-transversal`
**Responsables del seguimiento:** Persona A y Persona B, cada una en sus actividades.

> Esta guía es la fuente de verdad del avance real. Cada paso terminado se registra aquí con lo que se hizo y con la frase **“falta por hacer el paso X sobre …”**. Si un paso no está en esta guía, no se considera terminado.

---

## 1. Estado general

| Área | Estado | Observación |
|---|---|---|
| Documentos base | Terminados en borrador | 5 documentos creados y commiteados localmente. |
| Solución .NET | Estructura base creada | Pasos 0.1 a 1.2 completados; compila y pasa pruebas. |
| Base de datos | Regularizada, con datos iniciales | `01_schema.sql` a `05_usuarios.sql`; 27 tablas, 21 áreas, 369 productos y 2 cuentas iniciales. |
| Persistencia | Mapeada y probada | Migración EF Core equivalente al esquema, repositorios, unidad de trabajo y auditoría automática. |
| API | Configuración base lista | Logging JSON, `ProblemDetails`, health check y carpetas; los módulos empiezan en el Paso 1. |
| Cliente WPF | A.1 y A.2 implementados y validados localmente | Configuración manual y pruebas de salud antes del login. Pendientes acceso real, descubrimiento y módulos operativos. |
| Pruebas | Automatizadas y PostgreSQL temporal validados | 259 unitarias, 88 de integración y 51 Desktop; 398 aprobadas, sin omitidas en la ejecución de 2026-12-07. |
| Módulos funcionales | Persona B implementó backend y entrega preliminar | 2.1, trabajadores de 2.2 y 2.7 integrados en `develop`; 2.8/2.9 validados con HTTP y Excel real; 2.11 restaura a base temporal; Fase 3 de B agrega indicadores administrativos, préstamos/bajas y exportación XLSX común; Fase 5 incluye paquete e instalador preliminar. Aún faltan pruebas LAN/sitio, recuperación productiva y vistas del dashboard/exportación de A. |
| Integración | PR #10 integrado; cierre del Bloque 4 pendiente de PR | `develop` incluye PR #10 (`c3cf7f2`). Los cambios de indicadores, exportación y despliegue están en `feature/usuarios-permisos` y deben integrarse mediante el PR del cierre actual. |


---

## 2. Decisiones cerradas y pendientes

### 2.1 Cerradas con fuente escrita o decisión de la administración

| Tema | Decisión | Fuente |
|---|---|---|
| Arquitectura | WPF + ASP.NET Core API + PostgreSQL, cliente-servidor en LAN. | Acta, Alcance, `ConversacionDivision.txt`. |
| Roles | `r_admin` y `r_asistente`. | Script de base y decisión de la administración. |
| Asistente | No crea productos, **no compra**, no da de baja, no gestiona usuarios/categorías/proveedores/compras/respaldos; sus operaciones requieren aprobación. | Decisión de la administración. |
| Reposición del Asistente | Ajuste directo de stock de un producto existente; **no es compra**; queda pendiente de aprobación. | Última instrucción del presidente. |
| Entradas de producto nuevo | Solo por compra, registrada por un Administrador. | Decisión de la administración. |
| Código canónico | Columna F del Excel. | Excel real. |
| Códigos de barras | Code 128 para etiquetas nuevas; Code 39 histórico aceptado. | Decisión de la administración. |
| Cantidad de activos | 1 por fila/código; 369 unidades. | Análisis del Excel. |
| Imágenes | Se suben desde la app; ruta relativa en `PRODUCTO.IMAGEN`; placeholder si falta. | Decisión de la administración. |
| Documentos | Solo rutas a una carpeta compartida; abrir, mostrar en carpeta, verificar y actualizar ruta. Sin subir archivos. | Decisión de la administración. |
| Logo | SVG/PNG transparente entregado por la administración. | Decisión de la administración. |
| Reportes | Exportación a Excel; sin PDF. | Declaración de Alcance. |
| Baja física | 48 horas, configurable. | Decisión de la administración (reemplaza los 7 días del Alcance). |
| Hora de préstamo | 17:30 por defecto, salvo fecha/hora distinta. Solo el presidente la cambia. | Decisión de la administración (reemplaza las 17:00). |
| Respaldos | El nombre lleva fecha y hora al final: `respaldo001-DD-MM-YYYY-HH-MM.dump`. | Decisión de la administración. |
| Rol Auditor | Solo dos roles de base de datos; “solo ver” es una bandera de aplicación (`SOLO_LECTURA`) que un administrador puede activar en una cuenta de asistente. La cuenta presidencial no puede quedar en solo lectura porque debe poder cambiar la hora límite. | Decisión de la administración. |

### 2.2 Pendientes de confirmación

| Tema | Estado | Qué falta |
|---|---|---|
| Cuenta del presidente | PROVISIONAL | Existe `presidente.inicial`; falta la cuenta real con `ES_PRESIDENTE=TRUE`. |
| Credenciales de PostgreSQL | PENDIENTE | La administración o el equipo deben definir usuario/clave. |
| Nombres reales de usuarios | PENDIENTE | La administración debe entregar nombres, cédulas y cargos. |
| Logo definitivo | PENDIENTE | La administración debe entregar SVG/PNG transparente. |
| Escáner de códigos | PENDIENTE | Confirmar modelo y modo HID. |
| Servidor y red | PENDIENTE | Definir descubrimiento, confianza del servidor, configuración manual y ubicación de respaldos. El despliegue debe admitir cambios de IP. |
| Préstamo registrado después de las 17:30 | CONFIRMADO | Vence a las 17:30 del día siguiente; regla confirmada por la administración y verificada manualmente. |

---

## 3. Bitácora de pasos terminados

### 3.1 Formato obligatorio

Cada entrada debe tener:

```text
Fecha:
Paso:
Qué se hizo:
Verificación:
Commit:
Falta por hacer el paso X sobre ...
```

### 3.2 Registro

#### 2026-12-04 — Revisión de fuentes y cierre de decisiones iniciales

- **Paso:** análisis previo (sin número de fase).
- **Qué se hizo:** se revisaron el Acta, la Declaración de Alcance, la conversación de división, el script de base, el Excel real y el prototipo visual. Se identificaron brechas de base de datos y decisiones pendientes.
- **Verificación:** inventario de 369 productos y 369 códigos únicos; script actual con `DOCUMENTO_MOV`; repositorio limpio antes de empezar.
- **Commit:** `e874ea3` — `docs(db): incorporar script con tabla DOCUMENTO_MOV`.
- **Falta por hacer el paso 0.1 sobre creación de la solución y los proyectos.**

#### 2026-12-04 — Documento de contexto y arquitectura

- **Paso:** documentación base, previa al Paso 0.1.
- **Qué se hizo:** se creó `docs/01_Contexto_Y_Arquitectura.md` con contexto, alcance, roles, reglas, arquitectura, modelo de datos, Excel, interfaz, división de trabajo, desviaciones, riesgos y criterios de aceptación.
- **Verificación:** en ese momento se usaron los valores escritos (7 días y 17:00) y las notas ambiguas quedaron **POR CONFIRMAR**. La entrada del 2026-12-04 “Actualización de decisiones de la administración” reemplaza esos valores por 48 horas y 17:30.
- **Commit:** `6255163` — `docs: contexto, alcance y arquitectura`.
- **Falta por hacer el paso 0.1 sobre creación de la solución y los proyectos.**

#### 2026-12-04 — Plan de implementación

- **Paso:** documentación base, previa al Paso 0.1.
- **Qué se hizo:** se creó `docs/02_Plan_Implementacion.md` con fases 0 a 5, pasos, definition of done, plan de pruebas, plan de commits, estimación y riesgos.
- **Verificación:** cada paso tiene criterio de cierre y commit; se incluyen los módulos de Persona B y las dependencias con Persona A.
- **Commit:** `ccfde22` — `docs: plan de implementacion por fases`.
- **Falta por hacer el paso 0.1 sobre creación de la solución y los proyectos.**

#### 2026-12-04 — Guía de instalación y desarrollo

- **Paso:** documentación base, previa al Paso 0.1.
- **Qué se hizo:** se creó `docs/04_Guia_Desarrollo.md` con requisitos verificados, estructura, creación de la solución, configuración sin secretos, base de datos, migraciones, importación, respaldos, convenciones y problemas frecuentes.
- **Verificación:** versiones comprobadas en el equipo: .NET 10.0.400, Git 2.51.0, PostgreSQL 17.6.
- **Commit:** `47cb11f` — `docs: guia de instalacion y desarrollo`.
- **Falta por hacer el paso 0.1 sobre creación de la solución y los proyectos.**

#### 2026-12-04 — Documento de seguridad, codificación y estandarización

- **Paso:** documentación base, previa al Paso 0.1.
- **Qué se hizo:** se creó `docs/05_Seguridad_Y_Codificacion.md` con roles, autenticación, sesión única, contraseñas, aprobaciones, auditoría, validación, archivos, red, secretos, respaldos, dependencias, Agente de Seguridad, codificaciones, estandarización documental y lista de verificación.
- **Verificación:** se incluyó la lista de bloqueo del Agente de Seguridad y las decisiones pendientes.
- **Commit:** `22bf0a9` — `docs: seguridad, codificacion y estandarizacion`.
- **Falta por hacer el paso 0.1 sobre creación de la solución y los proyectos.**

#### 2026-12-04 — Guía de progreso

- **Paso:** documentación base, previa al Paso 0.1.
- **Qué se hizo:** se creó este documento con el estado real, decisiones cerradas y pendientes, bitácora y siguientes pasos.
- **Verificación:** los commits anteriores existen en la rama local y el árbol queda limpio al cerrar.
- **Commit:** `f5c6ece` — `docs: guia de progreso`.
- **Falta por hacer el paso 0.1 sobre creación de la solución y los proyectos.**

#### 2026-12-04 — Actualización de decisiones de la administración

- **Paso:** documentación base, previa al Paso 0.1.
- **Qué se hizo:** se actualizaron los cinco documentos con las decisiones confirmadas:
  - Hora límite de préstamo: **17:30** por defecto, salvo fecha/hora distinta; si no se devuelve, queda pendiente y luego atrasado. Solo la cuenta con `ES_PRESIDENTE` puede cambiarla.
  - Baja física: **48 horas** en lugar de 7 días.
  - El Asistente **no compra**; solo repone stock de productos existentes, con aprobación y sin crear compra.
  - Documentos: **solo rutas** a una carpeta compartida, con abrir, mostrar en carpeta, verificar y actualizar ruta. Sin subir archivos.
  - Respaldos: el nombre lleva fecha y hora al final; “aumentar hora” es solo el nombre, no la programación. Se usa `-` en vez de `:` por limitación de Windows.
  - Solo dos roles de base de datos; el “solo ver” es una bandera de aplicación (`SOLO_LECTURA`), no un rol nuevo.
- **Verificación:** se revisó que no quedaran valores contradictorios de 7 días o 17:00 en los documentos (salvo como referencia histórica del Alcance).
- **Commit:** `667935d` — `docs: actualizar decisiones de la administracion`.
- **Falta por hacer el paso 0.1 sobre creación de la solución y los proyectos.**

#### 2026-12-04 — Paso 0.1: solución y proyectos

- **Paso:** 0.1 — crear la solución y los proyectos.
- **Qué se hizo:** se creó `Rerum.sln` (formato clásico para compatibilidad con Visual Studio), los seis proyectos de `src/` y los dos de `tests/`; se configuraron las referencias permitidas y se eliminaron los `vacio.txt` de marcador.
- **Verificación:** `dotnet build Rerum.sln` compila con 0 advertencias y 0 errores; `dotnet test Rerum.sln --no-build` pasa las dos pruebas de plantilla.
- **Commit:** `d62292f` — `chore(sln): crear estructura base de proyectos`.
- **Falta por hacer el paso 0.2 sobre configuración transversal del repositorio.**

#### 2026-12-04 — Paso 0.2: estilo, nulabilidad y documentación base

- **Paso:** 0.2 — configuración transversal del repositorio.
- **Qué se hizo:** se agregaron `.gitignore`, `.editorconfig` (UTF-8 sin BOM, CRLF, estilo C#), `Directory.Build.props` (`net10.0`, `Nullable`, `TreatWarningsAsErrors`, analizadores) y `README.md` con requisitos, estructura, comandos y enlaces a `docs/`. Se reemplazó el endpoint de ejemplo por `GET /health`.
- **Verificación:** `dotnet format Rerum.sln --verify-no-changes` pasa; `dotnet build Rerum.sln` compila con 0 advertencias y 0 errores.
- **Commit:** `533b6d2` — `chore: configurar estilo, nulabilidad y advertencias`.
- **Falta por hacer el paso 0.3 sobre regularizar la base de datos.**

#### 2026-12-04 — Paso 0.3: base de datos regularizada

- **Paso:** 0.3 — regularizar la base de datos y probarla desde cero.
- **Qué se hizo:** se creó `database/01_schema.sql` con las 27 tablas, `DROP TABLE IF EXISTS ... CASCADE` idempotente, PK con identity, índices completos y los cambios de la sección 7.3 del documento de arquitectura: `SESION_USUARIO`, `AUDITORIA`, `CONFIGURACION`, `ES_PRESIDENTE`, `SOLO_LECTURA`, `DOCUMENTO` por ruta, estados de aprobación, baja física/lógica y nombres de respaldo. Se creó `database/02_seed.sql` con los 3 estados de préstamo, 17 nombres de área y 21 combinaciones área-prefijo del Excel real, y las claves `HORA_LIMITE_PRESTAMO='17:30'` y `BAJA_FISICA_HORAS='48'`. Se creó `database/03_roles.sql` con solo `r_admin` y `r_asistente`, sin usuarios ni contraseñas reales. Se corrigió la unicidad de `CATEGORIA_AREA` porque el Excel repite `BM4-JAR` en `Bodega Mz4` y `Bodega Mz5`.
- **Verificación:** base temporal limpia en PostgreSQL 17 (puerto 55432): los tres scripts se ejecutaron con `ON_ERROR_STOP=1`; una segunda ejecución completa confirmó la idempotencia; el resultado fue 27 tablas, 21 áreas, 3 estados y 2 claves de configuración. Pruebas adicionales dentro de una transacción con `ROLLBACK`: solo un presidente, un asistente no puede ser presidente, `DOCUMENTO` exige exactamente un padre y una baja física no acepta un producto referenciado. La base temporal se eliminó al terminar.
- **Commit:** `7efb198` — `feat(db): regularizar esquema, semilla y roles`.
- **Falta por hacer el paso 0.4 sobre configurar la API, logging, health check y carpetas.**

#### 2026-12-04 — Paso 0.4: configuración de la aplicación

- **Paso:** 0.4 — configuración de la API, logging, health check y carpetas.
- **Qué se hizo:** se completaron `appsettings.json` y `appsettings.Development.json` sin secretos, con las claves de conexión, autenticación, baja física, préstamos, zona horaria, archivos, respaldos e importación. Se crearon las opciones tipadas en `Rerum.Application/Configuration/OpcionesRerum.cs` y la resolución de rutas en `Rerum.Server/Configuration/RutasAlmacenamiento.cs`. La API usa logging estructurado JSON por consola, `ProblemDetails` para errores y un health check JSON en `GET /health`. Al iniciar crea las carpetas de imágenes y respaldos; si la carpeta compartida de documentos no está disponible, registra una advertencia y continúa para poder trabajar en desarrollo. En `appsettings.Development.json` las tres carpetas se resuelven bajo `src/Rerum.Server/storage/`, que está ignorado por Git.
- **Verificación:** `dotnet build Rerum.sln` compila con 0 advertencias y 0 errores; `dotnet format Rerum.sln --verify-no-changes` pasa; `dotnet test Rerum.sln --no-build` pasa las 2 pruebas. La API se inició en Development y `GET /health` respondió `status: ok`, creando `storage/imagenes`, `storage/documentos` y `storage/respaldos`. También se probó el arranque en Production: la UNC de ejemplo no existe, se registró la advertencia y la API siguió respondiendo. Las carpetas vacías creadas en `C:\Rerum` durante esa prueba se eliminaron.
- **Commit:** `36f97ec` — `chore(api): configuracion base, logging y health check`.
- **Falta por hacer el paso 0.5 sobre cargar los datos semilla y los usuarios iniciales.**

#### 2026-12-05 — Paso 0.5: datos iniciales

- **Paso:** 0.5 — catálogos, áreas, productos del Excel y usuarios iniciales.
- **Qué se hizo:** se cargaron los 369 productos del Excel real en `database/04_productos.sql`; cada fila es una unidad física (`CANTIDAD_ACTUAL=1`) porque la columna B del Excel contiene el número del ítem en varias filas, no una cantidad. Se creó `database/05_usuarios.sql` con las cuentas provisionales `admin.inicial` y `presidente.inicial` (`DEBE_CAMBIAR_PASSWORD=TRUE`; solo la segunda con `ES_PRESIDENTE=TRUE`). Las contraseñas no se guardan en el repositorio: `scripts/Generar-HashPassword.ps1` genera el hash PBKDF2-HMAC-SHA256 con 600.000 iteraciones y sal de 128 bits, y el script SQL lo recibe por variables de `psql`. Se documentó que los estados de aprobación, los estados de producto y los tipos de baja son restricciones `CHECK` del esquema, no tablas de catálogo. La guía de desarrollo explica la secuencia completa `01` a `05` y el uso del generador de hash.
- **Verificación:** base temporal limpia en PostgreSQL 17 (puerto 55433) con `ON_ERROR_STOP=1`: 369 productos, 369 códigos únicos, 0 duplicados, 0 productos con stock negativo, 21 áreas, 3 estados de préstamo, 2 claves de configuración, 2 usuarios y exactamente 1 presidente. Una segunda ejecución de `04_productos.sql` y `05_usuarios.sql` mantuvo 369 productos, 2 usuarios y 1 presidente. Los hashes almacenados se verificaron contra sus contraseñas temporales y rechazaron una contraseña incorrecta. `dotnet build Rerum.sln` compila con 0 advertencias y 0 errores; `dotnet format Rerum.sln --verify-no-changes` y `dotnet test Rerum.sln --no-build` pasan. La base temporal se eliminó al terminar.
- **Commit:** `8e27c05` — `db(seed): catalogos, areas, productos y usuarios iniciales`.
- **Falta por hacer el paso 1.1 sobre definir el dominio, los contratos y las reglas.**

#### 2026-12-05 — Paso 1.1: dominio y contratos

- **Paso:** 1.1 — entidades, enums, reglas invariantes, DTOs e interfaces de repositorios.
- **Qué se hizo:** se modelaron 27 entidades equivalentes a las 27 tablas (`Usuario`, `SesionUsuario`, `Auditoria`, `Configuracion`, `Producto`, `CategoriaArea`, `Proveedor`, `Compra`, `DetalleCompra`, `Movimiento`, `DetalleMovimiento`, `Prestamo`, `DetallePrestamo`, `Baja`, `Documento`, `Respaldo`, `Importacion`, catálogos y relaciones). Se crearon 12 enums con sus códigos de base y los value objects `RutaDocumento` (solo rutas relativas dentro de la carpeta compartida) y `NombreRespaldo` (formato `respaldoNNN-DD-MM-YYYY-HH-MM.dump`). Las reglas quedaron en Domain: stock no negativo, activo unitario, préstamo solo de activos, hora límite 17:30 o la fecha/hora indicada, baja física dentro de 48 horas y sin relaciones, aprobación obligatoria del Asistente, reposición de stock sin compra ni producto nuevo, bloqueo de escritura para `SOLO_LECTURA` y cambio de hora límite solo para `ES_PRESIDENTE`. En `Rerum.Contracts` se definieron los DTOs y requests/responses por módulo, `RespuestaError`, `RespuestaPaginada<T>` y `SolicitudPaginacion`. En `Rerum.Application` se definieron `IRepositorio`, los repositorios por agregado y `IUnidadDeTrabajo`.
- **Verificación:** `dotnet build Rerum.sln` compila con 0 advertencias y 0 errores; `dotnet format Rerum.sln --verify-no-changes` pasa; `dotnet test Rerum.sln --no-build` ejecuta 29 pruebas unitarias de dominio y contratos, todas correctas, más la prueba de plantilla de integración. Las pruebas cubren stock, activo unitario, préstamo de activos, 17:30, baja física de 48 horas, aprobación del Asistente, solo lectura, presidente, rutas y nombres de respaldo.
- **Commit:** `b979a6f` — `feat(domain): entidades, enums y reglas base`.
- **Falta por hacer el paso 1.2 sobre persistencia con EF Core, mapeos, migraciones y repositorios.**

#### 2026-12-06 — Paso 1.2: persistencia con EF Core

- **Paso:** 1.2 — `RerumDbContext`, mapeos por entidad, migración inicial, repositorios, unidad de trabajo y auditoría automática.
- **Qué se hizo:** se agregaron `Microsoft.EntityFrameworkCore` y `Microsoft.EntityFrameworkCore.Design` 10.0.15 y `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0.4. Se creó `RerumDbContext` con los 27 `DbSet`, convenciones de UTC para `TIMESTAMPTZ`, `DATE` para las fechas sin hora y supresión de índices automáticos de claves foráneas para reproducir exactamente el esquema aprobado. Se agregaron las 9 configuraciones por entidad (`Persistence/Configurations`) con tablas, columnas, tipos, `CHECK`, `UNIQUE`, índices, claves foráneas y valores por defecto. Se generó la migración inicial `20261206013632_Inicial`, se implementaron los repositorios por agregado, `UnidadDeTrabajo` con transacciones y `InterceptorAuditoria`, que registra altas, cambios y bajas en `AUDITORIA` y oculta contraseñas y tokens con `[OCULTO]`. La inyección de dependencias queda en `AgregarPersistencia`. Se reemplazó la prueba de plantilla por 6 pruebas de integración que crean una base temporal desde `RERUM_TEST_CONNECTION`.
- **Verificación:** la migración se comparó contra `database/01_schema.sql` en una base limpia de PostgreSQL 17: 27 tablas, 72 índices (sin contar `__EFMigrationsHistory`), 13 restricciones `UNIQUE` y `producto.tipo` sin valor por defecto. Las 6 pruebas de integración cubren forma del esquema, idempotencia de la migración, CRUD y búsqueda de productos, préstamos atrasados y documentos por ruta, auditoría con datos ocultos y reversión de transacciones. `dotnet build Rerum.sln` compila con 0 advertencias y 0 errores; `dotnet format Rerum.sln --verify-no-changes` pasa; `dotnet test Rerum.sln` ejecuta 29 pruebas unitarias y 6 de integración, todas correctas. Las pruebas de integración se omiten cuando no existe `RERUM_TEST_CONNECTION`.
- **Commit:** `9a3e167` — `feat(infra): DbContext, mapeos y repositorios`.
- **Falta por hacer el paso 1.3 sobre autenticación con hash de contraseñas, sesión única y cambio de contraseña.**

---

#### 2026-12-06 — Paso 1.2.1: consolidación técnica y documental

- **Paso:** 1.2.1 — instrucciones del agente, plan individual y revisión de migraciones.
- **Qué se hizo:** se creó `AGENTS.md` y se documentaron la hoja de ruta, los pendientes y la comprobación de la línea base.
- **Verificación:** revisión estática de SQL, migración, snapshot y configuración EF Core. Compilaron los ocho proyectos con cero errores y advertencias. Pasaron las 29 pruebas unitarias. La comprobación en vivo y las pruebas de integración quedaron pendientes por falta de conexiones autorizadas en esta ejecución.
- **Referencia previamente verificada:** PostgreSQL 17.9, base `rerum`, rol operativo `rerum_app`, 27 tablas instaladas por SQL, 369 productos con códigos únicos, 21 categorías/áreas, dos cuentas iniciales, API local en `http://localhost:5246` con control de vida satisfactorio y WPF ejecutable. Las seis pruebas de integración aprobadas corresponden a esa verificación previa.
- **Commit:** pendiente de autorización.

---

#### 2026-12-06 — Paso 1.3.2: generación y verificación de contraseñas

- **Implementación original (Persona B):** servicio y pruebas en `7a3d5e7`, con registro documental en `c732cd4`. Ambos commits se conservan en el merge preparado.
- **Corrección e integración (Persona A):** el verificador admite únicamente PBKDF2-HMAC-SHA256 con 600.000 iteraciones, sal aleatoria de 16 bytes y resultado de 32 bytes. Valida longitud total y estructura antes de decodificar, exige los tamaños exactos y deriva únicamente tras validar los parámetros. Conserva la comparación en tiempo constante. El perfil vigente no requiere rehash y los registros inválidos se rechazan.
- **Conflictos resueltos:** plan y guía de progreso. Se mantuvieron la reorganización A/B, la validación de 1.3.1 con 38 pruebas, los criterios de 1.3.1.A y la reconciliación de EF Core pendiente. Se incorporó el trabajo de Persona B sin reemplazar la hoja de ruta vigente.
- **Verificación de la integración:** compilaron los ocho proyectos con cero errores y advertencias. La verificación de formato de la solución pasó. La suite unitaria registró 71 aprobadas, 0 fallidas y 0 omitidas, incluidos el vector sintético no ASCII generado con PowerShell y los rechazos de entradas no autorizadas. La suite de integración no se ejecutó por falta de una conexión de pruebas autorizada.
- **Pendientes:** aprobación del commit del merge, política de contraseñas comunes o reutilizadas y eventual actualización de hashes cuando exista un perfil nuevo. El paso 1.3.3 (login y sesión única) queda para la siguiente actividad autorizada.

---

#### 2026-12-06 — Paso 1.3.3: login y sesión única

- **Paso:** 1.3.3 — inicio de sesión con usuario/contraseña, bloqueo por intentos fallidos y una sola sesión activa.
- **Qué se hizo:** se creó `Rerum.Application/Autenticacion` con `IServicioAutenticacion`, `ServicioAutenticacion`, `SolicitudLogin`, `ResultadoLogin`, `MotivoFalloAutenticacion` y `AutenticacionFallidaException`. El servicio reutiliza `IServicioPassword` y `IUnidadDeTrabajo`, valida la cuenta activa, rechaza cuentas bloqueadas, acumula intentos fallidos y bloquea 15 minutos tras 5 fallos (valores configurables en `Auth`). Crea la sesión con un token opaco de 256 bits (`GeneradorTokenSesion`) y guarda solo su hash SHA-256 en `SESION_USUARIO`; devuelve el token en claro una sola vez. Si ya existe una sesión activa, rechaza el segundo inicio y no cierra la sesión existente. Restablece intentos y desbloquea al iniciar correctamente, regenera el hash si la política cambió y registra en `AUDITORIA` los accesos correctos, fallidos y rechazados. Se agregó el endpoint `POST /auth/login`, el registro de dependencias de autenticación y los parámetros `MaxIntentosFallidos` y `MinutosBloqueo`. La validación de tokens, el logout, la expiración y el cambio obligatorio de contraseña quedan para los pasos 1.3.4 a 1.3.6.
- **Verificación:** `dotnet build Rerum.sln` compila con 0 advertencias y 0 errores; `dotnet format Rerum.sln --verify-no-changes` pasa; `dotnet test Rerum.sln` ejecuta 75 pruebas unitarias correctas (16 nuevas de login y tokens) y las de integración según `RERUM_TEST_CONNECTION`. Las pruebas cubren login correcto, contraseña incorrecta, usuario inexistente, bloqueo por intentos, cuenta inactiva, segunda sesión, desbloqueo, rehash, truncado de equipo/IP y tokens aleatorios. No se modificó el esquema de PostgreSQL, los contratos compartidos ni la interfaz WPF.
- **Commit:** `fddc4c5` — `feat(auth): login y sesion unica`.
- **Falta por hacer el paso 1.3.4 sobre validación de tokens de sesión.**

#### 2026-12-06 — Paso 1.3.4: validación de tokens de sesión

- **Paso:** 1.3.4 — validar el token opaco en cada petición autenticada y aplicar expiración.
- **Qué se hizo:** se agregó `IContextoUsuario`, `ResultadoValidacionSesion`, `IServicioSesiones` y `ServicioSesiones`. El servicio calcula el hash del token presentado, lo busca en `SESION_USUARIO` con su usuario, exige sesión activa y cuenta habilitada, aplica la expiración absoluta (`Auth:TokenHoras`) y por inactividad (`Auth:InactividadMinutos`), cierra las sesiones vencidas y actualiza `ULTIMA_ACTIVIDAD` en las válidas. Se añadió `ObtenerPorTokenHashAsync` al repositorio de sesiones con carga del usuario. En la API se registró el esquema `Sesion`, que lee `Authorization: Bearer <token>`, crea las reclamaciones de identidad (id, usuario, rol y sesión), completa `IContextoUsuario` y el contexto de auditoría automática, y responde `401` con `WWW-Authenticate: Bearer` y un error JSON cuando la sesión no es válida. `GET /auth/me` quedó protegido para devolver la identidad de la sesión actual. No se implementaron logout, revocación ni cambio de contraseña.
- **Verificación:** `dotnet build Rerum.sln` compila con 0 advertencias y 0 errores; `dotnet format Rerum.sln --verify-no-changes` pasa; `dotnet test Rerum.sln` ejecuta 84 pruebas unitarias correctas (9 nuevas de validación de sesión) y 11 de integración, con 4 correctas y 7 omitidas por no configurar `RERUM_TEST_CONNECTION`. Las pruebas nuevas cubren token válido, token vacío o desconocido, sesión cerrada, expiración por inactividad, expiración absoluta, cuenta inactiva y los rechazos `401` de `/auth/me` sin token y con token inválido. No se modificó el esquema de PostgreSQL, los contratos compartidos ni la interfaz WPF.
- **Commit:** `1016c59` — `feat(auth): validacion de tokens de sesion`.
- **Falta por hacer el paso 1.3.5 sobre logout, expiración y revocación de sesiones.**

#### 2026-12-06 — Paso 1.3.5: logout, expiración y revocación de sesiones

- **Paso:** 1.3.5 — invalidar el token al cerrar sesión, aplicar la expiración y permitir que un administrador revoque sesiones activas.
- **Qué se hizo:** se amplió `IServicioSesiones` con `CerrarSesionAsync` y `RevocarSesionesUsuarioAsync`. El logout cierra únicamente la sesión autenticada y la deja en estado `CERRADA`; la revocación administrativa cierra todas las sesiones activas del usuario en estado `REVOCADA`. Ambas acciones registran en `AUDITORIA` (`LOGOUT` y `SESION_REVOCADA`) con el usuario responsable, el usuario afectado, el equipo y la dirección IP truncados. `PoliticaSesion` centraliza la expiración absoluta y por inactividad, y ahora el login cierra una sesión vencida antes de evaluar la regla de sesión única, de modo que un token vencido no bloquea un acceso nuevo. `RevocarActivasAsync` devuelve cuántas sesiones revocó. La API expone `POST /auth/logout` para la sesión actual y `POST /auth/usuarios/{idUsuario:int}/revocar`, restringido al rol `r_admin`, que informa el usuario y la cantidad de sesiones revocadas. No se agregó una tarea en segundo plano: la expiración se materializa al validar el token y antes de un nuevo login. No se modificó el esquema de PostgreSQL, los contratos compartidos ni la interfaz WPF.
- **Verificación:** `dotnet build Rerum.sln` compila con 0 advertencias y 0 errores; `dotnet format Rerum.sln --verify-no-changes` pasa; `dotnet test Rerum.sln` ejecuta 90 pruebas unitarias correctas (6 nuevas) y 13 de integración, con 6 correctas y 7 omitidas por no configurar `RERUM_TEST_CONNECTION`. Las pruebas nuevas cubren logout propio, logout con usuario ajeno, logout repetido, revocación de varias sesiones, revocación sin sesiones activas, cierre de una sesión vencida antes de un nuevo login y los rechazos `401` de logout y revocación sin token.
- **Commit:** `d769a10` — `feat(auth): logout, expiracion y revocacion de sesiones`.
- **Falta por hacer el paso 1.3.6 sobre el cambio obligatorio de contraseña.**

#### 2026-12-06 — Paso 1.3.6: cambio obligatorio de contraseña

- **Paso:** 1.3.6 — cambio obligatorio de contraseña para cuentas temporales (`DEBE_CAMBIAR_PASSWORD`) y bloqueo de rutas mientras esté pendiente.
- **Qué se hizo:** se agregaron `SolicitudCambioPassword`, `CambioPasswordFallidaException` (`MotivoFalloCambioPassword`) y `CambiarPasswordAsync` en `IServicioAutenticacion` / `ServicioAutenticacion`. El servicio valida cuenta activa, verifica la contraseña actual (auditando `CAMBIO_PASSWORD_FALLIDO` si falla), valida la política mínima mediante `IServicioPassword`, impide reutilizar la contraseña actual, actualiza `PasswordHash`, desactiva `DebeCambiarPassword` y audita `CAMBIO_PASSWORD`. En `Rerum.Server` se agregó `POST /auth/change-password` y `MiddlewarePasswordObligatoria.UsarPasswordObligatoria(app)` (registrado en `Program.cs` entre `UseAuthentication` y `UseAuthorization`), que responde `403` (`cambio_password_requerido`) en rutas generales mientras `DEBE_CAMBIAR_PASSWORD=TRUE` y permite únicamente `/auth/login`, `/auth/logout`, `/auth/me`, `/auth/change-password` y `/health`. No se modificó el esquema de PostgreSQL, los contratos compartidos ni la interfaz WPF.
- **Verificación:** `dotnet build Rerum.sln --no-restore -m:1` compila los 8 proyectos con 0 advertencias y 0 errores; `dotnet format Rerum.sln --verify-no-changes --no-restore` pasa; `dotnet test Rerum.sln --no-build` aprueba 95 pruebas unitarias (5 nuevas sobre cambio de contraseña) y 15 de integración (incluyendo 1 prueba de rechazo `401` en `/auth/change-password` y 8 casos de `MiddlewarePasswordObligatoriaTests`), con 7 pruebas dependientes de PostgreSQL omitidas por no configurar `RERUM_TEST_CONNECTION`.
- **Commit:** `112b14e` — `feat(auth): cambio obligatorio de contrasena`.
- **Falta por hacer el paso 1.3.7 sobre la pantalla de login en WPF.**

#### 2026-12-06 — Paso 1.3.7: pantalla de login en WPF

- **Paso:** 1.3.7 — pantalla de inicio de sesión, verificación previa del servidor y flujo de cambio obligatorio de contraseña en `Rerum.Desktop`.
- **Qué se hizo:** se creó la base MVVM y visual de `Rerum.Desktop` (`BaseViewModel`, `ComandoAsincrono`, `InversoBoolAVisibilidadConverter`, `Resources/EstilosBase.xaml` con la paleta oficial y tipografía legible de 14 a 28 px), junto con `appsettings.json` (`Api:BaseUrl`), `ConfiguracionCliente` (lectura de `RERUM_API_URL`, preferencia local o `appsettings.json`), `AlmacenSesionEnMemoria` (solo RAM, sin persistir tokens ni contraseñas), `PreferenciasUsuarioLocal` (recuerda únicamente último usuario y URL manual en AppData local) y `ClienteAutenticacionApi` (`GET /health`, `POST /auth/login`, `POST /auth/change-password`, `POST /auth/logout` y mapeo de `RespuestaError`). Se implementaron `LoginViewModel` y `LoginView` con validación previa de identidad del servidor (`/health`) antes de enviar credenciales, configuración manual de servidor en LAN, limpieza inmediata de contraseñas tras cada intento y transición automática al formulario de cambio obligatorio de contraseña cuando `DebeCambiarPassword` es verdadero. `App.xaml.cs` abre `LoginView` antes de mostrar `MainWindow` con el usuario y rol conectados. `Rerum.UnitTests` pasó a `net10.0-windows` para probar `ClienteAutenticacionApi` y `LoginViewModel`. No se modificaron el esquema, los contratos compartidos ni `Program.cs`.
- **Verificación:** `dotnet build Rerum.sln --no-restore -m:1` compila los 8 proyectos con 0 advertencias y 0 errores; `dotnet format Rerum.sln --verify-no-changes --no-restore` pasa; `dotnet test Rerum.sln --no-build` aprueba 115 pruebas unitarias (20 nuevas en `ClienteAutenticacionApiTests` y `LoginViewModelTests`) y 15 de integración, con 7 pruebas dependientes de PostgreSQL omitidas por no configurar `RERUM_TEST_CONNECTION`. La validación interactiva de la ventana WPF contra la API y PostgreSQL reales queda pendiente para el entorno local con base configurada.
- **Commit:** `5ccdd09` — `feat(wpf): pantalla de login y cambio obligatorio`.
- **Falta por hacer el paso 1.3.8 sobre la gestión de sesión en WPF.**

#### 2026-12-06 — Paso 1.3.8: gestión de sesión en WPF

- **Paso:** 1.3.8 — verificación de sesión vigente, cierre controlado, manejo de `401` y estado de cuenta en `Rerum.Desktop`.
- **Qué se hizo:** se amplió `IClienteAutenticacionApi` / `ClienteAutenticacionApi` con `ObtenerSesionActualAsync` (`GET /auth/me`) y se creó `IGestorSesionCliente` / `GestorSesionCliente` para verificar vigencia de sesión contra el servidor, actualizar la identidad en `IAlmacenSesion`, limpiar el token en memoria ante respuestas `401` (`MotivoCierreSesion.ExpiradaORevocada`) y ejecutar `POST /auth/logout` en cierres manuales o al cerrar la ventana principal. Se implementó `MainWindowViewModel` (con badges de rol, `Presidente` y `Solo lectura`, aviso de solo lectura, hora de última verificación en zona `America/Guayaquil` y comandos `VerificarSesionCommand` / `CerrarSesionCommand`), se actualizó `MainWindow` con verificación periódica mediante `DispatcherTimer` y se integró en `App.xaml.cs` el ciclo de retorno automático a `LoginView` cuando la sesión cierra o expira. No se modificaron el esquema, los contratos compartidos ni `Program.cs`.
- **Verificación:** `dotnet build Rerum.sln --no-restore -m:1` compila los 8 proyectos con 0 advertencias y 0 errores; `dotnet format Rerum.sln --verify-no-changes --no-restore` pasa; `dotnet test Rerum.sln --no-build` aprueba 124 pruebas unitarias (9 nuevas en `ClienteAutenticacionApiTests` y `GestorSesionClienteTests`) y 15 de integración, con 7 pruebas dependientes de PostgreSQL omitidas por no configurar `RERUM_TEST_CONNECTION`. La validación interactiva de WPF contra la API y PostgreSQL reales queda pendiente para el entorno local con base configurada.
- **Commit:** `0fff78d` — `feat(wpf): gestion de sesion, cierre y reingreso`.
- **Falta por hacer el paso 1.3.9 sobre las pruebas de autenticación.**

#### 2026-12-06 — Paso 1.3.9: pruebas de autenticación

- **Paso:** 1.3.9 — matriz completa de pruebas unitarias, HTTP de extremo a extremo e integración para autenticación, sesión única y cambio obligatorio de contraseña.
- **Qué se hizo:** se ampliaron las pruebas unitarias en `ServicioAutenticacionTests`, `ServicioSesionesTests` y `LoginViewModelTests` (cierre de sesión vencida por duración absoluta antes de un nuevo login, verificación de que `AUDITORIA` no expone contraseñas ni tokens en claro, límite exacto previo a la expiración, `ProbarConexionAsync` y rechazo de campos vacíos en WPF). Se creó `AutenticacionFlujoApiTests` con pruebas HTTP completas contra el pipeline real (`AgregarAutenticacion`, `AgregarAutenticacionWeb`, `MiddlewarePasswordObligatoria` y `AutenticacionEndpoints`), cubriendo credenciales válidas/inválidas, respuesta genérica uniforme ante usuario inexistente/inactivo/clave errónea, bloqueo y desbloqueo por fuerza bruta (`423`), rechazo de segunda sesión (`409`), expiración por inactividad y absoluta, logout, revocación restringida a `r_admin` (`403` para `r_asistente`) y desbloqueo tras cambio obligatorio de contraseña (`403` -> `400` -> `204` -> `200`). Además, se agregó `FlujoAutenticacionCompletoContraPostgreSqlReal` (`[PruebaPostgresFact]`) en `AutenticacionApiTests` para ejecución contra PostgreSQL real cuando se configure `RERUM_TEST_CONNECTION`.
- **Verificación:** `dotnet build Rerum.sln` compila los 8 proyectos con 0 advertencias y 0 errores; `dotnet format Rerum.sln --verify-no-changes` pasa; `dotnet test Rerum.sln --no-build` aprueba 129 pruebas unitarias (5 nuevas) y 21 de integración (incluidas las 6 de `AutenticacionFlujoApiTests`), con 8 pruebas de PostgreSQL omitidas porque no está configurada `RERUM_TEST_CONNECTION`. Entre las omitidas está `FlujoAutenticacionCompletoContraPostgreSqlReal`. No se modificó el esquema, los contratos compartidos ni `Program.cs`.
- **Commit:** `423a2be` — `test(auth): matriz completa de pruebas de autenticacion`.
- **Falta por hacer el paso 1.3.10 sobre el cierre del módulo de autenticación.**

#### 2026-12-06 — Paso 1.3.10: cierre del módulo de autenticación

- **Paso:** 1.3.10 — revisión de seguridad, documentación de evidencia y cierre de autenticación.
- **Qué se hizo:** se revisó el flujo de autenticación y sesión única contra las secciones 13 y 15 de `docs/05_Seguridad_Y_Codificacion.md`, incluidos endpoints, políticas de contraseña, manejo de token, cambio obligatorio y evidencia de auditoría. Se registró el informe en `docs/seguridad/revision-autenticacion.md`. No se modificaron código, contratos compartidos, `Program.cs` ni esquema; no se ejecutaron migraciones.
- **Verificación:** `dotnet build Rerum.sln` correcto (8 proyectos, 0 advertencias y 0 errores); `dotnet test Rerum.sln` aprobó 129 unitarias y 21 de integración, con 8 pruebas PostgreSQL omitidas por no configurar `RERUM_TEST_CONNECTION`; `dotnet list package --vulnerable --include-transitive` no reportó paquetes vulnerables; `dotnet format Rerum.sln --verify-no-changes` terminó sin cambios. La revisión quedó **APROBADA CON OBSERVACIONES**: PostgreSQL real y prueba interactiva de WPF quedan pendientes de aceptación en un entorno configurado.
- **Commit:** `9307d51` — `docs(auth): cerrar modulo de autenticacion`.
- **Falta por hacer el paso 1.4 sobre autorización y aprobaciones.**

#### 2026-12-06 — Paso 1.4: autorización y aprobaciones

- **Paso:** 1.4 — autorización por rol y acción, bloqueo global de escritura de cuentas `SOLO_LECTURA`, política presidencial y servicio de aprobaciones.
- **Qué se hizo:** se agregaron políticas del servidor para Administrador, Asistente, escritura, aprobación, operaciones administrativas y cambio de hora límite por la cuenta presidencial. Se integró `MiddlewareSoloLectura` en `Program.cs`. `AprobacionesService` lista solicitudes pendientes y permite aprobar o rechazar compras, movimientos, préstamos y bajas; los endpoints exigen una cuenta Administrador activa con escritura. El rechazo requiere motivo. `IUnidadDeTrabajo` y `UnidadDeTrabajo` exponen un bloqueo transaccional por tipo e ID mediante `pg_advisory_xact_lock`; tras el bloqueo se reconsulta la solicitud, el dominio rechaza una ya resuelta y el interceptor registra el cambio y su auditoría dentro de la misma transacción. Se reutilizaron las abstracciones, entidades y DTOs existentes y se añadió `MotivoRechazoRequest`. Los agregados operacionales se crean desde los comandos propios de cada módulo, donde se aplican las validaciones de stock, disponibilidad y bajas. No se modificó el esquema ni se ejecutaron migraciones.
- **Verificación:** `dotnet build Rerum.sln` correcto (8 proyectos, 0 advertencias y 0 errores); `dotnet test Rerum.sln` aprobó 143 pruebas unitarias y 26 de integración. Las pruebas HTTP cubren acceso administrativo, rechazo del Asistente, modo solo lectura, excepciones de sesión, política presidencial y motivo obligatorio; las unitarias cubren aprobación, rechazo, motivo obligatorio, bloqueo del Asistente y no reaplicar una solicitud resuelta. Nueve pruebas PostgreSQL se omitieron por no estar configurada `RERUM_TEST_CONNECTION`; una es `ResolucionConcurrenteAplicaUnaSolaAprobacionYUnaSolaAuditoria`, por lo que la concurrencia real en PostgreSQL queda pendiente de ejecutar con una conexión de pruebas autorizada. `dotnet format Rerum.sln --verify-no-changes` y `git diff --check` pasan.
- **Commit:** `c046670` — `feat(authz): implementar autorización y aprobaciones`.
- **Falta por hacer el paso 1.5 sobre auditoría y manejo uniforme de errores.**

#### 2026-12-06 — Paso 2.1: usuarios y permisos

- **Paso:** 2.1 — administración de cuentas `r_admin` y `r_asistente`.
- **Qué se hizo:** se añadieron los casos de uso para listar con filtros por nombre, rol y estado; crear; consultar por ID; editar datos; activar/desactivar; asignar la cuenta presidencial; aplicar o quitar `SOLO_LECTURA` a asistentes y restablecer contraseña. La API expone `/usuarios` bajo la política de Administrador con escritura. Se valida la unicidad de cédula y username, el rol permitido, el último Administrador activo y que la designación presidencial permanezca en una sola cuenta activa. Las mutaciones usan una transacción y un bloqueo asesor global `pg_advisory_xact_lock`; se refrescan las cuentas ya cargadas por autenticación antes de evaluar reglas concurrentes. Al mover el presidente se libera primero la marca anterior y luego se asigna la nueva dentro de la misma transacción, para respetar el índice único parcial existente. Desactivar o restablecer contraseña revoca sesiones activas. La auditoría automática registra el cambio de cuenta, enmascara el hash y participa en la transacción. No se alteró el esquema ni se ejecutaron migraciones.
- **WPF:** se añadió `UsuariosView`, accesible solo a Administradores con escritura, con filtros, alta y edición modal, confirmación al activar/desactivar, modo solo lectura y restablecimiento con contraseña temporal. El cliente envía el token de sesión y no recibe de vuelta la contraseña temporal. Se reutiliza el nombre del usuario que ya se incluye en la sesión desde el Paso 1.3.7.
- **Pruebas:** `dotnet build Rerum.sln` correcto (0 advertencias, 0 errores); `dotnet test Rerum.sln` aprobó 156 pruebas unitarias y 29 de integración; 11 pruebas PostgreSQL se omitieron por no configurar `RERUM_TEST_CONNECTION`. Las nuevas pruebas PostgreSQL verifican auditoría/hash y que dos desactivaciones concurrentes no puedan desactivar ambos Administradores, pero no se ejecutaron. `dotnet format Rerum.sln --verify-no-changes` y `git diff --check` pasan. WPF compiló, sin prueba interactiva contra una API.
- **Decisiones y límites:** el restablecimiento requiere que el Administrador ingrese una contraseña temporal; se guarda únicamente su hash y se fuerza el cambio al iniciar sesión. Los endpoints no permiten cambiar el rol de una cuenta existente. La transferencia presidencial puede elegir automáticamente al primer Administrador activo al desactivar al presidente actual.
- **Commit:** `e274dad` — `feat(usuarios): CRUD y reglas de cuentas`; rama `feature/usuarios-permisos`.
- **Falta por hacer el paso 2.2 sobre catálogos, áreas y gestión de trabajadores.**

---

#### 2026-12-07 — Integración de autenticación y autorización

- Se combinó la implementación de Persona B con A.1 y A.2, conservando el perfil endurecido de contraseñas.
- Se reutilizan el cliente HTTPS, la configuración, los estilos, la navegación y el almacenamiento de sesión en memoria. Al cambiar el destino se cancelan las solicitudes y se invalida la sesión.
- La consulta periódica de sesión carece de renovación de actividad. La resolución de aprobaciones conserva su transacción por solicitud y los efectos de inventario siguen pendientes.
- **Pruebas propias:** 158 pruebas unitarias de solución y 38 de escritorio aprobadas. En una API temporal sin PostgreSQL se comprobó HTTP 200 en salud, 503 en disponibilidad y rechazo de autenticación HTTP. WPF abrió el login real y ofreció configurar el servidor antes de iniciar sesión. La suite de integración y el login completo por HTTPS quedan pendientes de una base autorizada y un certificado confiable.
- A.3 y la reconciliación de EF Core conservan su alcance. La regularización de main requiere un PR separado. Consulta la [guía HTTPS](seguridad/integracion-auth-https.md).

#### 2026-12-07 — Corrección de las pruebas de autenticación y autorización

- **Ejecución del desarrollador:** 232 casos con PostgreSQL. Pasaron 220, fallaron 12 y se omitieron 0 (16,4 s).
- **Diagnóstico:** 10 fallas TLS en el certificado sintético de Kestrel en Windows, una excepción exacta de salud faltante para `/health/ready` y una prueba de expiración que usaba el sondeo como actividad real.
- **Corrección:** carga de la clave de prueba mediante el proveedor de Windows y validación de huella y nombre en el cliente de pruebas. Excepción exacta de `/health/ready` con regresión para una subruta. El escenario de expiración prueba por separado sondeo sin renovación y actividad de negocio hasta el límite absoluto.
- **Verificación de Codex:** pasaron los 27 casos HTTP/HTTPS seleccionados que no requieren PostgreSQL autorizado, incluidos 10 de los 12 fallos originales. La repetición del flujo de autenticación y de la disponibilidad con PostgreSQL real queda pendiente de una conexión de pruebas autorizada. No se alteraron las migraciones ni se utilizó la base de trabajo.

#### 2026-12-07 — Validación local HTTPS y corrección del logout WPF

- **Desarrollador:** compilación y formato correctos, 196 pruebas unitarias y 37 de integración aprobadas, 233 en total y cero fallos antes de esta corrección. Validó WPF, API y PostgreSQL 17.9 por HTTPS con una base aislada y cuentas sintéticas.
- **Pruebas manuales del desarrollador:** rechazo de credenciales incorrectas, acceso como administrador, asistente y asistente en solo lectura, navegación por rol, cambio obligatorio de contraseña con acceso posterior al dashboard, sesión única e invalidación al cambiar el servidor con regreso al login y mensaje. Confirmó que podía autenticarse de nuevo tras el logout, aunque el botón cerraba la aplicación y obligaba a reiniciarla.
- **Corrección de Persona A con Codex:** el logout y el sondeo conservan el contexto del dispatcher para notificar al shell. El cambio de destino ya notificaba desde ese contexto. Se cancela el sondeo al finalizar la sesión o cerrar el shell, se descartan respuestas de sesiones anteriores y se reutiliza el regreso al login existente. Si la API no confirma el logout se informa de ello en el login.
- **Certificado y transporte:** el desarrollador confirmó HTTPS en `localhost:7246` y `127.0.0.1:7246`. Codex verificó ambos destinos en los SAN del certificado. Con la API en escucha exclusivamente HTTPS, HTTP resultó inaccesible en la prueba manual. La [guía HTTPS](seguridad/integracion-auth-https.md) recoge los detalles y las pruebas de rechazo.
- **Verificación de Codex tras la corrección:** compilación sin advertencias ni errores, 163 pruebas en `Rerum.UnitTests`, 39 en `Rerum.Desktop.Tests` y 21 HTTP/HTTPS sin base de datos (incluidos ambos rechazos TLS). Pasaron las 223 ejecutadas. La conexión de pruebas PostgreSQL no estaba disponible en esta sesión.
- **Pendiente de aceptación:** repetir el logout en WPF con la API aislada, verificar el cierre intencional y repetir la suite con PostgreSQL autorizado para la revisión del PR. Continúan pendientes las pruebas entre equipos, la gestión de certificados LAN, el descubrimiento LAN y la reconciliación de EF Core.

#### 2026-12-07 — Cierre remoto previo al cambio de servidor

| Orden | Paso | Qué sigue | Estado |
|---|---|---|---|
| 1 | 0.1 | Crear `Rerum.sln` y los proyectos `src/` y `tests/`. | Completado (`d62292f`). |
| 2 | 0.2 | Crear `.gitignore`, `.editorconfig`, `Directory.Build.props` y `README.md`. | Completado (`533b6d2`). |
| 3 | 0.3 | Regularizar el script de base de datos y probarlo desde cero. | Completado (`7efb198`). |
| 4 | 0.4 | Configurar la API, logging, health check y carpetas. | Completado (`36f97ec`). |
| 5 | 0.5 | Cargar catálogos, áreas, administrador inicial y 369 productos. | Completado (`8e27c05`). |
| 6 | 1.1 | Dominio, contratos y reglas. | Completado (`b979a6f`). |
| 7 | 1.2 | Persistencia con EF Core y migraciones. | Completado (`9a3e167`). |
| 8 | 1.3.2 | Generación y verificación de contraseñas. | Completado (`7a3d5e7`). |
| 9 | 1.3.3 | Login y sesión única. | Completado (`fddc4c5`). |
| 10 | 1.3.4 | Validación de tokens. | Completado (`1016c59`). |
| 11 | 1.3.5 | Logout, expiración y revocación. | Completado (`d769a10`). |
| 12 | 1.3.6 | Cambio obligatorio de contraseña. | Completado (`112b14e`). |
| 13 | 1.3.7 | Pantalla de login WPF. | Completado (`5ccdd09`). |
| 14 | 1.3.8 | Gestión de sesión WPF. | Completado (`0fff78d`). |
| 15 | 1.3.9 | Pruebas de autenticación. | Completado (`423a2be`). |
| 16 | 1.3.10 | Cierre de autenticación. | Completado, revisión aprobada con observaciones. |
| 17 | 1.4 | Autorización y aprobaciones. | Implementado; validación PostgreSQL concurrente incluida en la suite aprobada en esta sesión. |
| 18 | 1.5 | Auditoría y manejo de errores. | Pendiente. |
| 19 | 2.1 | Usuarios. | Implementado; pruebas PostgreSQL de auditoría y concurrencia incluidas en la suite aprobada en esta sesión. |
| 20 | 2.2 | Catálogos, áreas y trabajadores. | Parte B (trabajadores) implementada y validada; queda aceptación manual WPF y el alcance de catálogos/áreas de A. |
| 21 | 2.3 | Productos y códigos de barras. | Pendiente de Persona A; dependencia de préstamos, bajas e importación. |
| 22 | 2.4 | Proveedores. | Pendiente de Persona A; dependencia de compras. |
| 23 | 2.5 | Compras. | Pendiente de Persona A; necesario para integrar aprobación y validar efectos sobre inventario. |
| 24 | 2.6 | Inventario y movimientos. | Pendiente de Persona A; necesario para validar en conjunto los efectos de aprobaciones y concurrencia de stock. |
| 25 | 2.7 | Préstamos y devoluciones. | Backend B y vista WPF conectada al contexto seguro del shell actual en la rama; aceptación manual final pendiente con API, trabajador activo y carpeta UNC. |
| 26 | 2.8 | Bajas. | Backend B en la rama (`8f16c1f`); requiere validar con productos, movimientos, compras, préstamos y auditoría integrados. |
| 27 | 2.9 | Importación desde Excel. | Backend B en la rama (`b3d7a34`); faltan pruebas funcionales API y validación con el archivo acordado. |
| 28 | 2.10 | Alertas. | Pendiente de Persona A. |
| 29 | 2.11 | Respaldos y restauración. | Backend B en la rama (`a13d84f`); falta ejecución real de herramientas y restauración en base aislada autorizada. |

#### 2026-12-07 — Revisión de actualización remota e integridad de la integración

- **Qué se hizo:** se sincronizó previamente `feature/usuarios-permisos` con GitHub hasta `4893eae`. Se confirmó que contiene los commits para trabajadores (parte B de 2.2), préstamos (2.7), bajas (2.8), importación (2.9) y respaldos (2.11), además de 2.1. No se encontró una implementación de vistas de esos módulos de Persona B; la interfaz WPF corresponde a Persona A.
- **Correcciones locales pendientes de validar:** se eliminó la ventana duplicada y el texto/separador suelto del XAML restaurando la versión válida de la integración previa; se reconstruyó su code-behind válido. Se alinearon cuatro llamadas al bloqueo transaccional actual `BloquearOperacionAsync` y el doble de prueba unitario, y se agregó el `using` de la excepción de sesión al proyecto Infrastructure. No se modificó `Program.cs`, contratos ni esquema.
- **Verificación de merge:** el XAML y code-behind contenían texto conflictivo y el código de backend usaba una abstracción eliminada; por eso el build previo fallaba. La rama remota `develop` es ancestro de HEAD, así que no hay commits de `develop` que deban incorporarse a esta rama ahora. Integrar esta rama en `develop` sería un avance de rama y exige autorización explícita según `AGENTS.md`; además debe coordinarse con A porque esta rama contiene cambios WPF compartidos.
- **Verificación actual:** los proyectos `Rerum.Application` y `Rerum.Domain` compilaron con `--no-restore`, cero advertencias y cero errores. La solución y `Rerum.Infrastructure` no pudieron completar Restore/Build en esta sesión: el SDK informó error en el destino Restore sin errores detallados; `dotnet --info` mostró acceso denegado al Service Control Manager al consultar workloads. La ejecución de pruebas unitarias no terminó de producir resultados. PostgreSQL no se conectó ni se ejecutaron migraciones.
- **Estado:** los pasos listados arriba tienen código, pero no se consideran cerrados hasta compilar toda la solución, pasar formato y pruebas, agregar pruebas funcionales HTTP para los flujos B que aún no las tienen y validar la restauración con herramientas/base autorizadas. No avanzar a indicadores mientras estos módulos y las dependencias de A no estén validadas.
- **Falta por hacer el paso 2.3 sobre productos y códigos de barras (Persona A); para Persona B, el siguiente trabajo independiente es completar la validación funcional del backend de trabajadores y preparar pruebas de API para 2.7, 2.8, 2.9 y 2.11, coordinando dependencias con A.**

#### 2026-12-07 — Integración actual y revisión manual de préstamos y trabajadores

- Se incorporó `origin/develop` a `feature/usuarios-permisos`, conservando el shell reciente de Persona A (auditoría, usuarios y consultas) y conectando `PrestamosView` mediante `ContextoModulo` y `ClienteModuloApi`, que valida HTTPS e identidad del servidor.
- Se corrigió `TrabajadorDialog.xaml`: usaba los recursos inexistentes `BrushFondo`, `TituloPantalla` y `EtiquetaCampo`; ahora usa los recursos definidos `Fondo`, `TituloPagina` y `TextoAuxiliar`.
- Resultado manual comunicado por la administración: aprobar/rechazar responde correctamente; la regla de vencimiento a las 17:30 del día siguiente al registrar después de las 17:30 funciona; se pudo registrar el documento por ruta; el cierre de ventana solicita cerrar sesión y permite iniciar otra sesión. No se pudo completar una solicitud de préstamo porque todavía no había un trabajador activo.
- Pendiente para una próxima sesión manual con una sola persona: crear y editar un trabajador activo con el diálogo corregido; probar préstamo completo seleccionando ese trabajador; verificar aprobación y rechazo por rol, devolución y filtros; revisar abrir/verificar/actualizar documento en la carpeta UNC compartida.
- Verificación automatizada de esta sesión: `dotnet build Rerum.sln --no-restore -m:1 -p:MSBuildEnableWorkloadResolver=false` (8 proyectos, 0 advertencias y errores); `dotnet format Rerum.sln --verify-no-changes --no-restore` (correcto); `dotnet test Rerum.sln --no-build` (258 unitarias, 49 Desktop y 46 integración aprobadas; 19 pruebas PostgreSQL omitidas porque no se configuró `RERUM_TEST_CONNECTION`). No se conectó ni alteró la base `Rerum`, y no se ejecutaron migraciones.
- El usuario autorizó integrar los módulos actuales y dejar la aceptación manual restante pendiente. El delta de préstamos y la corrección XAML están publicados en `feature/usuarios-permisos`, commit `6f43200`; PR #10 está abierto hacia `develop`. La aceptación manual sigue pendiente para una sesión con trabajador activo.
- **Falta por hacer el paso 2.8 sobre bajas. El cambio 2.7 está en el PR #10, pendiente de revisión y merge a `develop`; las pruebas manuales WPF indicadas arriba quedan pendientes y se retomarán en una sesión conjunta.**

**Siguiente acción concreta:** revisión y merge del PR #10 a `develop`. El siguiente módulo de Persona B es el paso 2.8 sobre bajas. Las pruebas manuales de trabajadores y préstamos quedan pendientes para una sesión conjunta con datos operativos.

#### 2026-12-07 — Paso 2.2, parte B: trabajadores

- **Qué se hizo:** se completó la vista WPF de trabajadores sobre el shell y recursos visuales de A. Incluye búsqueda por nombre/identificación, filtros por área y estado, selección de área, alta, edición y activación/desactivación con confirmación. El cliente usa la sesión en memoria y el token Bearer. Solo Administrador activo con escritura ve habilitadas las mutaciones; la API conserva la autorización definitiva. La vista carga sus datos al abrirse, no al iniciar el shell.
- **Backend y corrección de integración:** se reutilizaron los endpoints, contratos y reglas de Persona B existentes. Se reparó el code-behind/XAML mezclado del merge y se alinearon las operaciones de bloqueo con `BloquearOperacionAsync` para que toda la solución vuelva a compilar. No se cambiaron contratos ni `Program.cs`.
- **Verificación:** `dotnet build Rerum.sln --no-restore -m:1 -p:MSBuildEnableWorkloadResolver=false` compiló los 9 proyectos sin advertencias ni errores. `dotnet format Rerum.sln --verify-no-changes --no-restore` pasó. `dotnet test Rerum.sln --no-build --no-restore -m:1 -p:MSBuildEnableWorkloadResolver=false` con PostgreSQL 19 en 5433 aprobó 258 unitarias, 53 de integración y 41 de escritorio; 352 aprobadas, 0 fallidas y 0 omitidas. La prueba API de administración de trabajadores y la prueba PostgreSQL de persistencia/unicidad también pasaron. El fixture creó una base temporal aleatoria, aplicó su esquema de prueba y la eliminó; no tocó la base de trabajo ni dejó cambios de esquema.
- **Límite de aceptación:** no se hizo recorrido manual de la vista WPF contra una API viva. La vista compiló y sus flujos de API/permisos y persistencia se probaron automatizadamente.
- **Commit:** `e371522` — `feat(trabajadores): completar gestion WPF y validacion 2.2`; publicado en `origin/feature/usuarios-permisos`.
- **Falta por hacer el paso 2.2 sobre catálogos y gestión de áreas de Persona A; el siguiente módulo de Persona B es el paso 2.7 sobre préstamos y devoluciones, condicionado a productos, compras y movimientos.**
### Continuación del registro de integración
- **Desarrollador:** validó login HTTPS, logout con regreso al acceso y nuevo login sin reiniciar, cierre con **X** y regreso al acceso al cambiar el destino. En la base aislada observó que un cambio a un puerto sin API dejaba la sesión anterior `ACTIVA` y bloqueaba un nuevo login al restaurar el destino original.
- **Corrección:** el diálogo solicita confirmación, avisa si la última comprobación del destino falló y reutiliza el logout del shell contra el origen anterior. Una vez resuelto ese intento se elimina la sesión local, se cancelan las operaciones anteriores, se guarda el destino y se vuelve al acceso. Si el cierre no se confirma, se informa al usuario y la sesión remota conserva las reglas vigentes de expiración y revocación.
- **Verificación de Codex:** compilación sin advertencias ni errores. Pasaron 163 pruebas unitarias, 41 de escritorio y 21 HTTP/HTTPS sin PostgreSQL. Las dos regresiones de escritorio verifican el orden y origen del logout, la ausencia de llamadas duplicadas, la prueba sin guardar, la cancelación, el guardado del mismo destino y la restauración con origen disponible o sin confirmación de cierre. La API volvió a pasar los casos de sesión única, nuevo login tras logout y recuperación por expiración absoluta o por inactividad.
- **Pendiente de aceptación:** repetir el cambio de destino en WPF con la base aislada y comprobar la sesión persistida con origen disponible e inaccesible. Ejecutar la suite con conexión PostgreSQL autorizada. Consulta la [guía HTTPS](seguridad/integracion-auth-https.md#cierre-remoto-al-cambiar-de-servidor).

#### 2026-12-07 — Aceptación de la integración de autenticación y autorización

- **Desarrollador:** compilación correcta en 16,2 s. La suite completa con PostgreSQL aislado terminó en 14,4 s con 243 pruebas aprobadas, 0 fallidas y 0 omitidas.
- **Aceptación manual del desarrollador:** login HTTPS, PostgreSQL aislado, rechazo de credenciales incorrectas, roles, permisos, solo lectura, cambio obligatorio y sesión única. Validó logout y nuevo login sin reiniciar WPF, cierre con **X** y acceso posterior, cancelación sin perder sesión, guardado del mismo destino, cambio con logout en el origen y nuevo acceso al restaurarlo. Con la API anterior apagada, el cierre remoto quedó sin confirmación y la recuperación inmediata requirió revocación en la base aislada. Siguen vigentes la expiración y la revocación administrativa.
- **Codex:** en la revisión de las correcciones ejecutó 163 pruebas unitarias, 41 WPF y 21 HTTP/HTTPS sin PostgreSQL. Confirmó el rechazo TLS de una cadena no confiable y detectó el nombre incorrecto con el certificado sintético. Verificó también los SAN de `localhost` y `127.0.0.1` en el certificado de desarrollo.
- **Estado:** 1.3.3–1.3.10 implementados e integrados en `fix/integracion-seguridad`. Infraestructura de 1.4 implementada y validada en la rama temporal. Los efectos de las aprobaciones pertenecen a los módulos funcionales.
- **Pendientes:** A.3, aplicación de la política presidencial al cambio real de hora límite, efectos de aprobaciones en inventario y préstamos, revocación administrativa desde gestión de usuarios, HTTPS entre equipos, distribución y renovación de certificados LAN, descubrimiento LAN, reconciliación de EF Core y validaciones manuales sin evidencia directa. La integración en `develop` queda sujeta al PR.

#### 2026-12-07 — Bloque A.3, auditoría y errores

- **Base comprobada en Git:** PR #5 integrado en `develop` en `a7bb19f` y PR #6 de regularización integrado en `main` en `568fca2`, que desciende de `a7bb19f`. Las 243 pruebas con PostgreSQL corresponden a la aceptación previa del desarrollador.
- **Implementación:** interceptor con inserción de altas después de resolver el identificador dentro de la misma transacción, consulta con política de administrador y detalle minimizado, vista WPF en la ruta existente y contrato uniforme de errores con correlación. Véase [Auditoría y errores](Auditoria_Y_Errores.md) para el contrato y las instrucciones de validación.
- **Verificación de Codex:** compilación sin advertencias ni errores; 163 pruebas unitarias, 42 pruebas WPF y 25 pruebas HTTP/HTTPS sin PostgreSQL aprobadas. Incluyen autorización y validación de la consulta, rechazo de mutaciones, compatibilidad de autenticación y correlación de respuesta y registro.
- **Pendientes:** ejecutar las pruebas con PostgreSQL temporal autorizado, validar la pantalla con la API y la base manual aislada y aprobar el ajuste de permisos SQL de auditoría. Paso 2.1 conserva su rama independiente.

#### 2026-12-07 — Ajustes de usabilidad de A.3

- **Desarrollador:** comprobó con WPF, HTTPS y PostgreSQL aislado la consulta real, filtros, paginación, detalle redactado, navegación por rol y logout. Detectó etiquetas negras en tema oscuro y diferencias al buscar `Login` y `LOGIN`.
- **Correcciones:** etiquetas temáticas compartidas y color heredado en textos de controles, calendarios de día completo con límites UTC, filtros exactos sin distinción de mayúsculas en la API y limpieza de filtros y detalle al comenzar una nueva búsqueda. La vista distingue actor, sistema, solicitud sin actor y cuenta afectada. El detalle muestra campos por línea y diferencia ausencia, nulo y dato protegido.
- **Codex:** compilación sin advertencias ni errores. Pasaron 163 pruebas unitarias, 46 WPF y 25 HTTP/HTTPS sin PostgreSQL. La regresión visual automatizada verificó el cambio de pincel de una etiqueta existente de claro a oscuro y de vuelta a claro. No estaba configurada `RERUM_TEST_CONNECTION`.
- **Pendientes identificados en esa revisión:** repetir la verificación visual en la base manual, ejecutar las regresiones PostgreSQL con conexión autorizada y definir los [privilegios de instalación](Auditoria_Y_Errores.md#privilegios-postgresql-de-auditoría).

#### 2026-12-07 — Cierre técnico de A.3

- **Desarrollador:** 254 pruebas aprobadas con PostgreSQL autorizado, cero fallidas y cero omitidas en 27,7 s. Compilación correcta en 30,8 s. Validó contraste, días completos, horas locales, filtros, paginación, detalle redactado y el registro `LOGIN_FALLIDO` con actor sin autenticación y cuenta afectada por separado.
- **Corrección:** el shell instancia AuditoriaView exclusivamente en la ruta autorizada. Cambiar de módulo cancela la consulta e invalida su resultado, y el cierre de sesión vacía el estado y libera la suscripción. El caso 403 del asistente sigue cubierto por la API.
- **Instalación:** `03_roles.sql` y el nuevo procedimiento de actualización comparten el núcleo de restricciones y verificación de auditoría. Los datos, el esquema y los permisos instalados quedan sin cambios hasta una ejecución expresamente autorizada.
- **Codex:** compilación sin advertencias ni errores. Pasaron 163 pruebas unitarias, 47 WPF y 25 HTTP/HTTPS. Las pruebas de navegación comprobaron el contenido real del shell y la API devolvió 403 a un asistente autenticado. La prueba nueva de privilegios se compiló y quedó pendiente porque `RERUM_TEST_CONNECTION` no estaba configurada.

#### 2026-12-07 — Aceptación local del Bloque A.3

- **Desarrollador:** 256 pruebas aprobadas, 0 fallidas y 0 omitidas en 20,7 s. Compilación correcta en 21,6 s. Validó la navegación corregida de WPF, la consulta de auditoría, los filtros, la paginación, los temas y la autorización.
- **Estado:** A.3 validado localmente en `feature/auditoria-errores` y pendiente de integración a `develop`. La revisión estática confirmó la compatibilidad de los scripts de privilegios con el alcance previsto. Sigue pendiente su aplicación a instalaciones existentes mediante un procedimiento autorizado.

---

## 4. Próximos pasos

### 2026-12-06 — Paso 1.3.1: integración de persistencia con la API

- **Estado:** validado y aprobado por el desarrollador.
- **Cambios:** la API registra `AgregarPersistencia` cuando se configura `ConnectionStrings:Rerum`. La unidad de trabajo comparte el contexto por alcance. El contexto de auditoría conserva el actor sin asignar hasta que exista identidad autenticada. `/health` comprueba el proceso y `/health/ready` comprueba PostgreSQL.
- **Verificación ejecutada por el agente durante la implementación:** compilaron los ocho proyectos con cero advertencias y errores en una ruta separada porque una instancia existente bloqueaba el directorio habitual. Pasaron las 29 pruebas unitarias. Con un servidor local temporal se comprobó HTTP 200 para `/health` y 503 para `/health/ready`, tanto sin conexión configurada como con un puerto inaccesible. El JSON se limitó al estado, las comprobaciones y la duración.
- **Verificación ejecutada por el desarrollador:** compilación correcta y 38 pruebas aprobadas, 0 fallidas y 0 omitidas. `GET /health` devolvió HTTP 200, estado `ok` y 0.7 ms. `GET /health/ready` devolvió HTTP 200, estado `ok`, PostgreSQL `Healthy` y 918.4 ms. Se confirmó la conexión a `rerum` como `rerum_app`. El desarrollador retiró `RERUM_TEST_CONNECTION` al terminar las pruebas.
- **Pendiente independiente:** reconciliar el historial de migraciones de EF Core, previa autorización.
- **Commit:** pendiente de autorización. El paso 1.3.2 queda sujeto a aprobación.

### Paso 1.3.1.A — Planificación técnica de instalación, conectividad y recuperación

- **Estado:** planificación documentada, pendiente de aprobación. La validación del paso 1.3.1 se conserva con 38 pruebas aprobadas y conexión satisfactoria a PostgreSQL reportadas por el desarrollador.
- **Resultado:** se registraron los criterios de instalación, conectividad y recuperación en el plan y las instrucciones permanentes en `AGENTS.md`.
- **Pendientes de implementación y validación:** descubrimiento automático en LAN, alternativa manual, recuperación ante cambios de IP y validación de identidad antes de enviar credenciales. La elección del mecanismo y la recuperación de confianza en un equipo de reemplazo quedan pendientes de diseño.
- **Recuperación:** los procedimientos deberán cubrir reinstalación de clientes, migración del servidor y verificación de restauración de datos y archivos. La reconciliación del historial de EF Core sigue pendiente de aprobación independiente.

| Fase | Secuencia |
|---|---|
| 0 | Preparación completada (0.1 a 0.5). |
| 1 | 1.1 Dominio, 1.2 Persistencia y 1.2.1 Consolidación completados. 1.3.1 Integración de persistencia validada. 1.3.1.A Planificación documentada, pendiente de aprobación. 1.3.3 a 1.3.10 e infraestructura de 1.4 integrados en develop (PR #5) y promovidos a main (PR #6). Siguen pendientes los efectos funcionales de aprobaciones. 1.5 validado localmente en feature/auditoria-errores, pendiente de integración a develop y de aplicación autorizada de los privilegios SQL en instalaciones existentes. |
| 2 | 2.1 Usuarios, 2.2 Catálogos, áreas y trabajadores, 2.3 Productos y códigos de barras, 2.4 Proveedores, 2.5 Compras, 2.6 Inventario y movimientos, 2.7 Préstamos y devoluciones, 2.8 Bajas, 2.9 Importación desde Excel, 2.10 Alertas, 2.11 Respaldos y restauración. |
| 3 | Dashboard, indicadores de consumo, compras e inventario, y exportación a Excel. |
| 4 | Integración y aceptación. |
| 5 | Instaladores, manuales y entrega. |

### Reorganización del desarrollo paralelo

- **Persona A:** puede iniciar el diseño visual común de WPF y el análisis del paso 1.5, auditoría y manejo de errores.
- **Persona B:** implementó el paso 1.3.2. Tras la aprobación de la integración, la siguiente actividad es el paso 1.3.3, login y sesión única.
- **Compartido:** acordar los contratos transversales, aislar los entornos y coordinar el orden de cambios compartidos según el plan. Esta actualización documental queda a la espera de aprobación antes de iniciar implementación.

La reconciliación del historial de EF Core requiere autorización independiente.

### 2026-12-06 — Persona A, bloque A.1: base visual WPF

- **Resultado:** sistema de diseño reutilizable, shell con navegación y temas, dashboard sin datos ficticios y recursos de acceso para Persona B. El arranque normal muestra acceso pendiente. La previsualización requiere una compilación Debug y un argumento explícito.
- **Verificación:** solución compilada con cero errores y advertencias, cliente Release compilado, formato verificado y 71 pruebas unitarias aprobadas. Sin conexión autorizada para las pruebas de integración de esta ejecución.
- **Verificación WPF de Codex:** se abrieron Debug normal, Debug con previsualización y Release con el argumento de previsualización. Se comprobó navegación a Configuración, cambio de tema, contracción y desplazamiento del menú. Se inspeccionaron capturas de la ventana a 1366 × 768 en claro y 1920 × 1080 en oscuro.
- **Validación del desarrollador:** comprobó ambos temas, logotipos, navegación, menú contraíble, redimensionamiento, legibilidad, teclado y funcionamiento sin Internet. A.1 aprobado.
- **Ajustes de cierre:** barra superior alineada, desplazamiento fino según tema y distribución adaptable de indicadores y acciones. Se compiló la solución con cero errores y advertencias y se comprobó en WPF la navegación y el cambio de tema y menú.
- **Pendientes funcionales:** el login, permisos, perfil y casos de uso de los módulos conservan su asignación y estado previos.
- **Documentación:** [base visual y guía de reutilización](Base_Visual_WPF.md). El prototipo original queda fuera del cambio propuesto. Se copiaron únicamente sus logotipos PNG como activos del cliente.

### 2026-12-06 — Persona A, bloque A.2: cliente HTTP y conexión

- **A.1:** implementado, validado y aprobado. Se conserva el commit `a249e71`, independiente de A.2.
- **Estado:** implementado, validado localmente y aprobado.
- **Resultado:** cliente HTTP común con JSON, control de errores y plazos, cancelación y configuración local sin secretos. El diálogo está disponible antes del login y el indicador refleja la última comprobación del destino guardado.
- **Seguridad:** HTTPS valida el certificado mediante Windows. HTTP se limita en Debug a los dos controles de salud. El cliente no sigue redirecciones ni reintenta escrituras.
- **Verificación directa de Codex durante la implementación:** solución compilada con cero errores y advertencias y formato verificado. Pasaron 71 pruebas unitarias existentes y 38 del cliente en Debug. Las 38 del cliente también pasaron en Release. En WPF se abrió el diálogo antes del login y se consultó una API temporal sin conexión de base configurada. La API devolvió HTTP 200 en `/health` y HTTP 503 en `/health/ready`. Se mostró el estado de PostgreSQL no disponible sin guardar el destino.
- **Validación manual del desarrollador (HTTP exclusivamente en Debug):** conexión real WPF–API–PostgreSQL, guardado y persistencia tras reinicio, tiempo de espera cuando el servidor no estaba disponible y recuperación mediante **Volver a comprobar**. Comprobó ambos órdenes de arranque, una configuración incorrecta, que cerrar sin guardar conserva el destino válido y que la interfaz actualiza el estado de conexión.
- **Suite completa del desarrollador:** 118 de 118 correctas, 0 fallidas y 0 omitidas (12,5 s). Compilación correcta (14,2 s).
- **Pendientes independientes:** HTTPS en condiciones reales con certificados confiables y no confiables, distribución y renovación de certificados, invalidación de sesión al cambiar de servidor, descubrimiento LAN automático, pruebas entre computadores, reconciliación del historial de EF Core e integración de la autenticación real.
- **Documentación:** [configuración y consumo del cliente HTTP](Conexion_Cliente_WPF.md).

### Pendientes técnicos

| Pendiente | Acción futura |
|---|---|
| Historial EF Core | Comparar el esquema instalado mediante SQL y consultar el historial con el procedimiento de la guía de desarrollo. |
| Registro de persistencia | Validado en el paso 1.3.1 con `rerum_app`. |
| Concurrencia | Verificar saldos, préstamos simultáneos y efectos de aprobación dentro de transacciones con control de concurrencia. |
| Auditoría e identidad | Obtener el actor desde la sesión autenticada. Probar atomicidad entre la operación auditada y el guardado posterior que completa identificadores. |
| Formato de errores | Alinear `ProblemDetails` con `RespuestaError` antes de consumir errores en WPF. |
| Alta por compra | Coordinar el alta del producto y la compra en una transacción. El detalle referencia el código mediante FK. |
| Baja física | Verificar el límite aprobado de 48 horas y las relaciones restrictivas, incluido el detalle de compra. Preservar el historial. |
| Transporte LAN | Confirmar HTTPS y configuración de certificado para el despliegue con cuentas reales. |

### Pendientes funcionales por confirmar

| Pendiente | Decisión requerida |
|---|---|
| Documentos de compras | El plan los menciona. El esquema solo admite movimientos y préstamos. Confirmar la asociación requerida. |
| Trabajador en reposiciones | El contrato y el esquema lo exigen en movimientos. Confirmar cómo se asigna para reposición. |

### Avance actual — Paso 2.7, sin cierre todavía

- Se agregó la vista WPF de préstamos y devoluciones al shell de A: filtros de estado, trabajador, código, fecha y categoría/área; selección de trabajador activo; modal de alta con varios códigos escaneables; aprobación/rechazo, modal de devolución, configuración de hora solo para presidente y operaciones de documentos por ruta relativa.
- El backend, contratos y endpoints del flujo ya estaban en la rama. Se revisaron las reglas de activo disponible, préstamo duplicado, aprobaciones, fecha límite, devolución y rutas seguras; no se alteraron contratos, `Program.cs`, DI ni esquema.
- Se agregaron pruebas del cliente HTTP WPF para autenticación/filtros y serialización de alta.
- Verificación de esta sesión: `dotnet build Rerum.sln --no-restore -m:1 -p:MSBuildEnableWorkloadResolver=false` compila los 9 proyectos con 0 advertencias/errores; `dotnet format Rerum.sln --verify-no-changes --no-restore` no detecta cambios; `dotnet test Rerum.sln --no-build` pasa 258 unitarias, 53 de integración y 43 de Desktop (354 total, 0 fallidas, 0 omitidas). Las pruebas de integración usaron el fixture autorizado que crea y elimina bases temporales en PostgreSQL del puerto 5433.
- La prueba de archivos solicita la raíz UNC del servidor, restringe la selección/resolución a esa carpeta y abre únicamente extensiones permitidas; el servidor vuelve a validar la ruta. La raíz UNC de producción todavía debe definirse.
- **Decisión confirmada por la administración:** si el préstamo se registra después de las 17:30, su vencimiento es a las 17:30 del día siguiente; coincide con la implementación y las pruebas unitarias existentes.
- **Pendiente para cerrar:** aceptación manual de la pantalla conectada a una API con datos operativos y recurso UNC. Hasta esa prueba, no se declara completa la aceptación WPF ni se hace commit/push del paso.

---

## 5. Reglas de registro

1. Se registra un paso solo cuando compila, pasa sus pruebas y tiene commit local.
2. Cada entrada debe decir qué se hizo y qué falta.
3. La frase de cierre debe seguir el formato: **“falta por hacer el paso X sobre …”**.
4. Si un paso se bloquea, se registra el bloqueo y la decisión necesaria.
5. No se borran entradas anteriores; se agrega una nueva con la corrección.
6. No se hace push ni merge hasta que un módulo completo esté terminado y probado.
7. Registrar la rama y el commit cuando exista. Commit, push y merge requieren autorización.

---

## 6. Historial de commits locales

| Commit | Mensaje | Estado |
|---|---|---|
| `e874ea3` | `docs(db): incorporar script con tabla DOCUMENTO_MOV` | Local |
| `6255163` | `docs: contexto, alcance y arquitectura` | Local |
| `ccfde22` | `docs: plan de implementacion por fases` | Local |
| `47cb11f` | `docs: guia de instalacion y desarrollo` | Local |
| `22bf0a9` | `docs: seguridad, codificacion y estandarizacion` | Local |
| `f5c6ece` | `docs: guia de progreso` | Local |
| `667935d` | `docs: actualizar decisiones de la administracion` | Local |
| `d62292f` | `chore(sln): crear estructura base de proyectos` | Local |
| `533b6d2` | `chore: configurar estilo, nulabilidad y advertencias` | Local |
| `e1f2474` | `docs: registrar pasos 0.1 y 0.2` | Local |
| `7efb198` | `feat(db): regularizar esquema, semilla y roles` | Local |
| `36f97ec` | `chore(api): configuracion base, logging y health check` | Local |
| `8e27c05` | `db(seed): catalogos, areas, productos y usuarios iniciales` | Local |
| `b979a6f` | `feat(domain): entidades, enums y reglas base` | Local |
| `9a3e167` | `feat(infra): DbContext, mapeos y repositorios` | Local |

La lista anterior es histórica. La rama verificada para el paso 1.2.1 es `feature/base-transversal`.

---

## 7. Bloqueos actuales

| Bloqueo | Impacto | Qué se necesita |
|---|---|---|
| Cuenta del presidente sin definir | Existe `presidente.inicial` provisional; falta la cuenta real. | Definir el usuario real y marcarlo con `ES_PRESIDENTE`. |
| Carpeta compartida de documentos sin definir | No se pueden probar las rutas. | Definir la ruta UNC y permisos de lectura. |
| Credenciales de PostgreSQL | No se puede conectar la API. | Definir usuario/clave local y del servidor. |
| Nombres reales de usuarios | No se pueden cargar cuentas definitivas. | Datos de la administración. |
| Logo definitivo | No se puede cerrar la interfaz. | SVG/PNG transparente. |

## 8. Integración consolidada de los módulos de Persona B

A.3 está integrado en `origin/develop` mediante el PR #8. Las 256 pruebas corresponden a la validación previa del desarrollador. La incorporación de Persona B en `fix/integracion-modulos-b` permanece pendiente de commit y de aceptación manual. Los estados históricos del plan deben leerse junto con la matriz de integración y sus límites. [Integración de los módulos de Persona B](Integracion_Modulos_B.md)

### Consolidación temporal para el desarrollo de Persona A

- Git actualizado. Se conserva el merge pendiente de `98d5aa7` sobre `4f68976`. La rama remota de Persona B sigue en la referencia incorporada.
- Codex volvió a compilar con 0 advertencias y 0 errores y verificó el formato. Pasaron 338 pruebas seleccionadas, distribuidas en 258 unitarias, 47 WPF y 33 de HTTP/HTTPS y lector Excel. La suite PostgreSQL quedó pendiente por falta de una conexión de pruebas autorizada.
- La validación manual de Persona A reportó el alta de usuario sin persistencia, el cierre de WPF al crear un trabajador y la sesión activa después del cierre. Confirmó permisos insuficientes en la base aislada. La causa del cierre sigue pendiente.
- La depuración integral de Persona B queda diferida. La primera entrega de Persona A será catálogos y áreas de inventario del paso 2.2, después de autorizar el cierre del merge temporal. A.4 sigue sin iniciarse. [Deuda técnica y validación final](Deuda_Tecnica_Y_Validacion_Final.md)


### A.4.1 — Catálogos y áreas de inventario

- Implementación en `feature/catalogos-productos`, desde `507627c`. API y WPF incorporan consulta paginada, búsqueda, alta y edición de categorías/áreas, medidas y tallas, con autorización y auditoría. Los identificadores, códigos de productos y relaciones se conservan al editar.
- Codex verificó compilación con 0 advertencias y 0 errores, formato y 340 pruebas seleccionadas aprobadas (259 unitarias, 47 WPF y 34 de HTTP/HTTPS y lector Excel). Falta la suite PostgreSQL autorizada y la aceptación manual contra el entorno aislado.
- El permiso de escritura local queda documentado para `rerum_pruebas_manual`. El esquema y las migraciones se conservan. A.4.2 queda pendiente. [Catálogos de inventario](Catalogos_Inventario.md)

### A.4.1 — Corrección transversal de recursos de diálogos WPF

- La traza del desarrollador confirmó que `EditarCatalogoWindow` fallaba en la carga XAML antes de guardar, porque `EtiquetaCampo` carecía de definición. `TrabajadorDialog` usaba la misma clave. Ambos formularios reutilizan ahora `Label` y el pincel dinámico `Fondo`. Trabajadores reutiliza `TituloPagina`.
- Las pruebas STA abren y cancelan los formularios con los diccionarios reales de App.xaml en ambos temas. También cubren usuarios, áreas de trabajo, confirmación, autenticación, configuración y auditoría. La comprobación de los formularios verifica etiquetas vinculadas a sus campos y colores efectivos del tema.
- Codex verificó compilación sin advertencias ni errores, formato y git diff --check. Pasaron 259 pruebas unitarias y 49 WPF, sin fallos ni omisiones.
- La escritura real con el rol PostgreSQL aislado y la aceptación manual de los flujos siguen pendientes. A.4.2 continúa sin iniciar.

- Cierre A.4.1: Persona A confirmó la aceptación manual satisfactoria, incluida la escritura WPF contra la base aislada. La suite automatizada PostgreSQL sigue pendiente.

### A.4.2 — Productos y códigos de barras

- Implementación local en `feature/catalogos-productos` sobre el cierre de A.4.1 (`88cf000`). El módulo incorpora filtros, paginación, consulta exacta y detalle para activos y consumibles, con edición administrativa de datos permitidos y consulta segura de imágenes.
- WPF incorpora el selector compartido, captura HID con Enter, vistas de Code 128 y Code 39 y una imagen de sustitución. Se preservan códigos existentes, cantidades, estados y relaciones. La creación de identificadores queda disponible para la futura transacción de compras. La asignación de sufijos queda por definir.
- Codex verificó una compilación sin advertencias ni errores y 362 pruebas aprobadas: 259 unitarias, 49 WPF y 54 de las selecciones de integración sin conexión a PostgreSQL. La comprobación de recursos cubrió 25 archivos XAML.
- El desarrollador confirmó la aceptación manual de A.4.2 con 10 comprobaciones satisfactorias. Quedan pendientes la suite automatizada PostgreSQL, la validación manual con consumibles y la comprobación con lector físico. [Productos de inventario](Productos_Inventario.md)

### A.4.2 — Aprovisionamiento validado del inventario manual

- Preparé la exportación selectiva y la importación transaccional de los 369 productos hacia la base aislada. Se concilian catálogos por claves naturales y se verifica la conservación de cuentas, sesiones y auditoría sin exportarlas.
- Codex verificó la sintaxis de PowerShell y simuló el flujo del lanzador con un sustituto de psql. Persona A ejecutó la carga en `rerum_pruebas_manual` y confirmó 369 productos, 369 códigos únicos, 369 activos individuales, 0 diferencias de datos y relaciones y 0 relaciones huérfanas. Confirmó también la conservación de cuentas, sesiones y auditoría y las siete columnas autorizadas para edición. [Procedimiento de aprovisionamiento](Aprovisionamiento_Inventario_Manual.md)

### Cierre de A.4

A.4.1 y A.4.2 tienen aceptación manual del desarrollador. El bloque se publica en eature/catalogos-productos para revisión hacia develop. Se mantienen los pendientes de validación indicados y la deuda técnica registrada.

### A.5 — Proveedores y compras

- Implementación local en `feature/proveedores-compras` sobre `e3b763e`, con A.4 integrado. Proveedores dispone de áreas comerciales, alta, edición, filtros y acceso al historial. Compras registra múltiples líneas, conserva costos y fechas y reutiliza los selectores del shell.
- Decisiones confirmadas por Persona A. Una compra con altas requiere confirmación y se aprueba y aplica en la misma transacción. El administrador indica el sufijo. La compra de consumibles existentes conserva el registro pendiente y la aprobación posterior. Se reutilizan `INVENTARIO_ACTIVOS`, el bloqueo de solicitud y A.3.
- Codex verificó la compilación con 0 advertencias y 0 errores, formato y comprobaciones de Git. Pasaron 262 pruebas unitarias, 49 WPF y 55 de la selección de integración sin PostgreSQL, sin fallos ni omisiones en esas selecciones. La suite PostgreSQL queda pendiente por ausencia de `RERUM_TEST_CONNECTION` y falta la aceptación manual del desarrollador.
- Quedan pendientes las reglas de anulación, los adjuntos de compras y una posible asociación directa de proveedor con códigos comerciales. El formulario permite una asignación de talla por alta. A.6 sigue pendiente. [Documentación técnica y aceptación](Proveedores_Y_Compras.md)

### A.5 — Correcciones de compras, tallas y unidades de medida

- El desarrollador confirmó el funcionamiento de proveedores y compras de la entrega anterior. Las correcciones incorporan la tarjeta del proveedor, edición y cancelación de líneas y mensajes por campo.
- Los consumibles nuevos se controlan por una medida o por múltiples tallas excluyentes. El total por talla coincide con la existencia general. La asignación automática de códigos en la transacción sustituye al sufijo manual. La reposición por medida conserva la modalidad y solo modifica stock al aprobar.
- La reposición por talla queda bloqueada hasta autorizar un detalle histórico normalizado. El alta por talla guarda las existencias iniciales y el detalle de compra conserva el total. El inventario histórico queda intacto.
- Codex verificó compilación sin advertencias ni errores, formato y comprobaciones Git. Pasaron 269 pruebas unitarias, 49 WPF y 55 de integración seleccionadas, 373 en total sin fallos ni omisiones. No se ejecutó PostgreSQL por falta de RERUM_TEST_CONNECTION autorizada. La aceptación manual de estas correcciones y A.6 siguen pendientes. [Propuestas, permisos y verificación manual](Proveedores_Y_Compras.md)

### A.5 — Compatibilidad obligatoria con PostgreSQL

- Persona A fijó como regla transversal conservar el esquema PostgreSQL y las migraciones existentes. La propuesta de una tabla de desglose queda descartada. Las guías de desarrollo y el plan registran la restricción.
- Las compras de altas confirmadas se aplican al registrar. Las compras de consumibles existentes por medida quedan pendientes. La API y WPF separan los dos flujos y mantienen bloqueada la reposición por talla. El alta por talla emite evidencia numérica de auditoría por talla en la misma transacción.
- Se revisaron préstamos, bajas, importación y contratos de productos. La conciliación de una baja lógica con saldos por talla y las validaciones de códigos importados quedan documentadas para la depuración conjunta. `sal_d_prod` tampoco conserva tallas para un movimiento pendiente. A.6 sigue sin iniciar.
- Codex verificó compilación con 0 advertencias y 0 errores y 375 pruebas aprobadas en las selecciones ejecutadas: 271 unitarias, 49 WPF y 55 integraciones sin PostgreSQL. PostgreSQL queda pendiente de conexión autorizada y adaptación del fixture para usar el esquema ya aprovisionado. [Flujos, auditoría y validación manual](Proveedores_Y_Compras.md)

#### A.5 — Reposición de consumibles por talla

- El desarrollador confirmó en la aceptación anterior el registro de proveedores, el registro y aprobación de compras, los códigos internos automáticos, el alta de consumibles con múltiples tallas, el alta y reposición por medida y el registro general de auditoría. Guantes industriales quedó con un código y S 10, M 20, L 15 y XL 5, para un total de 50.
- La reposición por talla registra una compra pendiente con el total por detalle. La distribución se define durante la aprobación y se aplica junto con las líneas por medida, los saldos, el cambio de estado y la auditoría en una sola transacción.
- Codex compiló con 0 advertencias y 0 errores y ejecutó 377 pruebas seleccionadas con 0 fallos y 0 omisiones. Pasaron 273 unitarias, 49 WPF y 55 de integración sin PostgreSQL.
- El desarrollador confirmó la aceptación funcional de A.5, incluidas las nueve comprobaciones finales de reposición por talla. Verificó la creación y edición de proveedores, el registro de compras, la generación de códigos internos, el alta con múltiples tallas, la exclusividad entre talla y medida, la edición de detalles antes del registro y la reposición por medida.
- En la reposición por talla confirmó que el stock se mantuvo mientras la compra estuvo pendiente, la aprobación aplicó el incremento una sola vez, el rechazo dejó las existencias intactas y las operaciones quedaron auditadas. Guantes industriales terminó con 80 unidades (S 10, M 25, L 25 y XL 20). El esquema y las migraciones permanecen intactos.
- A.5 queda validado localmente y pendiente de integración en develop. Siguen pendientes las pruebas automatizadas PostgreSQL en un entorno autorizado compatible, la aplicación del permiso granular en instalaciones existentes, las mejoras de presentación y las limitaciones documentadas. A.6 sigue pendiente de autorización.

### A.6 — Movimientos de inventario

- La rama feature/movimientos-inventario parte de origin/develop fe5ea86, que incluye A.5 mediante el PR #13.
- Se implementaron salidas directas del administrador, solicitudes de salida y reposición por medida, historial filtrado, trabajadores, referencias documentales y aprobación o rechazo con infraestructura compartida. La reposición registra un ajuste independiente de Compras. Las salidas directas por talla actualizan los saldos y conservan el detalle aplicado en auditoría.
- Codex compiló la solución con 0 advertencias y 0 errores. Pasaron 394 pruebas de las selecciones ejecutadas (288 unitarias, 51 WPF y 55 HTTP/HTTPS y otras integraciones sin PostgreSQL), sin fallos ni omisiones.
- Se documentaron el bloqueo de solicitudes por talla, el agotamiento de todas las tallas y la decisión pendiente para el trabajador de reposiciones sin destinatario. Se preparó el script de permisos para rerum_pruebas_manual. Quedan pendientes su aplicación, la aceptación funcional, las pruebas PostgreSQL con el fixture adecuado y el siguiente bloque. [Guía de movimientos](Movimientos_Inventario.md)

#### A.6 — Correcciones de aceptación

- Se integró Préstamos con las rutas del cliente HTTPS común y se ajustaron el encabezado, los filtros y las acciones según la selección. Movimientos muestra las modalidades y el desglose por talla por producto.
- Se agregó selección local y almacenamiento administrado de evidencias para Movimientos y Préstamos, con descarga autorizada y compatibilidad de lectura histórica. El respaldo integral de archivos permanece pendiente.
- La causa del 500 de la salida mixta queda pendiente de correlacionar con los registros del entorno manual. La API registra SQLSTATE y el cliente muestra la referencia. El procedimiento de diagnóstico, compensación de archivos y aceptación está en la [guía de correcciones](A6_Correcciones_Y_Documentos.md).
- Codex recompiló con 0 advertencias y 0 errores. Pasaron 407 pruebas de las selecciones ejecutadas, con 294 unitarias, 51 WPF y 62 de integración sin PostgreSQL. La aceptación manual y la regresión PostgreSQL de salida mixta siguen pendientes.

#### A.6 — Autorización del Asistente y navegación

- Persona A confirmó que el 500 previo era de permisos PostgreSQL insuficientes. Tras aplicar los privilegios de A.6, validó la salida, los saldos, los documentos y la corrección de HTTPS en Préstamos.
- Se añadió autorización inmediata opcional al registrar movimientos y préstamos propios. El servidor conserva el actor real y la resolución administrativa de pendientes. Se habilitó distribuir una reposición pendiente por talla al aprobar. La salida pendiente que debe conservar la talla solicitada permanece bloqueada.
- La ruta compartida de Préstamos y Devoluciones retenía la primera vista y su ruta capturada. Se separaron sus contenedores y se cancela la consulta al salir de la vista. Nuevo préstamo ahora reutiliza la selección de trabajadores, activos y evidencia, con la hora límite configurada.
- La autoautorización contradice el requisito anterior de aprobación obligatoria y queda pendiente de ratificación formal. Quedan pendientes la aceptación de esta revisión, la prueba automatizada PostgreSQL y verificar el script ampliado en el ambiente aislado. [Matriz y aceptación](A6_Autorizacion_Y_Prestamos.md)
- Codex compiló con 0 advertencias y 0 errores y verificó 413 pruebas en las selecciones ejecutadas: 299 unitarias, 52 WPF y 62 de integración sin PostgreSQL. Pasaron sin fallos ni omisiones.

#### A.6 — Aprobación granular y lector HID

- El desarrollador observó SQLSTATE 42501 al aprobar préstamos. Se confirmó en el código una actualización de toda la cabecera mediante DbSet.Update. Se retiró esa llamada y se conservaron las concesiones por columna.
- El Administrador registra directamente en Movimientos y Préstamos. El Asistente con escritura conserva ambas modalidades. La ratificación formal sigue pendiente.
- El selector compartido activa el foco para escaneo, procesa el Enter del campo y selecciona un resultado válido sin registrarlo. La tabla de Préstamos separa disponibilidad de condición operativa.
- La regresión PostgreSQL con el rol granular y el lector físico quedan pendientes de ejecución. [Diagnóstico y aceptación](A6_Aprobacion_Prestamos_Y_HID.md)
- Codex compiló con 0 advertencias y 0 errores. Pasaron 421 pruebas: 304 unitarias, 55 WPF y 62 de integración sin PostgreSQL. También pasaron la verificación de formato y las comprobaciones de Git.

#### A.6 — Aceptación funcional y publicación

- Persona A confirmó el 08/12/2026 las diez comprobaciones manuales finales. Quedaron aceptados los movimientos y reposiciones por medida y talla, la autorización directa del Administrador y la autoautorización del Asistente, las solicitudes y su resolución, los préstamos y devoluciones, y el cambio directo entre ambas vistas. También se aceptaron el selector compartido, la búsqueda por nombre y código, el modo Escanear con Enter, la evidencia documental administrada, la auditoría y la actualización de existencias y disponibilidad. La aceptación incluyó la aprobación posterior de préstamos con la corrección para que EF Core actualice solo las propiedades modificadas.
- La última validación automatizada de Codex registró 421 pruebas aprobadas (304 unitarias, 55 WPF y 62 de integración sin PostgreSQL), sin fallos ni omisiones, y compilación con 0 advertencias y 0 errores. La simulación de teclado verifica Enter. La validación con un lector HID físico sigue pendiente.
- A.6 queda funcionalmente aceptado y pendiente de integración en develop. Siguen pendientes la ratificación formal de la autoautorización del Asistente, la suite PostgreSQL con privilegios granulares, el lector HID físico, el agotamiento completo de productos por talla, las solicitudes pendientes de salida con talla específica, los respaldos integrales de documentos e imágenes, la restauración integral segura, las mejoras visuales aplazadas y la depuración conjunta de Persona A y Persona B.
- El siguiente bloque es la integración completa de los desarrollos de Persona A y Persona B. A.7 y A.8 quedan pendientes.

## F.1 — Persistencia y validación PostgreSQL

**F.1 aceptado.** El desarrollador ejecutó la suite con PostgreSQL 17 aislado en `localhost:5433`, con cuentas separadas de mantenimiento y operación. Confirmó compilación satisfactoria, 464 pruebas, 461 aprobadas, 0 fallidas, 3 omitidas, 77,5 segundos de pruebas y 79 segundos en total. Se validaron el fixture, los permisos granulares y los escenarios de persistencia, concurrencia, auditoría y rollback cubiertos por la suite. Las omisiones corresponden a dos restauraciones temporales opcionales y al Excel institucional. [Infraestructura de pruebas PostgreSQL](Infraestructura_Pruebas_PostgreSQL.md).

Validación directa de Codex en `feature/finalizacion-rerum`: compilación sin advertencias ni errores, formato verificado, 304 unitarias y 74 de integración sin PostgreSQL aprobadas. Un caso WPF agotó su tiempo de espera en la ejecución conjunta y la repetición independiente obtuvo 55 de 55. Se omitieron 31 casos de PostgreSQL, restauración opcional y aceptación del Excel institucional.

Siguen pendientes las carreras cruzadas todavía sin prueba, el rollback documental integral, la restauración opcional, la reconciliación del historial EF Core, el agotamiento completo por talla y la ratificación formal de la autoautorización.

## F.2 — Módulos operativos

### Cierre aceptado por el desarrollador — 2026-12-08

El desarrollador aceptó manualmente la jerarquía y transferencia presidencial, el ascenso y degradación de administradores, y la corrección de reautenticación con contraseña incorrecta. Confirmó que los privilegios PostgreSQL se aplicaron y comprobaron en el entorno manual. La regresión completa final, posterior a la corrección de reautenticación y a la normalización CRLF de `ClienteUsuariosApiTests.cs`, está en `20261208-171327-870`: restore, build y formato correctos; 317 unitarias, 62 Desktop WPF y 117 de integración aprobadas; 3 omitidas justificadamente; total 496 aprobadas, 0 fallidas y 3 omitidas. La ejecución terminó satisfactoriamente. El informe `20261208-162152-233` (494/0/3) es histórico y no representa la validación posterior a la última corrección. F.2 queda aceptado y finalizado; F.3–F.6 siguen pendientes y sus reglas de cierre constan en `AGENTS.md`.

Se conectaron Bajas, Importación Excel y Aprobaciones al cliente y servicios existentes. Usuarios, Trabajadores y Áreas conservan sus pantallas y políticas. Se añadió la comprobación de alta de área con directorio vacío y del bloqueo de eliminación con trabajadores asociados. La baja lógica definitiva retira los saldos por talla y audita el desglose en la misma transacción. La importación valida colisiones con códigos comerciales e históricos de bajas. La aceptación WPF contra la API y las nuevas regresiones PostgreSQL quedan pendientes. [Guía de aceptación de F.2](Aceptacion_F2_Modulos_Operativos.md).

Validación directa de Codex: compilación con 0 advertencias y 0 errores, 308 unitarias y 74 de integración HTTP, HTTPS y otros casos sin PostgreSQL aprobadas. WPF obtuvo 57 de 57 al ejecutarse por separado. En la ejecución conjunta, un caso WPF agotó el tiempo de espera del hilo STA. Hubo 33 omisiones por PostgreSQL, restauración y Excel institucional. La línea base aceptada de F.1 se conserva como evidencia del desarrollador.

El desarrollador ejecutó posteriormente 472 pruebas con PostgreSQL aislado, con 469 aprobadas, 0 fallidas, 3 omitidas y compilación satisfactoria en la ejecución de 54,9 segundos de pruebas. Se registraron E01–E07 en la aceptación manual. Las correcciones de mapeo, presentación, plantilla y permisos propuestos se documentaron para repetir el recorrido. La matriz manual sigue pendiente de aplicación autorizada. [Guía de aceptación de F.2](Aceptacion_F2_Modulos_Operativos.md#correcciones-de-la-aceptación-manual).

Después de las correcciones, Codex comprobó compilación con 0 advertencias y 0 errores y ejecutó 477 pruebas sin habilitar PostgreSQL. Pasaron 444, con 0 fallidas y 33 omitidas. Las aprobadas se distribuyen en 308 unitarias, 59 WPF y 77 de integración. La ejecución incluye las pruebas de compatibilidad de la plantilla y del libro sintético, la presentación de las acciones de baja y la detección de cambios de EF Core.

### F.2 — Correcciones de aceptación pendientes de validar

Se confirmó por inspección de código que el endpoint de Trabajadores ocultaba el mensaje específico del área ocupada; ahora transmite la regla funcional. La gestión de trabajadores usa `area_trabajo` y las categorías de inventario `categoria_area`, sin sincronización. La baja física detecta detalles de compra como relación histórica: los productos adquiridos no son elegibles para borrado físico sin perder trazabilidad. Se invalidan los datos de vista previa al seleccionar otro archivo Excel y se comunican separadamente errores locales de archivo y comunicación. Movimientos presenta solo SALIDA al crear y la API rechaza reposiciones nuevas; las reposiciones antiguas siguen consultables. El registro 42501 de Usuarios no permite identificar acción ni columna; `es_presidente` sigue protegido y no se añadió permiso. No se ejecutó PostgreSQL ni aceptación manual después de estos cambios. F.2 sigue pendiente.

Verificación posterior en `%TEMP%\rerum-f2-validacion`: restore correcto, build correcto (0 advertencias/errores), formato verificado; 308 unitarias, 59 WPF al repetir por separado y 77 de integración aprobadas; 33 omitidas. En ejecución conjunta se observó un timeout WPF que no se reprodujo al repetir el proyecto de escritorio. La suite PostgreSQL no se habilitó. Los logs 42501 ahora registran la columna y un objeto técnico extraído solo de mensajes de permiso con formato permitido. La designación presidencial queda protegida en Usuarios mientras se formaliza la transferencia: no se puede asignar al crear, transferir ni desactivar automáticamente la cuenta. La causa original del 42501 sigue sin confirmar. F.2 permanece pendiente de aceptación PostgreSQL y del recorrido manual HTTPS.

### Corrección: administración de usuarios sin presidente activo

El error `0HNQL8N67A18A:00000001` se atribuyó al método `AsegurarPresidenteActivo`, que convertía una presidencia activa en precondición de altas y ediciones ordinarias. Se retiró esa exigencia sin autoasignar presidencia ni escribir `administracion.es_presidente`. La protección de transferencias y de desactivación presidencial se conserva. El diálogo de alta puede mostrar errores recuperables, conserva los campos no sensibles y limpia la contraseña antes de reintentar. Se agregaron regresiones unitarias y una prueba PostgreSQL con el rol granular; la ejecución PostgreSQL queda pendiente de la instancia aislada autorizada.

Validación independiente de esta corrección: restore y formato correctos; compilación con 0 advertencias y errores; 312 unitarias, 60 WPF y 77 de integración aprobadas; 34 omitidas (PostgreSQL, restauración opcional y libro institucional). La regresión PostgreSQL granular está preparada, no ejecutada. No se modificó ni consultó `rerum` o `rerum_pruebas_manual`, y no se ejecutó el script de privilegios. F.2 sigue pendiente de PostgreSQL y aceptación manual.

### F.2 — Presidencia y conciliación por tallas (intervención 2026-12-08)

- Se implementó la transferencia exclusiva desde la sesión presidencial, reautenticación, bloqueo por intentos fallidos, bloqueo transaccional compartido, cambio atómico de la designación, revocación de sesiones del anterior y auditoría transaccional. Se añadió un procedimiento SQL manual para designación inicial/recuperación; no asigna cuentas automáticamente y requiere base, actor y destinatario identificados.
- Se preparó el permiso PostgreSQL por columna `administracion.es_presidente` en el perfil de pruebas, el perfil manual y el aprovisionamiento nuevo. Ningún script de privilegios se ejecutó. La matriz de la base manual queda pendiente de aprobación antes de aplicarse.
- La correlación `0HNQL96RMOIKV:00000004` solo muestra POST 409. La evidencia histórica indica una diferencia 75/50 para `CAD-ADM-9001`; no prueba que ese producto estuviera en el payload. La validación ahora identifica producto, saldo general, suma por talla y diferencia, y la prueba PostgreSQL sintética comprueba rollback de la solicitud de dos productos. No se corrigieron datos.
- El ejecutor `scripts/validacion/Validar-Rerum.ps1` se añadió para F.2–F.6. Restore/build/formato pasaron; build: 0 advertencias/errores. Suite sin PostgreSQL: 315 unitarias, 60 WPF y 80 HTTP/HTTPS aprobadas; 38 pruebas omitidas por PostgreSQL y recursos optativos; 0 fallidas. El TRX quedó en `%TEMP%\rerum-validacion-resultados`.
- La suite real de PostgreSQL en 5433 no se pudo iniciar: las credenciales no están expuestas al proceso de validación mediante la interfaz segura disponible. No se creó una base temporal ni se consultaron bases; el usuario debe ejecutar el validador local con `Get-Credential` para la validación PostgreSQL. No comenzar F.3 hasta ejecutar y aceptar F.2.

### Autocorrección PostgreSQL F.2 — 2026-12-08

El TRX del desarrollador `Rerum.IntegrationTests-Completa.trx` registró 113 aprobadas, 2 fallidas y 3 omitidas. `MovimientosPostgresTests.RechazaMovimientoDeDosProductosSiElPrimeroTieneDesfaseDeTallaSinCambiarNingunSaldo` falló con SQLSTATE 23505 por la cédula fija compartida con pruebas concurrentes; la semilla de esta prueba ahora usa cédula, usuario y códigos únicos por corrida. `UsuariosPostgresTests.TransferenciaPresidencialUsaPermisoPorColumnaYPersisteCambiosAuditoriaYSesion` encontró UPDATE efectivo de tabla porque la matriz de prueba otorgaba UPDATE de campos de identidad; se quitaron cedula, rol_db y username del conjunto actualizable, preservando es_presidente. No se cambiaron bases ni se aplicaron permisos.

El ejecutor conserva cada TRX en subdirectorio único, sigue con las otras suites tras fallos de pruebas, resume aprobadas/fallidas/omitidas y no ejecuta pruebas si restore/build fallan. Codificación UTF-8 con BOM para PowerShell 5.1. Build 0 advertencias/errores y formato verificado. Regresión final sin PostgreSQL: 315 unitarias, 60 WPF y 80 de integración aprobadas; 38 omitidas; 0 fallidas. TRX y Resumen.txt/Resumen.csv: `%TEMP%\rerum-validacion-resultados\20261208-133019-891`.

No hay listener en el puerto 5433 en el entorno de esta intervención; las dos pruebas PostgreSQL corregidas siguen sin repetición real. La siguiente corrida local completa debe validar las correcciones y el perfil granular. No modificar `rerum` ni `rerum_pruebas_manual`; no ejecutar scripts manuales sin su autorización separada. F.3 no iniciado.

### Diagnóstico posterior del TRX 20261208-133840-862

El segundo informe confirma que son las mismas dos pruebas. La prueba de existencias avanzó de la colisión de cédula a una colisión de `uq_talla_nombre`: faltaban sufijos en las tallas fijas. Transferencia falló después, en `password_hash`, porque la prueba esperaba denegarlo aunque el perfil requiere concederlo para el restablecimiento. Se aislaron todos los identificadores sintéticos del escenario y se corrigió la expectativa de permiso: UPDATE solo en columnas de flujo, nunca identidad ni tabla completa.

Se añadió `-Modo F2Focalizado`: ejecuta solo esas dos pruebas; cada invocación usa artefactos independientes y sincroniza/verifica por SHA-256 los SQL fuente y los SQL copiados antes de `dotnet test --no-build --no-restore`. Restore/build/formato y SQL copiado pasaron. En modo sin PostgreSQL el filtro descubrió exactamente ambas pruebas y las omitió (0 aprobadas, 0 fallidas, 2 omitidas), por lo que no valida sus resultados de base. No hubo listener en 5433 para repetirlas con la base aislada. Solicitar que el desarrollador ejecute primero el comando focalizado, introduciendo credenciales localmente; solo si pasa, correr `-Modo Completa`. F.3 continúa sin iniciar.

### Resolución de la última falla F.2 — 2026-12-08

El TRX `20261208-135356-035` confirma que la prueba presidencial pasó. La prueba de conciliación también pasó el rechazo funcional y comprobó que los saldos generales y por talla permanecen iguales; falló únicamente `Assert.Empty` sobre todos los movimientos de la base compartida por la clase, donde ya existían cuatro movimientos de otros escenarios. La aserción se acotó al trabajador sintético de la operación rechazada. Se mantienen las verificaciones de inventario, falta de auditoría y atomicidad para este escenario.

El modo `F2Focalizado` restaura, compila y verifica formato; build 0 advertencias/errores y filtro exacto de ambas pruebas confirmado. La corrida sin PostgreSQL omitió ambas, así que la corrección todavía debe comprobarse contra PostgreSQL. Puerto 5433 no disponible. Resultado del desarrollador antes de esta corrección: 489 aprobadas, 1 fallida y 3 omitidas; no se ha alcanzado el criterio de cierre de 490/0/3. Comando focalizado documentado en la aceptación. F.3 no iniciado.


### Jerarquía presidencial de cuentas y cierre de F.2 — 2026-12-08

Se implementó autorización efectiva de cuentas en la API: solo el presidente puede crear/modificar otras cuentas administrativas, cambiar roles, activar/desactivar o restablecer sus contraseñas. Administradores ordinarios gestionan asistentes y solo editan su perfil permitido. El cambio de rol dispone de endpoint separado, reautenticación presidencial, bloqueo serializado con transferencias, persistencia de rol y solo lectura, revocación de sesiones y auditoría anterior/nuevo. Se protegió la revocación indirecta de sesiones y se actualizó WPF.

Se añadió únicamente `UPDATE (rol_db)` a los privilegios preparados de aprovisionamiento, pruebas y procedimiento manual. Los scripts no se ejecutaron contra bases instaladas. Un fallo de regresión de health check llevó a corregir la resolución de `RerumDbContext` scoped mediante un scope por comprobación; las dos semillas de revocación desalineadas con sus escenarios se actualizaron.

`Validar-Rerum.ps1 -Modo F2Focalizado`: 20 unitarias, 11 WPF y 34 API/integración aprobadas; cero fallidas/omitidas. `-Modo Completa`: 317 unitarias, 60 WPF y 117 integración aprobadas; total 494 aprobadas, 0 fallidas y 3 omitidas justificadas. Restore/build/formato correctos; build 0 advertencias/errores. TRX/resumen: `%TEMP%\rerum-validacion-resultados\20261208-151931-653`. Pendiente la aprobación para aplicar el permiso columnar a instalaciones existentes y aceptación visual interactiva solo si el protocolo institucional la exige. Sin cambios de esquema, migraciones o datos; F.3 no iniciado.

Reanudación de la validación: el TRX completo `%TEMP%\rerum-validacion-resultados\20261208-155307-237` no contiene fallos de aserción (317 unitarias, 60 WPF, 117 integración aprobadas; 3 omitidas), pero VSTest devolvió código 1 debido al timeout de 30 s durante `DROP DATABASE` en la limpieza del fixture `RespaldosPostgresTests`. Se fijó en 120 s el timeout del helper SQL privado del fixture, compartido por aprovisionamiento y limpieza; conserva la comprobación de marca antes de borrar. Restore/build/formato y la focalizada sin PostgreSQL pasaron: esta última aprobó 20 unitarias, 11 WPF y 25 API/integración, con nueve casos PostgreSQL omitidos (TRX `%TEMP%\rerum-validacion-resultados\20261208-160750-460`). El host de herramientas no presenta el diálogo de `Get-Credential`; no se pudo repetir PostgreSQL. No se alteraron bases existentes, esquema ni migraciones en esta reanudación. F.2 pendiente de confirmación PostgreSQL final y aceptación WPF interactiva; F.3 no iniciado.

## F.3 — Dashboard, alertas, indicadores y reportes (2026-12-08)

F.3 está implementado en esta rama y pendiente del resultado de una única regresión completa con PostgreSQL aislado. Se reutilizan `IIndicadoresService`, `IExportadorExcel`, `ClienteApi`, las vistas existentes de Compras, Movimientos, Préstamos, Devoluciones y Productos, y la autorización vigente. Inicio incluye accesos rápidos, distribución de activos, serie diaria de préstamos/devoluciones, alertas de stock y actividad reciente; las rutas Alertas y Reportes ya tienen vistas conectadas. Los indicadores y las limitaciones están en [Aceptación F.3](Aceptacion_F3_Dashboard_Indicadores_Reportes.md).

Build `dotnet build Rerum.sln --no-restore`: 0 advertencias y 0 errores; `dotnet format ... --verify-no-changes --no-restore` pasó. Las pruebas focalizadas sin PostgreSQL aprobaron 4 casos, incluidos permisos y valores numéricos Excel. Se añadió una prueba PostgreSQL de la serie de siete días y consultas de reportes, pendiente de ejecutarse con credenciales seguras en :5433. La única ejecución de `Validar-Rerum.ps1 -Modo Completa` se detuvo mientras `Get-Credential` esperaba entrada local. No llegó a restore/build/test ni creó base temporal; el directorio `20261208-181604-762` quedó sin evidencias. No se atribuyen resultados de regresión.

No se modificaron el esquema, migraciones, bases existentes ni privilegios. No se inició F.4. Falta registrar el resultado de la regresión y aceptación visual en ambos temas. [Guía de aceptación de F.3](Aceptacion_F3_Dashboard_Indicadores_Reportes.md).

### F.3 — corrección focalizada de traducción EF Core — 2026-12-08

El TRX del desarrollador `20261208-183051-246` reportó el fallo `IndicadoresTests.InicioCompletaSieteDiasConCerosYReportesConsultanElEsquemaVigente`: EF Core no traducía la proyección que materializaba `ValorIndicador` dentro del agrupamiento de categorías en `ObtenerReportesAsync`. El agregado ahora proyecta valores anónimos traducibles a SQL y crea los contratos después de materializar; se aplicó el mismo patrón a los agregados relacionados del método para cubrir la causa de forma consistente. Build dirigido de Integración: correcto, 0 advertencias y 0 errores. Tras normalizar CRLF, `dotnet format Rerum.sln --verify-no-changes --no-restore --include src/Rerum.Infrastructure/Indicadores/IndicadoresService.cs` terminó correctamente. No fue posible correr la prueba PostgreSQL focalizada porque esta sesión no permite introducir credenciales mediante `Get-Credential` y no tiene conexiones autorizadas configuradas. La aceptación documenta el comando focalizado con captura local segura. No se ejecutó regresión completa ni se modificaron fixture, datos, esquema, migraciones o privilegios. F.4 no iniciado.

### F.3 — correcciones de navegacion y aceptacion visual — 2026-12-08

TRX completo anterior a esta intervencion, provisto por el desarrollador: `20261208-185208-453`, 317 unitarias + 62 Desktop + 120 integracion aprobadas, cero fallidas y 3 omitidas justificadas. Se resolvio la causa confirmada de superposicion: el `DataContext` local de Dashboard hacia que su binding `EnInicio` no llegara al shell; ahora la visibilidad referencia el `ShellViewModel` de la ventana y colapsa vistas fuera de Inicio. La dona tomaba `Width/Height` sin definir (NaN) para el grosor; ahora se basa en el tamano renderizado y el segmento al 100% se representa como circulo. Se ajustaron ejes/valores de barras, estado vacio y ancho de tabla, marcadores de actividad, posicion/severidad del resumen de alertas.

Pruebas focalizadas WPF: 2 aprobadas, 0 fallidas, 0 omitidas. La de navegacion comprueba Inicio, Productos, Categorias, Alertas, Reportes, Compras, Prestamos, Movimientos y Devoluciones, y que un solo modulo quede visible; la de la dona cubre total cero, circulo completo, 2/3 categorias y categorias con valor cero. Formato focalizado y build de Desktop.Tests correctos. No se repitio la regresion completa ni se ejecuto PostgreSQL.

El contraste reportado (373 activos disponibles y 1 prestamo vencido) no se puede clasificar como defecto de consulta o dato historico sin inspeccionar el registro: un indicador cuenta unidades producto y el otro prestamos, con poblaciones enlazadas por aprobacion y ausencia de devolucion. No se modificaron prestamos ni saldos. Pendiente verificar el registro manual con lectura autorizada y repetir la aceptacion visual en ambos temas. Sin cambios de esquema, migraciones, fixture o privilegios; F.4 no iniciado.

## F.3 - correccion final de alertas y codificacion (2026-12-08)

La discrepancia del contador de prestamos vencidos se debia al filtro de indicadores: seleccionaba prestamos aprobados sin devolucion y con fecha limite pasada, pero no excluia el estado terminal FINALIZADO. Las consultas de Inicio y resumen ahora excluyen FINALIZADO; los conteos de activos prestados y disponibles usan el mismo filtro. La causa funcional queda corregida en codigo. No se consultaron ni modificaron los registros historicos del entorno manual, por lo que no se afirma que sus once prestamos esten reconciliados con la consulta actual.

El conteo de solicitudes mantiene conjuntos disjuntos por tabla y estado pendiente: administracion recibe compras, movimientos, prestamos y bajas pendientes; asistentes solo sus movimientos y prestamos pendientes. El acceso de administracion abre Aprobaciones; el asistente conserva un contador de sus solicitudes; administracion en solo lectura ve el contador sin acceso de escritura.

La alerta visible pasa a llamarse Diferencias de inventario y precisa existencias por talla en el detalle. El detalle se calcula con datos actuales, incluye consumibles vigentes con filas de talla y sin relaciones de unidad de medida, muestra codigo, nombre, saldo general, suma por talla y diferencia, y se mantiene de solo lectura. El boton abre el producto existente conforme a permisos. No hay conciliacion ni escritura automatica. Las caducidades tienen detalle consultable y estado vacio.

El origen del texto Devolucion/Prestamo era el literal mal codificado en la fuente del servicio, no la serializacion JSON ni el contrato HTTP: ambos transportan el texto Unicode como UTF-8. Se reemplazaron los literales de actividad por escapes Unicode C# y se revisaron los textos generados en el mismo servicio y Dashboard. No se hicieron cambios masivos de datos.

Validacion de esta intervencion: build de `Rerum.sln` correcto, 0 advertencias y 0 errores; formato focalizado verificado; prueba WPF focalizada de navegacion/filtro ATRASADO aprobada (1/1). La prueba PostgreSQL `IndicadoresTests.ResumenCuentaOperacionesPorPeriodoYEstado` fue compilada y descubierta, pero omitida por falta de `RERUM_TEST_CONNECTION` y `RERUM_TEST_AUTORIZAR_TEMPORALES`; no se ejecuto contra PostgreSQL. No se ejecuto la regresion completa. La regresion completa previa informada por el desarrollador (499 aprobadas, 0 fallidas, 3 omitidas) es anterior a esta correccion y no valida este cambio. Pendiente la prueba focalizada PostgreSQL y la regresion final a cargo del desarrollador.

No se modificaron esquema, migraciones, bases existentes, datos, privilegios ni fixture. F.4 no iniciado.
### F.3 — Recuperación y validación focalizada — 2026-12-08

El TRX anterior (`20261208-201616-665`) confirma 498 aprobadas, 2 fallidas y 3 omitidas. El escenario de indicadores esperaba 3 productos vigentes aunque insertaba 4. Se corrigió el conteo esperado y se comprobó en el escenario preparado que solo el consumible por talla con desfase debe emitir una alerta. Se excluyen activos, consumibles por unidad y consumibles sin filas de talla. En el otro fallo, `/health/ready` respondió 503 porque Npgsql recibió una cancelación al superar el plazo de 5 segundos durante la suite paralela. La colección de health check se ejecuta ahora sin solapamiento con otras colecciones. El origen de la latencia no se pudo determinar a partir del TRX.

La focalizada sin PostgreSQL recuperó restore mediante caché local y pasó build (0 advertencias, 0 errores) y formato (`20261208-202913-611`). Su primer intento HTTPS falló al importar la clave sintética de prueba bajo el perfil aislado. La repetición con el perfil Windows habilitado obtuvo 2 aprobadas, 0 fallidas y 2 omitidas por requerir PostgreSQL (`20261208-203203-310`). Se verificó `git diff --check`. Queda pendiente ejecutar `-Modo F3Focalizado` con credenciales locales y la regresión completa a cargo del desarrollador. F.4 sigue pendiente. [Aceptación de F.3](Aceptacion_F3_Dashboard_Indicadores_Reportes.md#recuperación-de-la-validación-de-f3--2026-12-08).

### F.3 — Aceptación y ajuste visual final — 2026-12-08

El desarrollador aceptó F.3 y confirmó navegación, gráficos, alertas, detalle de diferencias y accesos. El informe `20261208-203445-713` acredita restore, compilación y formato correctos, 317 unitarias, 63 Desktop y 120 de integración aprobadas. Total de 500 aprobadas, 0 fallidas y 3 omitidas justificadamente.

El ajuste posterior muestra el nombre y contador de cada alerta con severidad en ambos temas y titula «Actividad reciente» la tarjeta inferior derecha. La validación de este ajuste compiló la solución con 0 advertencias y 0 errores, verificó formato y aprobó 2 pruebas Desktop focalizadas, con 0 fallidas y 0 omitidas. La regresión completa corresponde a la versión anterior al ajuste visual.

Continúan pendientes la conciliación de diferencias de existencias por talla, el agotamiento completo de tallas, las solicitudes pendientes por talla, la unificación de áreas y la generación automática de prefijos. F.4 sigue pendiente. [Aceptación de F.3](Aceptacion_F3_Dashboard_Indicadores_Reportes.md).

## F.4 — Implementación local de respaldos y recuperación integral — 2026-12-08

Se conserva el historial y volcado PostgreSQL histórico. El nuevo flujo integral genera un ZIP versionado con volcado PostgreSQL 17, imágenes y documentos referenciados, configuración depurada y manifiesto SHA-256. El middleware pausa nuevas escrituras y drena las iniciadas con plazo. Las raíces deben ser locales y estar controladas por una sola instancia. Se rechaza UNC para captura integral hasta disponer de congelación verificable.

La interfaz WPF muestra historial, última copia, tipo, tamaño, comprobación, progreso y ensayo limitado a presidencia reautenticada. El destino de ensayo requiere control F.1 aislado, PostgreSQL 17, identidad, rol separado, marca y propietario. Se conserva el bloqueo de restauración vigente. Se preparó ejecución diaria y simulación de retención, sin registrar tareas ni eliminar copias. Las copias externas, la edición de política desde WPF y la recuperación física quedan pendientes. No se modificaron esquema, migraciones, fixture, bases ni privilegios. F.5 no se inició. [Guía de aceptación F.4](Aceptacion_F4_Respaldos_Y_Recuperacion.md).

### Evidencia focalizada

`20261208-214009-308` registra restore desde caché, compilación con 0 advertencias y 0 errores, formato correcto y 34 pruebas aprobadas (14 unitarias, 1 Desktop WPF y 19 de integración sin PostgreSQL), 0 fallidas y 0 omitidas en el filtro. Se corrigieron bloqueos de salida mediante artefactos separados y los hallazgos de formato de la revisión inicial. Los dos ensayos PostgreSQL quedaron fuera del filtro seguro. Sigue pendiente validar la captura y recuperación integrales con PostgreSQL aislado y la aceptación interactiva del módulo.

Corrección puntual de F.4. La detección de herramientas PostgreSQL conserva la salida estándar de `--version` al terminar con éxito. La compilación y el formato pasaron. Una prueba con un ejecutable sintético aceptó 17, rechazó 19 y una salida con código distinto de cero, y confirmó los mensajes sanitizados. El ensayo PostgreSQL sigue pendiente.

### F.4 — Preparación del ensayo ZIP y aceptación WPF — 2026-12-08

El TRX `20261208-225608-111` confirma los dos ensayos PostgreSQL base aprobados, con restore, build y formato correctos. Se agregó un único ensayo ZIP autorizado por HTTPS Kestrel con autenticación real, semilla sintética, observación de registros, cuatro secuencias y archivos recuperados antes de su limpieza. El filtro `-ZipIntegral` selecciona solamente ese caso. La solución y el proyecto de integración compilaron sin advertencias ni errores. Formato y `git diff --check` verificados. No se ejecutó el caso ZIP ni se inició la API manual en esta intervención. Permanecen pendientes la aceptación WPF, la recuperación física y la exportación cifrada. Automatización preparada sin activación. [Comandos y aceptación F.4](Aceptacion_F4_Respaldos_Y_Recuperacion.md#evidencia-postgresql-aprobada-y-ensayo-zip).

El ensayo ZIP `20261208-231014-352` devolvió éxito de restauración, pero falló al comprobar que el observador hubiera inspeccionado el destino. `Program` registraba `ICapturaIntegral` después del decorador de prueba y la resolución del endpoint usaba la implementación sin observador. El ensayo sustituye ahora ese registro al construir el contenedor. Las comprobaciones del destino, secuencias, archivos, HTTPS y limpieza siguen vigentes. El desarrollador confirmó la ausencia de nuevos residuos. Queda pendiente repetir únicamente el ensayo ZIP autorizado.

### F.4 — Cierre aceptado — 2026-12-09

El desarrollador aceptó el respaldo y recuperación integral en el alcance probado. Regresión completa `20261209-001526-121` con restore, compilación y formato correctos. Pasaron 320 unitarias, 63 Desktop y 135 de integración, para 518 de 522 casos, con 0 fallidas y 4 omisiones justificadas. Los tres ensayos de restauración omitidos en la completa se aprobaron en ejecuciones autorizadas independientes. El cuarto caso requiere el Excel institucional autorizado. Se acreditaron la recuperación ZIP por HTTPS real, la limpieza de destinos temporales y la aceptación del flujo WPF manual con restauración deshabilitada. F.5 queda pendiente. [Aceptación y evidencias de F.4](Aceptacion_F4_Respaldos_Y_Recuperacion.md#cierre-aceptado--2026-12-09).
