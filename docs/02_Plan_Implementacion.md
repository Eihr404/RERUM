# RERUM — Plan de implementación paso a paso

**Proyecto:** RERUM — Sistema de inventario del Conjunto Habitacional Dos Hemisferios  
**Documento:** Plan de implementación  
**Versión:** 1.0 — borrador para revisión  
**Fecha:** 2026-12-04  
**Alcance:** sistema completo a cargo de Persona A y Persona B.

> Este plan es una guía de ejecución. No se escribe código de aplicación hasta que la administración apruebe los documentos base. Cada paso debe terminar con pruebas y documentación breve. El commit se realiza cuando esté autorizado.

---

## 1. Principios de trabajo

1. **Un paso, un commit.** Cada paso del plan prepara un commit local descriptivo para su autorización.
2. **No avanzar con errores abiertos.** Si una prueba falla, se corrige antes de seguir.
3. **No suponer reglas.** Cualquier duda funcional se consulta y se documenta.
4. **Módulos completos.** Cada módulo incluye base de datos, dominio, aplicación, API, WPF y pruebas.
5. **Seguridad desde el inicio.** Roles, aprobaciones, auditoría, hash de contraseñas y validación de entrada no se dejan para el final.
6. **Todo por filtros y accesible.** Las listas nacen con filtros, paginación y tipografía grande.
7. **Sin secretos en el repositorio.** Contraseñas, cadenas de conexión y tokens van en variables de entorno o user secrets.
8. **Documentar lo que falta.** Al cerrar un paso, la guía de progreso indica qué se hizo y qué paso sigue.
9. **Compatibilidad obligatoria con PostgreSQL.** Todos los módulos reutilizan el esquema existente. Quedan excluidos cambios a tablas, columnas, tipos, restricciones, claves, relaciones y secuencias, así como generar o aplicar migraciones. Los permisos mínimos se preparan en scripts separados.

---

## 2. Definición de “terminado” (Definition of Done)

Un paso se considera terminado cuando:

- [ ] El código compila sin advertencias tratadas como error.
- [ ] Las pruebas unitarias y de integración del paso pasan.
- [ ] La funcionalidad se probó manualmente en WPF contra la API.
- [ ] Los permisos por rol están aplicados en servidor y cliente.
- [ ] La operación sensible genera auditoría.
- [ ] No hay secretos, credenciales ni datos de demostración en el código.
- [ ] La documentación y la guía de progreso se actualizaron.
- [ ] Se preparó un mensaje de commit claro y se registró el commit si fue autorizado.

---

## 3. Fases del proyecto

| Fase | Contenido | Resultado |
|---|---|---|
| 0 | Preparación del repositorio, solución, base de datos y convenciones. | Proyecto compilable y base regularizada. |
| 1 | Base transversal: dominio, contratos, infraestructura, autenticación, sesión, auditoría, aprobaciones. | Plataforma mínima segura. |
| 2 | Módulos funcionales. | Operación y administración de inventario. |
| 3 | Indicadores y reportes. | Dashboard, indicadores y exportación a Excel. |
| 4 | Indicadores, integración y pruebas de aceptación. | Sistema completo y probado. |
| 5 | Instalador, manuales y entrega. | Entrega instalable y documentada. |

---

## 4. Fase 0 — Preparación completada

La preparación y los pasos 1.1, 1.2, 1.2.1 y 1.3.1 forman parte de la base ya completada o validada. Ambas personas conservan esta base y su evidencia histórica. La planificación 1.3.1.A se mantiene documentada y su implementación sigue pendiente.

### Paso 0.1 — Crear la solución y los proyectos

- [x] Crear `Rerum.sln`.
- [x] Crear `src/Rerum.Domain` (`classlib`).
- [x] Crear `src/Rerum.Application` (`classlib`).
- [x] Crear `src/Rerum.Infrastructure` (`classlib`).
- [x] Crear `src/Rerum.Contracts` (`classlib`).
- [x] Crear `src/Rerum.Server` (`webapi`).
- [x] Crear `src/Rerum.Desktop` (`wpf`).
- [x] Crear `tests/Rerum.UnitTests`, `tests/Rerum.IntegrationTests`. `Rerum.UiTests` queda para cuando haya pantallas que probar.
- [x] Configurar referencias entre proyectos según las reglas de dependencia.
- [x] Verificar `dotnet build`.

**Commit:** `chore(sln): crear estructura base de proyectos`

### Paso 0.2 — Configuración transversal del repositorio

- [x] Crear `.gitignore` para .NET, Visual Studio, Rider, VS Code, secretos y archivos temporales.
- [x] Crear `.editorconfig` con estilo C#, UTF-8, saltos de línea y reglas de formato.
- [x] Crear `Directory.Build.props` con `Nullable=enable`, `TreatWarningsAsErrors=true`, `LangVersion` y versión objetivo.
- [x] Crear `README.md` con propósito, requisitos y comandos básicos.
- [x] Crear `docs/` y enlazar los documentos.
- [x] Configurar `dotnet format` y analizadores; `dotnet format --verify-no-changes` pasa.

**Commit:** `chore: configurar estilo, nulabilidad y advertencias`

