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
| Pruebas | Dominio y persistencia cubiertos | 29 pruebas unitarias y 6 de integración con PostgreSQL; pasan. |
| Módulos funcionales | Pendientes | Secuencia 2.1 a 2.11 del plan. |
| Push / PR | No realizado | Solo hay commits locales; no se publica hasta cerrar un módulo completo. |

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
| Préstamo registrado después de las 17:30 | PENDIENTE | Hoy, sin una fecha/hora distinta, el sistema rechaza el préstamo porque las 17:30 del mismo día ya pasaron. Confirmar si debe pasar automáticamente al día siguiente. |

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
| 1 | 1.1 Dominio, 1.2 Persistencia y 1.2.1 Consolidación completados. 1.3.1 Integración de persistencia validado. 1.3.1.A Planificación documentada, pendiente de aprobación. Pendientes el resto de 1.3 Autenticación y sesión única, 1.4 Autorización y aprobaciones, 1.5 Auditoría y errores. |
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
| Préstamos después de las 17:30 | La regla actual exige una fecha y hora alternativa. Confirmar si se mantiene o se aplica otra conducta. |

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