### Paso 0.3 — Regularizar la base de datos

- [x] Copiar el script vigente a `database/01_schema.sql`.
- [x] Reescribir el bloque de `DROP` de forma idempotente y en orden correcto.
- [x] Completar los índices vacíos (`DETALLE_COMPRA`, `PRODUCTO`).
- [x] Agregar identity/secuencias a las PK.
- [x] Aplicar los cambios de la sección 7.3 del documento de arquitectura.
- [x] Crear `database/02_seed.sql` con catálogos mínimos (estados, áreas, configuración). Medidas y tallas quedan vacías porque el Excel real no las aporta.
- [x] Crear `database/03_roles.sql` con roles y privilegios, **sin contraseñas reales**.
- [x] Probar la creación desde cero en una base limpia.
- [x] Probar el borrado y la recreación (idempotencia).

**Commit:** `db: regularizar esquema y hacerlo ejecutable desde cero`

### Paso 0.4 — Configuración de la aplicación

- [x] Crear `appsettings.json` y `appsettings.Development.json` sin secretos.
- [x] Configurar `ConnectionStrings:Rerum` por variable de entorno (la clave existe vacía en `appsettings.json`).
- [x] Configurar token opaco, expiración (`Auth:TokenHoras=8`) e inactividad (`Auth:InactividadMinutos=30`); la sesión única se implementa en el Paso 1.3.
- [x] Configurar carpeta de imágenes, raíz de documentos compartida (ruta UNC) y carpeta de respaldos; en desarrollo se usa `storage/`.
- [x] Configurar `BajaFisica:Horas=48`.
- [x] Configurar `Prestamos:HoraLimite=17:30` y la clave `HORA_LIMITE_PRESTAMO` en `CONFIGURACION`.
- [x] Configurar zona horaria `America/Guayaquil`.
- [x] Configurar logging estructurado en JSON por consola (sin dependencia externa).
- [x] Configurar middleware de errores con `ProblemDetails`.
- [x] No configurar CORS porque el cliente WPF no lo necesita.
- [x] Verificar que la API arranca y responde un health check JSON.

**Commit:** `chore(api): configuración base, logging y health check`

### Paso 0.5 — Datos semilla y usuarios iniciales

- [x] Crear un Administrador inicial con contraseña temporal y `DEBE_CAMBIAR_PASSWORD=true` (`admin.inicial`, datos provisionales).
- [x] Crear la cuenta del presidente y marcarla con `ES_PRESIDENTE=TRUE` (solo una): `presidente.inicial`.
- [x] Crear las áreas del Excel (17 nombres, 21 combinaciones área-prefijo) respetando los prefijos repetidos del archivo real (`02_seed.sql`).
- [x] Definir los catálogos: tabla `ESTADO_PRESTAMO` y valores restringidos con `CHECK` para estados de aprobación, estados de producto y tipos de baja.
- [x] Sembrar `CONFIGURACION`: `HORA_LIMITE_PRESTAMO='17:30'` y `BAJA_FISICA_HORAS='48'`.
- [x] Cargar los 369 productos del Excel en `04_productos.sql`; cada fila es una unidad física (`CANTIDAD_ACTUAL=1`).
- [x] Verificar que no haya códigos duplicados (369 cargados, 369 únicos, 0 duplicados).
- [x] Verificar que no haya stock negativo (0 productos; suma de cantidades = 369).
- [x] Documentar los nombres reales de usuarios pendientes y usar cuentas provisionales marcadas como temporales.

**Commit:** `db(seed): catálogos, áreas, productos y usuarios iniciales`

---

## 5. Fase 1 — Base transversal

### Paso 1.1 — Dominio y contratos

- [x] Definir entidades: `Usuario`, `SesionUsuario`, `Configuracion`, `Producto`, `CategoriaArea`, `Proveedor`, `Compra`, `DetalleCompra`, `Movimiento`, `DetalleMovimiento`, `Prestamo`, `DetallePrestamo`, `Baja`, `Documento`, `Auditoria`, `Respaldo`, `Importacion`; además `AreaProveedor`, `AreaTrabajo`, `EstadoPrestamo`, `Medida`, `Talla` y `Trabajador`.
- [x] Definir enums: `RolUsuario`, `EstadoSesion`, `EstadoProducto`, `EstadoOperativoProducto`, `TipoProducto`, `EstadoAprobacion`, `EstadoPrestamoCodigo`, `TipoBaja`, `TipoMovimiento`, `EstadoArchivo`, `EstadoCompra` y `EstadoImportacion`.
- [x] Definir reglas invariantes en Domain:
  - stock no negativo;
  - activo unitario;
  - préstamo solo de activos;
  - hora límite 17:30, salvo fecha/hora distinta;
  - baja física solo dentro de 48 horas y sin relaciones;
  - aprobación obligatoria para Asistente;
  - reposición del Asistente sin compra y sin crear producto;
  - `SOLO_LECTURA` bloquea escrituras en la API;
  - solo `ES_PRESIDENTE` cambia la hora límite.
- [x] Definir DTOs y requests/responses en `Rerum.Contracts` (usuarios, catálogos, productos, compras, movimientos, préstamos, bajas, documentos, respaldos, importaciones y aprobaciones).
- [x] Definir el envoltorio de error y paginación (`RespuestaError`, `RespuestaPaginada<T>`, `SolicitudPaginacion`).
- [x] Definir interfaces de repositorios y unidad de trabajo (`IRepositorio`, repositorios por agregado e `IUnidadDeTrabajo`).
- [x] Agregar value objects `RutaDocumento` y `NombreRespaldo`, y 29 pruebas unitarias de las reglas.

**Commit:** `feat(domain): entidades, enums y reglas base`

### Paso 1.2 — Persistencia

- [x] Configurar `RerumDbContext` con Npgsql.
- [x] Crear una configuración por entidad en `Persistence/Configurations`.
- [x] Mapear tablas, columnas, tipos, checks, índices y FKs.
- [x] Configurar `TIMESTAMPTZ` y `DATE` correctamente.
- [x] Configurar identity/secuencias.
- [x] Crear la primera migración y probarla contra una base limpia.
- [x] Implementar repositorios y `UnitOfWork`.
- [x] Configurar auditoría automática (interceptor o servicio) para operaciones sensibles.

**Commit:** `feat(infra): DbContext, mapeos y repositorios`

### Paso 1.2.1 — Consolidación técnica y documental

- [x] Crear instrucciones permanentes en `AGENTS.md` y consolidar el plan individual.
- [x] Registrar pendientes técnicos y funcionales y documentar la comparación de la línea base de EF Core en solo lectura.

### Paso 1.3.1 — Integración de persistencia con la API

- [x] Registrar la persistencia existente y conservar el control de vida del proceso.
- [x] Validar el control de disponibilidad de PostgreSQL con `rerum_app` y las respuestas cuando no hay conexión.
- [x] Registrar los resultados de compilación y pruebas en la [guía de progreso](03_Guia_Progreso.md).

La reconciliación del historial de EF Core permanece pendiente y requiere aprobación independiente.

### Paso 1.3.1.A — Planificación técnica de instalación, conectividad y recuperación

La actividad de planificación establece criterios para el despliegue y la recuperación. El descubrimiento automático en la LAN queda como **requisito técnico pendiente de implementación y validación**. Los criterios se verificarán al implementar los componentes correspondientes y durante la aceptación del despliegue.

| Criterio | Evidencia de aceptación futura |
|---|---|
| Instalación sin editar código fuente | Instalar servidor y cliente con los recursos de distribución y configurar el entorno por medios externos al código. |
| Funcionamiento sin IP estática | Ejecutar ambos componentes en una LAN con dirección asignada dinámicamente. |
| Descubrimiento automático en la LAN | Desde un cliente sin dirección configurada, encontrar el servidor autorizado en la LAN de prueba. |
| Configuración manual alternativa | Con el descubrimiento indisponible, indicar manualmente la dirección o nombre del servidor y conectar después de validar su identidad. |
| Recuperación ante cambios de IP | Cambiar la IP del servidor y recuperar la conexión mediante redescubrimiento o actualización manual, conservando la validación de identidad. |
| Identidad antes de credenciales | Confirmar que el cliente solo envía credenciales después de verificar al servidor. Probar rechazo ante identidad desconocida o no válida, tanto por descubrimiento como por configuración manual. |
| Reinstalación de clientes | Reinstalar un cliente y verificar que los datos del servidor siguen disponibles. |
| Migración o recuperación en otro computador | Recuperar el servicio en un equipo de reemplazo y verificar una conexión desde el cliente conforme al procedimiento documentado. |
| Restauración de información y archivos | Restaurar el respaldo en un entorno aislado y verificar datos de inventario, imágenes y acceso a los documentos referenciados. Los documentos compartidos requieren respaldo y restauración de sus archivos además de las rutas guardadas en PostgreSQL. |
| Operación sin Internet | Instalar con los recursos disponibles localmente y comprobar conectividad, acceso y recuperación con Internet desconectado y la LAN disponible. |
| Procedimientos documentados | Ejecutar instalación y recuperación siguiendo los procedimientos y registrar el resultado, la versión y los datos y archivos comprobados. |

**Riesgos y limitaciones.** El descubrimiento puede estar limitado por cortafuegos, aislamiento de clientes, segmentación de red o restricciones de difusión. Puede haber varios candidatos o anuncios que suplanten al servidor. La detección solo aporta direcciones candidatas. La identidad debe validarse por un mecanismo de confianza antes de autenticar al usuario. La selección ante varios candidatos y el mecanismo de descubrimiento y confianza quedan pendientes de diseño. Debe documentarse cómo se conserva o vuelve a establecer la confianza al reemplazar el servidor. La configuración manual cubre el caso en que el descubrimiento no funciona, siempre que exista conectividad entre cliente y servidor.

### Paso 1.3 — Autenticación y sesión única

**Responsabilidad:** Persona B, pasos 1.3.2 a 1.3.10.

- [x] Implementar hash de contraseñas con un algoritmo recomendado (Argon2id o PBKDF2 con iteraciones adecuadas). El paso 1.3.2 fue implementado por Persona B y corregido por Persona A en la rama de integración. Solo se admite PBKDF2-HMAC-SHA256 con 600.000 iteraciones, sal aleatoria de 16 bytes y resultado de 32 bytes, compatible con el script inicial.
- [ ] Aplicar la política documentada de bloqueo de contraseñas comunes o reutilizadas en los flujos que establecen o cambian contraseñas.
- [ ] Implementar login con usuario/contraseña.
- [ ] Validar `ESTADO_ADMIN`, bloqueo e intentos fallidos.
- [ ] Crear sesión con token opaco; guardar solo el hash.
- [ ] Aplicar la regla de una sola sesión activa.
- [ ] Implementar logout, expiración por inactividad y revocación por Administrador.
- [ ] Implementar cambio de contraseña obligatorio.
- [ ] Registrar login/logout en auditoría.
- [ ] Endpoints: `POST /auth/login`, `POST /auth/logout`, `GET /auth/me`, `POST /auth/change-password`.
- [ ] Pruebas: credenciales válidas/inválidas, cuenta inactiva, bloqueo, segunda sesión, expiración.

**Commit:** `feat(auth): login, sesión única y cambio de contraseña`

### Paso 1.4 — Autorización y aprobaciones

**Responsabilidad:** Persona B.

- [ ] Implementar autorización por rol (`r_admin`, `r_asistente`).
- [ ] Implementar el bloqueo global de escrituras para cuentas con `SOLO_LECTURA=TRUE`.
- [ ] Implementar la restricción de `HORA_LIMITE_PRESTAMO` solo para `ES_PRESIDENTE`.
- [ ] Implementar políticas por módulo y por acción.
- [ ] Implementar el servicio de aprobaciones:
  - crear solicitud;
  - aprobar;
  - rechazar;
  - consultar pendientes;
  - registrar auditoría.
- [ ] Definir la regla: operación de Asistente → `PENDIENTE`; operación de Admin → `APROBADA` (con `ID_AUTORIZA` = mismo admin).
- [ ] Endpoints de aprobación por módulo.
- [ ] Pruebas de permisos: Asistente no puede crear productos, ni comprar, ni dar de baja, ni gestionar usuarios/categorías; una cuenta `SOLO_LECTURA` no puede escribir.

**Commit:** `feat(auth): autorización por roles y flujo de aprobación`

**Estado de integración:** la rama temporal incorpora 1.3.3 a 1.3.10 y 1.4. Se mantiene pendiente la validación de aceptación, la aplicación de la política presidencial a la operación real y los efectos de cada módulo sobre el inventario.

### Paso 1.5 — Auditoría y errores

**Responsabilidad:** Persona A.

- [ ] Registrar en `AUDITORIA` las acciones sensibles.
- [ ] Guardar `DATOS_ANTES` y `DATOS_DESPUES` en JSONB.
- [ ] Middleware de errores con códigos y mensajes claros, sin stack trace al cliente.
- [ ] Logging estructurado con correlación por request.
- [ ] No registrar contraseñas, tokens ni datos sensibles.
- [ ] Pruebas de auditoría y errores.

**Commit:** `feat(infra): auditoría y manejo uniforme de errores`

---

## 6. Fase 2 — Módulos funcionales

### Paso 2.1 — Usuarios

**Responsabilidad:** Persona B.

**Objetivo:** administrar cuentas de Administrador y Asistente.

- [x] Backend: listar, crear, editar, activar/desactivar y resetear contraseña.
- [x] Validar cédula única, username único y rol válido (`r_admin`, `r_asistente`).
- [x] Impedir que el último Administrador activo se desactive.
- [x] Permitir marcar una sola cuenta como `ES_PRESIDENTE`.
- [x] Permitir activar/desactivar `SOLO_LECTURA` en cuentas de Asistente.
- [x] El Asistente no puede acceder a usuarios.
- [x] WPF: `UsuariosView` con filtros por nombre, rol y estado; diálogo modal de alta/edición; confirmación de desactivación.
- [x] Guardar en la sesión el nombre del usuario para mostrarlo en la barra superior (ya implementado en el Paso 1.3.7 y reutilizado).
- [x] Pruebas unitarias y HTTP: duplicados, último admin, presidente único, solo lectura, permisos y flujo CRUD. Se añadió prueba PostgreSQL de auditoría y contraseña, pendiente de ejecutar con conexión autorizada.

**Commit:** `feat(usuarios): CRUD y reglas de cuentas`

### Paso 2.2 — Catálogos, áreas y trabajadores

**Responsabilidad:** Persona A para catálogos y áreas. Persona B para trabajadores.

- [ ] Persona A: implementar catálogos y gestión de áreas; verificar filtros y consultas de productos, proveedores, movimientos y préstamos.
- [x] Persona B: backend de trabajadores con listado y filtros por texto, área y estado; alta, edición, activación/desactivación, identificación única y permisos por rol.
- [x] Persona B: vista WPF de trabajadores con los recursos y estilos de A, filtros, selección de área, alta, edición y cambio de estado; consultas autenticadas a la API y acciones de escritura solo para Administrador con escritura.
- [x] Persona B: pruebas unitarias, HTTP de permisos/CRUD y persistencia PostgreSQL temporal de trabajadores.
- [ ] Aceptación manual de la vista WPF contra una API conectada; consulta el [estado de validación del candidato](Integracion_Modulos_B.md).

### Paso 2.3 — Productos y códigos de barras

**Responsabilidad:** Persona A.

- [ ] CRUD de productos.
- [ ] Código interno y códigos de proveedor.
- [ ] Imagen.
- [ ] Tipo consumible/activo.
- [ ] Estado operativo y estado de disponibilidad.
- [ ] Categoría/área.
- [ ] Fechas de adquisición, fabricación y caducidad.
- [ ] Filtros por nombre, código, área, tipo y estado.
- [ ] Solo Administrador crea/edita.
- [ ] Vincular el alta de productos nuevos con compras y comprobar la búsqueda por código interno y de proveedor.

### Paso 2.4 — Proveedores

**Responsabilidad:** Persona A.

- [ ] CRUD.
- [ ] Código único.
- [ ] Área/rubro.
- [ ] Lead time opcional.
- [ ] Filtros.

### Paso 2.5 — Compras

**Responsabilidad:** Persona A.

- [ ] Registrar compra con proveedor, fecha, monto y detalles. **Solo Administrador.**
- [ ] El Asistente no ve el módulo ni puede crear compras.
- [ ] Estado `PENDIENTE/APROBADA/RECHAZADA/ANULADA`.
- [ ] Aprobación.
- [ ] Al aprobar, ingresar stock y actualizar costo si corresponde.
- Mantener dos flujos separados. Las altas confirmadas por el Administrador se aplican al registrar la compra. Las reposiciones de consumibles existentes quedan pendientes hasta la aprobación posterior. Para el control por tallas se registra la cantidad total y el administrador define el desglose durante la aprobación. Las líneas por medida y por talla se aplican en la misma transacción.
- [ ] Documentos por ruta (abrir, mostrar, verificar, actualizar).
- [ ] Filtros.

### Paso 2.6 — Inventario y movimientos

El flujo de aprobación debe conservar su esquema. sal_d_prod almacena la cantidad por producto y carece de desglose por talla. Mantener pendientes los movimientos por talla que requieran aprobación posterior hasta acordar un flujo compatible con las reglas vigentes. Aplicar el control de inventario compartido en las operaciones autorizadas.

**Responsabilidad:** Persona A.

- [ ] Registrar salida de consumibles con detalle y cantidad.
- [ ] Validar stock.
- [ ] Aprobar/rechazar movimientos del Asistente.
- [ ] Reposición de stock de productos existentes (escaneo o manual), con aprobación.
- [ ] La reposición es un ajuste de stock: **no crea compra** y no permite crear productos.
- [ ] Historial y filtros.
- [ ] Documentos por ruta (abrir, mostrar, verificar, actualizar).

### Paso 2.7 — Préstamos y devoluciones

**Responsabilidad:** Persona B.

**Objetivo:** registrar préstamos de activos, aprobarlos y devolverlos.

- [x] Backend: crear préstamo con `ID_TRABAJADOR`, `ID_ADMIN`, fechas y detalles.
- [x] Validar que el producto sea activo, esté `DISPONIBLE` y no tenga préstamo abierto.
- [x] Leer `HORA_LIMITE_PRESTAMO` desde `CONFIGURACION`; por defecto **17:30**.
- [x] Calcular fecha límite con zona `America/Guayaquil` y admitir fecha/hora alternativa.
- [x] Mantener sin devolver los préstamos vencidos y marcarlos atrasados al pasar el límite.
- [x] Si lo crea un Asistente, estado `PENDIENTE`; si lo crea un Admin, `APROBADA`.
- [x] Aprobar/rechazar; al aprobar, marcar el activo como `PRESTADO`.
- [x] Registrar devolución; marcar `DISPONIBLE`; calcular atraso.
- [x] Registrar documentos **solo por ruta** (`DOCUMENTO`): abrir, mostrar en carpeta, verificar y actualizar ruta.
- [x] Listar con filtros: estado, trabajador, código, fecha y categoría/área.
- [x] Endpoints: `GET/POST /prestamos`, `POST /prestamos/{id}/aprobar`, `POST /prestamos/{id}/rechazar`, `POST /prestamos/{id}/devolver`, rutas de documentos y configuración de hora límite.
- [x] WPF: `PrestamosView`, modal de creación con lector/varios códigos, modal de devolución, panel de aprobación y acciones de ruta.
- [x] Pantalla para que solo `ES_PRESIDENTE` cambie la hora límite; la API aplica la autorización.
- [x] Pruebas unitarias de doble préstamo, activo no disponible, consumible, atraso, fecha alternativa, aprobación, devolución y ruta inexistente; pruebas PostgreSQL de persistencia y concurrencia de aprobación; pruebas de cliente HTTP WPF.
- [ ] Aceptación manual WPF contra una API con productos y trabajadores de prueba, incluyendo carpetas UNC compartidas.

**Regla confirmada:** si se registra después de las 17:30, el préstamo vence a las 17:30 del día siguiente. El servicio actual ya aplica esta conducta.

**Commit:** `feat(prestamos): registro, aprobación, devolución y rutas de documentos`

### Paso 2.8 — Bajas

**Responsabilidad:** Persona B.

**Objetivo:** dar de baja activos con justificación y control.

- [ ] Backend: crear baja con motivo y justificación.
- [ ] Validar rol Administrador; el Asistente no puede.
- [ ] Validar baja física:
  - `BAJA_FISICA_HORAS` (48 por defecto);
  - producto sin compras, movimientos, préstamos ni relaciones;
  - guardar snapshot y eliminar el producto;
  - registrar `TIPO_BAJA='FISICA'`.
- [ ] Si no cumple, baja lógica: `ESTADO='BAJA'`, conservar historial.
- [ ] Soportar baja por pérdida de un activo prestado: cerrar el préstamo con motivo “Cerrado por pérdida”, sin devolución física ficticia.
- [ ] Aprobación si corresponde; auditoría.
- [ ] Listar con filtros: tipo, motivo, fecha, área, usuario.
- [ ] Endpoints: `GET/POST /bajas`, `POST /bajas/{id}/aprobar`, `POST /bajas/{id}/rechazar`.
- [ ] WPF: `BajasView`, modal con motivo/justificación, confirmación fuerte para baja física.
- [ ] Pruebas: dentro/fuera de 48 horas, con/sin historial, rol Asistente, pérdida de préstamo, snapshot.

**Commit:** `feat(bajas): baja física/lógica, aprobación e historial`

### Paso 2.9 — Importación desde Excel

**Responsabilidad:** Persona B.

**Objetivo:** importar el inventario real y, más adelante, plantillas de terceros.

- [ ] Elegir librería de Excel (ClosedXML, licencia MIT, o equivalente).
- [ ] Leer la hoja `Inventario Fisico (2)`.
- [ ] Validar columnas A–H y filas 4–372 (369 registros en el archivo real).
- [ ] Validar campos obligatorios: descripción, área, código.
- [ ] Validar códigos únicos y formato `PREFIJO-XXXX`.
- [ ] Normalizar cantidad a 1 para activos.
- [ ] Crear áreas faltantes con su prefijo.
- [ ] Detectar duplicados y errores; mostrar vista previa.
- [ ] Importar en una transacción; si falla, no dejar datos a medias.
- [ ] Registrar `IMPORTACION` con totales y errores.
- [ ] Asignar imagen placeholder.
- [ ] Endpoints: `POST /importacion/preview`, `POST /importacion/confirmar`, `GET /importacion/historial`.
- [ ] WPF: asistente de importación (seleccionar archivo, vista previa, confirmar, resultado).
- [ ] Pruebas: archivo real, archivo con errores, duplicados, rollback, idempotencia.
- [ ] **Futuro:** plantilla para hojas de terceros; no implementar ahora.

**Commit:** `feat(importacion): lectura, validación e importación transaccional`

### Paso 2.10 — Alertas

**Responsabilidad:** Persona A.

- [ ] Productos bajo stock mínimo.
- [ ] Panel de alertas.
- [ ] Uso opcional de lead time.
- [ ] Filtros por área y tipo.

### Paso 2.11 — Respaldos y restauración

**Responsabilidad:** Persona B.

**Objetivo:** generar, listar, verificar y restaurar respaldos.

- [x] Implementar servicio de respaldo con `pg_dump` (formato custom o SQL).
- [x] Nombre: `respaldo<NNN>-DD-MM-YYYY-HH-MM.dump` (fecha y hora al final). Ejemplo: `respaldo001-04-12-2026-22-15.dump`.
- [x] Usar `-` en lugar de `:` en la hora porque Windows no permite `:` en nombres de archivo.
- [x] Guardar en la carpeta configurada; crear si no existe.
- [x] Registrar `RESPALDO` con número, ruta, tamaño, fecha y usuario.
- [x] Listar respaldos ordenados por número/fecha y hora.
- [x] Verificar el respaldo (por ejemplo, `pg_restore --list`).
- [x] Restaurar en una base de prueba temporal, no sobre la base vigente; requiere la conexión de mantenimiento separada.
- [x] Documentar el procedimiento manual de recuperación.
- [x] Endpoints: `GET /respaldos`, `POST /respaldos`, `POST /respaldos/{id}/verificar`, `POST /respaldos/{id}/restaurar-prueba`.
- [ ] WPF: `RespaldosView` con lista, botón “Generar respaldo”, estado y confirmación.
- [x] Pruebas: generar, verificar, restaurar en base de prueba, archivo inválido, espacio insuficiente.

**Commit:** `feat(respaldos): generación, verificación y restauración`

---

## 7. Fase 3 — Indicadores y reportes

- **Persona A:** dashboard e indicadores de compras, consumo e inventario.
- **Persona B:** indicadores administrativos, de préstamos y de bajas, e infraestructura común de exportación Excel.
- **Compartida:** acordar filtros y totales, validar resultados y comprobar la exportación de todos los módulos.

- [ ] Dashboard general.
- [ ] Indicadores de consumo, compras e inventario.
- [ ] Consultas de consumo por producto, área y período.
- [x] Infraestructura común de exportación a Excel (`IExportadorExcel`, XLSX tabular con valores textuales).
- [ ] Exportación desde vistas y módulos de Persona A.
- [ ] Filtros y vistas guardadas.
- [ ] Pruebas de totales y filtros.

Persona B implementa `GET /indicadores/resumen` y `GET /indicadores/resumen/excel`, restringidos a Administrador, para cuentas/usuarios activos, trabajadores activos, productos y bajo mínimo, préstamos del período, aprobaciones, devoluciones, préstamos pendientes/atrasados y bajas por tipo/estado. El período usa fechas inclusivas en `America/Guayaquil`. La vista del dashboard y los indicadores de compras/consumo/inventario de A permanecen pendientes.

**Commit:** `feat(indicadores): consultas y exportación Excel`

---

## 8. Fase 4 — Integración y aceptación

### Paso 4.1 — Integración de módulos

**Responsabilidad:** Compartida.

- [ ] Menú principal con todas las pantallas.
- [ ] Navegación por rol.
- [ ] Contratos estables entre módulos.
- [ ] Pruebas de extremo a extremo.

### Paso 4.2 — Pruebas de concurrencia

**Responsabilidad:** Compartida.

- [ ] Dos clientes intentan prestar el mismo activo.
- [ ] Dos clientes descuentan el mismo consumible.
- [ ] Dos sesiones de la misma cuenta.
- [ ] Verificar transacciones y bloqueos.

### Paso 4.3 — Pruebas de seguridad

**Responsabilidad:** Compartida, con Persona B a cargo de autorización y Persona A de auditoría y errores.

- [ ] Asistente no puede crear productos, comprar, dar de baja, gestionar usuarios/categorías ni respaldos.
- [ ] Asistente no puede aprobar.
- [ ] Una cuenta `SOLO_LECTURA` no puede escribir por ningún endpoint.
- [ ] Solo `ES_PRESIDENTE` puede cambiar `HORA_LIMITE_PRESTAMO`.
- [ ] Token inválido/expirado.
- [ ] Fuerza bruta y bloqueo.
- [ ] Inyección SQL y path traversal en rutas de documentos.
- [ ] Rutas fuera de la carpeta raíz, URLs y extensiones no permitidas.

### Paso 4.4 — Pruebas de respaldo y restauración

**Responsabilidad:** Compartida, con Persona B a cargo de respaldos y restauración.

- [ ] Generar respaldo.
- [ ] Verificar.
- [ ] Restaurar en base de prueba.
- [ ] Comparar datos clave.

### Paso 4.5 — Aceptación con la administración

**Responsabilidad:** Compartida.

- [ ] Recorrer CA-01 a CA-09.
- [ ] Registrar observaciones.
- [ ] Corregir y volver a probar.
- [ ] Firmar acta de aceptación.

---

## 9. Fase 5 — Instaladores, manuales y entrega

- **Persona A:** instalador de cliente y documentación técnica de instalación del cliente.
- **Persona B:** instalador del servidor, recuperación y procedimientos técnicos correspondientes.
- **Compartida:** manuales, capacitación, pruebas LAN, restauración verificable, documentación y entrega final.

- [x] Publicación autocontenida de API para Windows x64 y script de instalación local con configuración protegida, TLS, firewall y tarea de inicio.
- [ ] Ejecutar la instalación en el servidor del conjunto; sustituir la tarea programada por un servicio Windows nativo si se acuerda como requisito operativo.
- [ ] Instalador del cliente WPF.
- [ ] Manual de instalación.
- [ ] Manual de usuario.
- [x] Procedimiento técnico de instalación y recuperación del servidor (prueba de restauración temporal; corte de producción pendiente).
- [ ] Probar la recuperación y el cambio a base restaurada en otro equipo, con ventana y autorización compartidas.
- [ ] Documento de seguridad y codificación.
- [ ] Documento de pruebas.
- [ ] Capacitación breve a la administración.
- [ ] Entrega del repositorio y respaldos.

---

## 10. Plan de pruebas

| Tipo | Qué se prueba | Herramienta |
|---|---|---|
| Unitarias | Reglas de dominio, cálculos, validaciones. | xUnit / FluentAssertions. |
| Aplicación | Casos de uso con repositorios simulados. | xUnit + mocks. |
| Integración | API + PostgreSQL real o base de prueba. | `WebApplicationFactory`, Npgsql. |
| Concurrencia | Préstamos y stock simultáneos. | Pruebas paralelas. |
| Seguridad | Roles, sesión, approvals, archivos. | Pruebas de autorización. |
| Importación | Excel real, errores, rollback. | Archivos de prueba. |
| Respaldos | Generar, verificar, restaurar. | `pg_dump`/`pg_restore`. |
| UI | Flujos principales y accesibilidad. | Pruebas manuales guiadas. |

**Datos de prueba:** 369 productos reales, 17 áreas, usuarios Administrador/Asistente, proveedores y compras de ejemplo.

---

## 11. Plan de commits

| Momento | Mensaje sugerido |
|---|---|
| Solución creada | `chore(sln): crear estructura base de proyectos` |
| Configuración | `chore: configurar estilo y advertencias` |
| Base regularizada | `db: regularizar esquema ejecutable` |
| Semilla | `db(seed): catálogos y áreas iniciales` |
| Dominio | `feat(domain): entidades y reglas` |
| Persistencia | `feat(infra): DbContext y repositorios` |
| Auth | `feat(auth): login y sesión única` |
| Permisos | `feat(auth): roles y aprobaciones` |
| Usuarios | `feat(usuarios): CRUD y reglas` |
| Préstamos | `feat(prestamos): registro, aprobación y devolución` |
| Bajas | `feat(bajas): baja física/lógica` |
| Importación | `feat(importacion): Excel transaccional` |
| Respaldos | `feat(respaldos): generar y restaurar` |
| Integración | `test: pruebas de aceptación` |

---

## 12. Estimación preliminar

> Estimación de esfuerzo, ajustable según disponibilidad y retroalimentación. No representa fechas comprometidas.

| Fase | Esfuerzo estimado |
|---|---|
| Fase 0 — Preparación | 3–5 días |
| Fase 1 — Base transversal | 5–8 días |
| Fases 2 y 3 — Módulos funcionales e indicadores | Por reestimar según dependencias y trabajo paralelo. |
| Fase 4 — Integración y aceptación | 5–8 días |
| Fase 5 — Entrega | 3–5 días |

A y B pueden avanzar en actividades independientes según la matriz. Validar cada paso antes de solicitar aprobación del siguiente.

---

## 13. Dependencias y riesgos del plan

### Trabajo paralelo

Las actividades sin número propio se mantienen dentro de las fases existentes. Los acuerdos previos se registran en los [contratos transversales](01_Contexto_Y_Arquitectura.md#93-contratos-compartidos). El diseño visual común y el análisis de 1.5 pueden comenzar en paralelo con 1.3.2. Cada integración funcional espera a que estén disponibles sus dependencias.

| Frente | Persona A | Persona B | Dependencia de integración |
|---|---|---|---|
| Base transversal | Diseño visual común y componentes WPF, configuración del cliente HTTP y análisis de 1.5. | Retomar 1.3.2 y continuar hasta 1.3.10. Preparar 1.4 conforme avance la base de sesión. | A y B acuerdan sesión, errores y navegación. La auditoría con actor real depende de la identidad de B. Las pantallas autenticadas usan el cliente HTTP y los recursos comunes de A. |
| Datos maestros | Catálogos, áreas, productos, códigos de barras y proveedores. | Usuarios, permisos y trabajadores. | Identificadores, consultas y políticas comunes. Trabajadores de B habilitan el flujo de movimientos de A cuando corresponde. |
| Operaciones | Compras, inventario, movimientos y alertas. | Préstamos, devoluciones, bajas e importación Excel. | Los flujos de B requieren catálogo y productos de A. Los efectos de aprobación de ambos utilizan 1.4 y la auditoría de A. A y B validan juntos stock y disponibilidad concurrentes. |
| Información | Dashboard e indicadores de compras, consumo e inventario. | Indicadores administrativos, de préstamos y bajas. Infraestructura común para exportar Excel. | Los indicadores consumen datos de operaciones validadas. La exportación de A depende de la interfaz común de B. |
| Despliegue y recuperación | Descubrimiento automático del servidor e instalador del cliente. | Respaldos y restauración, instalador del servidor y recuperación. | A y B acuerdan HTTPS, identidad del servidor y configuración manual. Prueban juntos instalación sin Internet, cambio de IP y recuperación en otro equipo. |

La coordinación de privilegios, las pruebas de concurrencia y LAN, la integración, la aceptación y la entrega son compartidas. Cada persona mantiene sus pruebas y documenta su avance. Los PR hacia `develop` registran dependencias, cambios compartidos y verificación de los contratos afectados. El descubrimiento automático y la verificación en solo lectura del historial de EF Core permanecen pendientes.

### Riesgos registrados

| Dependencia / riesgo | Mitigación |
|---|---|
| Préstamos y bajas dependen de productos. | Datos semilla y contratos acordados; pruebas con productos de ejemplo. |
| Credenciales de PostgreSQL. | Variables de entorno y base local de desarrollo. |
| Script de base no ejecutable. | Mitigado en el Paso 0.3: `database/01_schema.sql` se probó desde cero y es idempotente. |
| Baja física de 48 horas (desviación del Alcance). | Mantener 48 horas configurable; actualizar el Alcance y CA-05. |
| Hora 17:30 (desviación del Alcance). | Mantener 17:30 configurable; actualizar RF-22; solo el presidente la cambia. |
| Documentos por ruta. | Usar ruta UNC, validar carpeta raíz, verificar existencia, marcar `NO_ENCONTRADO` y permitir actualizar la ruta; no borrar el registro. |
| Cuenta del presidente ausente. | Crear y marcar la cuenta; documentar que sin ella no se cambia la hora desde la app. |
| Modo solo lectura de aplicación. | Bloquear en la API; no entregar credenciales de PostgreSQL a los usuarios. |
| Respaldos. | Probar restauración, no solo generación. |
| Falta de nombres reales de usuarios. | Semilla con administrador temporal y actualización posterior. |
| Logo pendiente. | Placeholder textual hasta recibir SVG/PNG. |
