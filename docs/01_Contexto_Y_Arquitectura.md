# RERUM — Contexto, alcance y arquitectura

**Proyecto:** RERUM — Sistema de inventario del Conjunto Habitacional Dos Hemisferios  
**Repositorio:** `https://github.com/Eihr404/RERUM.git`  
**Rama de trabajo:** `feature/base-documentacion` (desde `develop`)  
**Versión del documento:** 1.0 — borrador para revisión  
**Fecha:** 2026-12-04

> Este documento no contiene código de aplicación. Describe el contexto, las reglas de negocio confirmadas, la arquitectura, el modelo de datos y la división de trabajo. Las decisiones marcadas **CONFIRMADO** provienen de la conversación con la administración y de los documentos del proyecto. Las marcadas **POR CONFIRMAR** siguen abiertas y no deben implementarse por suposición.

---

## 1. Resumen ejecutivo

RERUM es una aplicación de escritorio para Windows que administra el inventario del Conjunto Habitacional Dos Hemisferios. El sistema controla productos consumibles y activos, compras, movimientos, préstamos, devoluciones, bajas, alertas, indicadores, importación desde Excel y respaldos de la base de datos.

La solución es **cliente-servidor dentro de la red local**:

- **Cliente de escritorio:** WPF sobre .NET, con patrón MVVM y componentes reutilizables.
- **Servidor de aplicación:** API ASP.NET Core.
- **Base de datos:** PostgreSQL 17.
- **Archivos:** imágenes de producto, documentos adjuntos y respaldos se guardan en el servidor; el cliente accede a través de la API.

No depende de Internet. El servidor central es el único punto de verdad; las computadoras cliente se conectan por la red local.

---

## 2. Fuentes de verdad

| Fuente | Uso en este proyecto |
|---|---|
| `Material/Acta de Constitución RERUM.docx` | Marco formal, interesados, fechas y alcance general. |
| `Material/DeclaracionAlcanceRerum.txt` | Requisitos funcionales RF-01 a RF-35, criterios de aceptación y límites. |
| `Material/ConversacionDivision.txt` | Razonamiento de arquitectura y división de trabajo entre Persona A y Persona B. |
| `Material/basededatosnueva.txt` | Script de base de datos vigente; reemplazó al anterior e incorpora `DOCUMENTO_MOV`. |
| `Material/RERUM EN POSTGRESQL.txt` | Apoyo de roles y diagrama; contiene contraseñas de demostración que **no** deben reutilizarse. |
| `Inventario Fisico 2026 (Para codificar).xlsx`, hoja `Inventario Fisico (2)` | Datos reales de los 369 productos; columna F como código definitivo. |
| `Material/diseño/index.css` y `App.tsx` | Referencia visual: paleta, barra lateral, tipografía y pantallas. No es código de producción. |
| `Material/diseño/login_diseño_descripcion.txt` | Descripción del login y su paleta. |
| `docs/EstructuraProyecto.txt` | Estructura acordada de la solución. |

**Regla de trabajo:** si un dato no está en estas fuentes o en una decisión confirmada, queda como **POR CONFIRMAR**; no se inventa.

---

## 3. Objetivo y alcance

### 3.1 Objetivo

Centralizar el inventario del conjunto habitacional en una base de datos única, con trazabilidad de quién registra, quién autoriza y cuándo ocurre cada operación, evitando pérdidas, duplicados y préstamos sin control.

### 3.2 Módulos incluidos

1. Autenticación y usuarios.
2. Productos.
3. Inventario y movimientos.
4. Proveedores.
5. Compras.
6. Préstamos y devoluciones.
7. Bajas de activos.
8. Alertas de stock mínimo.
9. Indicadores y reportes exportables a Excel.
10. Importación desde Excel.
11. Respaldos y restauración.

### 3.3 Fuera de alcance

- Aplicación web o móvil.
- Generación de reportes PDF.
- Funcionamiento fuera de la red local o dependiente de Internet.
- Administración continua de servidores, equipos o respaldos por parte del equipo estudiantil.
- Importación de plantillas de terceros no acordadas; primero se trabaja con el Excel real.

---

## 4. Actores, roles y permisos

### 4.1 Roles confirmados

La base de datos define dos roles: `r_admin` y `r_asistente`. La aplicación usa esos mismos nombres en `ADMINISTRACION.ROL_DB`.

| Rol | Descripción | Puede |
|---|---|---|
| **Administrador** (`r_admin`) | Responsable del sistema. | Todo: usuarios, productos, categorías/áreas, proveedores, compras, movimientos, préstamos, bajas, importación, respaldos y aprobaciones. |
| **Asistente** (`r_asistente`) | Operación habitual con vistas limitadas. | Movimientos de consumibles, reposición de stock de productos existentes y préstamos. Todo queda **pendiente de aprobación** de un administrador. |

**Decisión confirmada:** no se implementa el rol `Auditor` de solo lectura que menciona la Declaración de Alcance. El Asistente tiene vistas limitadas y no puede borrar; la aprobación y la auditoría cubren la necesidad de control. Esta desviación se documenta en la sección 10.

### 4.2 Matriz de permisos

| Acción | Administrador | Asistente |
|---|---:|---:|
| Iniciar sesión | Sí | Sí |
| Gestionar usuarios | Sí | No |
| Crear producto nuevo | Sí | No |
| Editar producto | Sí | No |
| Reponer stock de producto existente | Sí | Sí, pendiente de aprobación |
| Registrar movimiento de consumible | Sí | Sí, pendiente de aprobación |
| Registrar préstamo | Sí | Sí, pendiente de aprobación |
| Registrar devolución | Sí | Sí, pendiente de aprobación |
| Dar de baja | Sí | No |
| Gestionar categorías/áreas | Sí | No (ni siquiera ve la pantalla) |
| Gestionar proveedores | Sí | No |
| Registrar compra | Sí | No |
| Aprobar o rechazar una operación | Sí | No |
| Ver indicadores | Sí | Sí, con alcance limitado |
| Importar Excel | Sí | No |
| Generar/restaurar respaldos | Sí | No |
| Ver auditoría | Sí | No |

### 4.3 Flujo de aprobación

Toda operación creada por un Asistente queda en estado **PENDIENTE**. Un Administrador la revisa y la **APRUEBA** o **RECHAZA**.

Se conservan siempre:

- `ID_ADMIN`: usuario que registra o solicita la operación.
- `ID_AUTORIZA`: usuario administrador que aprueba o rechaza.
- `ESTADO_APROBACION`: `PENDIENTE`, `APROBADA` o `RECHAZADA`.
- `FECHA_HORA_SOLICITUD`, `FECHA_HORA_AUTORIZACION`.
- `MOTIVO_RECHAZO`, cuando corresponda.

Una operación rechazada no modifica stock ni disponibilidad. Una operación aprobada se aplica en una transacción.

### 4.4 Sesión única

Cada usuario puede mantener **una sola sesión activa** desde una computadora a la vez (RF-01.1). Si intenta iniciar sesión en otro equipo:

- la segunda sesión se bloquea, y
- el Administrador puede cerrar la sesión anterior de forma controlada.

La sesión se registra en `SESION_USUARIO` con token, equipo, dirección IP, última actividad y estado.

---

## 5. Reglas de negocio

Las reglas con **fuente escrita** provienen de la Declaración de Alcance, del script de base de datos o de `docs/EstructuraProyecto.txt`. Las marcadas **POR CONFIRMAR** son propuestas de diseño y no deben implementarse como si fueran decisiones cerradas.

| # | Regla | Decisión | Estado |
|---|---|---|---|
| 1 | Stock no negativo | Toda operación que descuente stock se valida y se ejecuta en transacción con bloqueo. Si el saldo queda negativo, se rechaza. | Fuente escrita |
| 2 | Entradas por compra | Un producto nuevo solo puede ingresar mediante una compra. El Asistente no crea productos. | Decisión de la administración |
| 3 | Reposición de existentes | El Asistente puede reponer stock de un producto ya existente escaneando el código interno, el código de proveedor o ingresándolo manualmente. El mecanismo exacto (ajuste directo aprobado o compra aprobada) está **por confirmar**. | POR CONFIRMAR |
| 4 | Producto inexistente | Si el código no existe, no se puede reponer; se debe registrar una compra y crear el producto (Administrador). | Decisión de la administración |
| 5 | Préstamos | Solo de activos, nunca de consumibles. La hora prevista de devolución por defecto es **17:00**, salvo que se registre otra fecha y hora (RF-22). La nota del presidente sobre las 17:30 está **por confirmar**. | Fuente escrita |
| 6 | Préstamos simultáneos | Un activo no puede estar en dos préstamos abiertos a la vez. | Fuente escrita |
| 7 | Devoluciones | El préstamo permanece pendiente hasta que se registre la devolución. Se distinguen pendientes, atrasados y finalizados. | Fuente escrita |
| 8 | Baja física | El Administrador puede eliminar físicamente un producto solo dentro de los **7 días calendario** posteriores a su registro y solo si no tiene movimientos, compras, préstamos ni relaciones que deban conservarse (RF-09, RF-23, CA-05). | Fuente escrita |
| 9 | Baja lógica | Pasados los 7 días, o si existen relaciones, solo se permite baja lógica: el producto queda inactivo y su historial se conserva. | Fuente escrita |
| 10 | Asistente y bajas | El Asistente no puede dar de baja. | Decisión de la administración |
| 11 | Códigos de barras | Se conserva el código de la columna F del Excel. Se admiten dos códigos: el interno y el del proveedor. Las etiquetas se generan en Code 128; el Code 39 histórico se acepta como referencia. | Decisión de la administración |
| 12 | Archivos adjuntos | Movimientos y préstamos podrían tener archivos de evidencia (actas, comprobantes). La nota “Ruta Campos… en conjunto con archivos” no está aclarada. | POR CONFIRMAR |
| 13 | Respaldos | El nombre del archivo de respaldo incluiría fecha y hora exactas para poder ordenarlos. La nota “aumentar hora en respaldos” no está aclarada. | POR CONFIRMAR |
| 14 | Alertas | Se basan en `STOCK_MINIMO`. El plazo de entrega del proveedor (`LEAD_TIME_DIAS`) es opcional; si está configurado, puede usarse para anticipar la alerta. | Propuesta de diseño |
| 15 | Reportes | Se exportan a Excel. No se generan PDF. | Fuente escrita |
| 16 | Imágenes | Cada producto puede tener una imagen subida al servidor; si falta, se muestra un placeholder. | Decisión de la administración |
| 17 | Sin Internet | La operación completa funciona en la red local. | Fuente escrita |
| 18 | Auditoría | Toda operación sensible registra usuario, fecha, acción, entidad y valores anteriores/nuevos. | Propuesta de diseño |

> **Nota sobre la baja física:** la Declaración de Alcance (RF-09, RF-23, CA-05) y `docs/EstructuraProyecto.txt` fijan **7 días calendario**. La conversación con la administración mencionó un plazo menor, pero no quedó registrado con un valor definitivo; por eso el documento trabaja con 7 días y deja el plazo como valor configurable. Cualquier cambio debe confirmarse antes de implementarlo. La nota “5 administrativos 5 y 30” tampoco se interpreta como 17:30: la fuente escrita dice 17:00.

---

## 6. Arquitectura

### 6.1 Vista general

```text
┌─────────────────────────────┐        LAN (HTTP/HTTPS)        ┌─────────────────────────────┐
│  Cliente WPF (Windows)      │  ───────────────────────────▶  │  Servidor ASP.NET Core API  │
│  MVVM + componentes         │                                │  Autenticación, reglas,     │
│  Sin acceso directo a BD    │  ◀───────────────────────────  │  validación, auditoría      │
└─────────────────────────────┘                                └──────────────┬──────────────┘
                                                                              │ EF Core / Npgsql
                                                                              ▼
                                                                 ┌─────────────────────────────┐
                                                                 │  PostgreSQL 17              │
                                                                 │  Datos + historial          │
                                                                 └─────────────────────────────┘
                                                                              │
                                                                              ▼
                                                                 ┌─────────────────────────────┐
                                                                 │  Archivos en el servidor    │
                                                                 │  Imágenes, adjuntos,        │
                                                                 │  respaldos                  │
                                                                 └─────────────────────────────┘
```

### 6.2 Proyectos de la solución

| Proyecto | Responsabilidad |
|---|---|
| `Rerum.Domain` | Entidades, value objects y reglas invariantes: stock no negativo, baja física en 7 días configurable, préstamo a las 17:00, estados. |
| `Rerum.Application` | Casos de uso, servicios de aplicación, validaciones, interfaces de repositorios y unidad de trabajo. Una carpeta por módulo. |
| `Rerum.Infrastructure` | EF Core/Npgsql, configuraciones por entidad, repositorios, seguridad, hash de contraseñas, importación Excel, archivos y respaldos. |
| `Rerum.Contracts` | DTOs, requests, responses, enums y contratos compartidos entre servidor y escritorio. |
| `Rerum.Server` | API ASP.NET Core, autenticación, autorización, sesión única, endpoints, middleware de errores y auditoría. |
| `Rerum.Desktop` | WPF, MVVM, `Modules/<Modulo>/{Views,ViewModels}`, estilos, componentes reutilizables y accesibilidad. |
| `tests/` | Pruebas unitarias, de aplicación, de integración y de concurrencia. |
| `database/` | Script base, migraciones, datos semilla, roles y scripts de respaldo/restauración. |
| `installer/` | Instaladores del servidor y del cliente. |
| `docs/` | Gestión, requisitos, diseño, pruebas, manuales y entrega. |

### 6.3 Reglas de dependencia

```text
Domain  ◀── Application  ◀── Infrastructure
   ▲              ▲                ▲
   └──────────────┴────────────────┘
                  │
              Server / Desktop
                  │
              Contracts
```

- `Domain` no depende de nadie.
- `Application` depende de `Domain`.
- `Infrastructure` implementa interfaces de `Application` y usa `Domain`.
- `Server` y `Desktop` dependen de `Application` y `Contracts`; no acceden directamente a la base de datos.
- El escritorio nunca ejecuta SQL ni conoce la cadena de conexión.

### 6.4 Despliegue

- **Servidor:** una computadora con PostgreSQL 17 y el servicio de API. IP fija o reserva DHCP; nombre local sugerido `inventario.local`.
- **Clientes:** WPF instalado en cada computadora administrativa; se conectan a la API por la LAN.
- **Archivos:** carpeta de datos del servidor para imágenes y documentos; carpeta de respaldos separada (otro disco o equipo si es posible).
- **Sin Internet:** no se usan servicios en la nube, CDN ni autenticación externa.

### 6.5 Por qué WPF y no web

El Acta y la Declaración de Alcance definen una aplicación de escritorio en C#. La conversación de división confirma ASP.NET Core API + WPF con MVVM. El prototipo `App.tsx` es una referencia visual, no la tecnología de producción.

### 6.6 Requisitos no funcionales

| Requisito | Decisión |
|---|---|
| Concurrencia | Transacciones y bloqueos para evitar stock negativo, movimientos duplicados o préstamos simultáneos. |
| Seguridad | Hash de contraseñas, sesión única, roles, aprobación, auditoría y mínimo privilegio en la base de datos. |
| Respaldos | `pg_dump` programado o manual, nombre con fecha y hora, verificación y restauración documentada. |
| Accesibilidad | Tipografía grande, escalado de fuente, alto contraste, navegación por teclado y etiquetas accesibles. |
| Rendimiento | Respuestas ágiles en LAN para 369 productos iniciales y crecimiento moderado. |
| Disponibilidad | Servidor central con UPS recomendado; respaldos frecuentes. |
| Mantenibilidad | Arquitectura por capas, módulos aislados, pruebas y convenciones documentadas. |

---

## 7. Modelo de datos

### 7.1 Esquema vigente

El script `database/RERUM-script-BaseDeDatos.txt` (versión `basededatosnueva.txt`) contiene las siguientes tablas:

| Tabla | Propósito |
|---|---|
| `ADMINISTRACION` | Usuarios de la aplicación (administradores y asistentes), credenciales y rol. |
| `AREA_PROV` | Área o rubro del proveedor. |
| `AREA_TRABAJO` | Área o puesto de los trabajadores. |
| `BAJA` | Registro de bajas de productos. |
| `CATEGORIA_AREA` | Categoría o área del producto. |
| `COMPRA` | Cabecera de compra; medio de ingreso de productos. |
| `DETALLE_COMPRA` | Líneas de producto de una compra. |
| `DOCUMENTO_MOV` | Ruta de documentos firmados asociados a un movimiento. |
| `ESTADO_PRESTAMO` | Catálogo de estados del préstamo. |
| `FECHA` | Fechas de adquisición, fabricación y caducidad del producto. |
| `MEDIDA` | Unidades de medida. |
| `MEDI_D_PROD` | Relación producto–medida. |
| `MOVIMIENTO` | Salidas de productos consumibles. |
| `PRESTAMO` | Cabecera de préstamo de activos. |
| `PREST_D_PRODUC` | Activos incluidos en un préstamo. |
| `PRODUCTO` | Producto o activo, con stock, estado, imagen y tipo. |
| `PRODU_COD_PROV` | Códigos de barras de proveedor asociados a un producto. |
| `PROVEEDOR` | Proveedores. |
| `SAL_D_PROD` | Productos incluidos en un movimiento. |
| `TALLA` | Catálogo de tallas. |
| `TALLA_PRODUCTO` | Relación producto–talla. |
| `TRABAJADORES` | Personas que pueden recibir préstamos o movimientos. |

### 7.2 Brechas detectadas y regularización aprobada

La administración aprobó **conservar las tablas** y corregir/agregar lo mínimo. Las brechas principales son:

| Brecha | Corrección |
|---|---|
| El script no se ejecuta desde cero: `DROP INDEX` sin `IF EXISTS`, orden incorrecto de `DROP TABLE`, índices vacíos. | Reescribir el DDL de forma idempotente y ordenada; completar índices. |
| `MOVIMIENTO` no guarda cantidad por producto (`SAL_D_PROD` solo tiene el código). | Agregar `SAL_D_PROD.CANTIDAD`; el total de `MOVIMIENTO` se deriva. |
| Fechas de hora son `DATE` y pierden la hora. | Cambiar a `TIMESTAMPTZ` en eventos; mantener `DATE` solo para fechas sin hora. |
| No existe flujo de aprobación. | Agregar `ID_AUTORIZA`, `ESTADO_APROBACION`, fechas y motivo en `MOVIMIENTO`, `PRESTAMO`, `BAJA` y `COMPRA`. |
| No hay sesión única ni auditoría. | Crear `SESION_USUARIO` y `AUDITORIA`. |
| No hay fecha de alta, estado de disponibilidad ni tipo de baja. | Agregar `PRODUCTO.FECHA_REGISTRO`, `PRODUCTO.ESTADO` y `BAJA.TIPO_BAJA`. |
| PKs sin secuencia y FKs/unique incompletas. | Identity/secuencias y constraints. |
| Stock sin garantía transaccional. | Actualizar `CANTIDAD_ACTUAL` en transacción con bloqueo; historial en compras y salidas. |
| `DOCUMENTO_MOV` solo cubre movimientos. | Extender a un `DOCUMENTO` que cubra movimientos y préstamos. |

### 7.3 Cambios aprobados al esquema

Estos cambios se implementarán en una migración/regularización; no se rediseña la base desde cero.

#### 7.3.1 Identidad y DDL

- PKs `INT4` con `GENERATED BY DEFAULT AS IDENTITY` o secuencias equivalentes.
- `DROP TABLE IF EXISTS ... CASCADE` en orden inverso a las dependencias, o recreación controlada del esquema.
- Índices completos; eliminar las definiciones vacías.
- Nombres de constraints estables y documentados.

#### 7.3.2 Tablas nuevas

**`SESION_USUARIO`**

| Columna | Tipo | Nota |
|---|---|---|
| `ID_SESION` | `UUID` / `INT4` | PK. |
| `ID_ADMIN` | `INT4` | FK a `ADMINISTRACION`. |
| `TOKEN_HASH` | `VARCHAR(255)` | Nunca se guarda el token en claro. |
| `EQUIPO` | `VARCHAR(100)` | Nombre del equipo cliente. |
| `DIRECCION_IP` | `VARCHAR(45)` | IPv4/IPv6. |
| `FECHA_INICIO` | `TIMESTAMPTZ` | Inicio de sesión. |
| `ULTIMA_ACTIVIDAD` | `TIMESTAMPTZ` | Para expiración por inactividad. |
| `FECHA_FIN` | `TIMESTAMPTZ` | Cierre o revocación. |
| `ESTADO` | `VARCHAR(20)` | `ACTIVA`, `CERRADA`, `REVOCADA`. |

Regla: índice único parcial sobre `ID_ADMIN` cuando `ESTADO = 'ACTIVA'`.

**`AUDITORIA`**

| Columna | Tipo | Nota |
|---|---|---|
| `ID_AUDITORIA` | `BIGINT` / `INT4` | PK. |
| `ID_ADMIN` | `INT4` | Usuario que ejecuta; puede ser nulo para procesos del sistema. |
| `ACCION` | `VARCHAR(50)` | `CREAR`, `EDITAR`, `APROBAR`, `RECHAZAR`, `ELIMINAR`, `LOGIN`, etc. |
| `ENTIDAD` | `VARCHAR(50)` | Tabla o módulo afectado. |
| `ID_ENTIDAD` | `VARCHAR(100)` | Clave del registro. |
| `DATOS_ANTES` | `JSONB` | Estado anterior. |
| `DATOS_DESPUES` | `JSONB` | Estado nuevo. |
| `FECHA_HORA` | `TIMESTAMPTZ` | Momento. |
| `DIRECCION_IP` | `VARCHAR(45)` | Equipo solicitante. |
| `EQUIPO` | `VARCHAR(100)` | Nombre del cliente. |

**`DOCUMENTO`** (reemplaza/absorbe `DOCUMENTO_MOV`)

| Columna | Tipo | Nota |
|---|---|---|
| `ID_DOCUMENTO` | `INT4` | PK. |
| `ID_MOVIMIENTO` | `INT` | FK nullable a `MOVIMIENTO`. |
| `ID_PRESTAMO` | `INT4` | FK nullable a `PRESTAMO`. |
| `NOMBRE_ARCHIVO` | `VARCHAR(255)` | Nombre original. |
| `RUTA` | `TEXT` | Ruta relativa en el servidor. |
| `TIPO_MIME` | `VARCHAR(100)` | `application/pdf`, `image/png`, etc. |
| `TAMANO_BYTES` | `BIGINT` | Tamaño. |
| `FECHA_SUBIDA` | `TIMESTAMPTZ` | Fecha y hora. |
| `ID_ADMIN` | `INT4` | Usuario que adjunta. |

Regla: exactamente uno de `ID_MOVIMIENTO` o `ID_PRESTAMO` debe estar presente.

**`RESPALDO`** (opcional, recomendado)

| Columna | Tipo | Nota |
|---|---|---|
| `ID_RESPALDO` | `INT4` | PK. |
| `NOMBRE_ARCHIVO` | `VARCHAR(255)` | Incluye fecha y hora. |
| `RUTA` | `TEXT` | Ubicación en el servidor. |
| `FECHA_HORA` | `TIMESTAMPTZ` | Generación. |
| `TAMANO_BYTES` | `BIGINT` | Tamaño. |
| `ID_ADMIN` | `INT4` | Usuario que lo generó. |
| `VERIFICADO` | `BOOLEAN` | Si se comprobó la restauración. |

**`IMPORTACION`** (opcional, recomendado)

| Columna | Tipo | Nota |
|---|---|---|
| `ID_IMPORTACION` | `INT4` | PK. |
| `NOMBRE_ARCHIVO` | `VARCHAR(255)` | Archivo Excel. |
| `FECHA_HORA` | `TIMESTAMPTZ` | Ejecución. |
| `ID_ADMIN` | `INT4` | Usuario. |
| `FILAS_TOTALES` | `INT4` | Filas leídas. |
| `FILAS_OK` | `INT4` | Importadas. |
| `FILAS_ERROR` | `INT4` | Con error. |
| `DETALLE_ERRORES` | `JSONB` | Lista de errores. |
| `ESTADO` | `VARCHAR(20)` | `COMPLETADA`, `CON_ERRORES`, `FALLIDA`. |

#### 7.3.3 Cambios en tablas existentes

**`ADMINISTRACION`**

- `ROL_DB` con `CHECK (ROL_DB IN ('r_admin','r_asistente'))`.
- `ESTADO_ADMIN` con valor por defecto `TRUE`.
- `ULTIMO_ACCESO TIMESTAMPTZ`.
- `DEBE_CAMBIAR_PASSWORD BOOLEAN DEFAULT TRUE`.
- `INTENTOS_FALLIDOS INT DEFAULT 0`.
- `BLOQUEADO_HASTA TIMESTAMPTZ`.

**`PRODUCTO`**

- `FECHA_REGISTRO TIMESTAMPTZ NOT NULL DEFAULT now()`.
- `ESTADO VARCHAR(20) NOT NULL DEFAULT 'DISPONIBLE'` con `CHECK (ESTADO IN ('DISPONIBLE','PRESTADO','BAJA','MANTENIMIENTO'))`.
- `IMAGEN VARCHAR(500)` (ruta relativa; no `CHAR(254)`).
- `LEAD_TIME_DIAS INT NULL` (opcional; días de entrega del proveedor).
- `TIPO` con catálogo claro: `TRUE` = consumible, `FALSE` = activo. Documentar y validar.
- `ESTADO_OPERATIVO` con catálogo: `BUENO`, `REGULAR`, `MALO`, `FUERA_DE_SERVICIO`.
- Índice por `PROD_NOMBRE`, `ID_CATEGORIA`, `ESTADO`.

**`SAL_D_PROD`**

- `CANTIDAD DECIMAL(10,2) NOT NULL CHECK (CANTIDAD > 0)`.
- PK compuesta `(ID_MOVIMIENTO, CODIGO_BARRAS)`.

**`MOVIMIENTO`**

- `FECHA_HORA TIMESTAMPTZ NOT NULL`.
- `ID_AUTORIZA INT4 NULL` FK a `ADMINISTRACION`.
- `ESTADO_APROBACION VARCHAR(20) NOT NULL DEFAULT 'PENDIENTE'` con `CHECK`.
- `FECHA_HORA_SOLICITUD TIMESTAMPTZ NOT NULL DEFAULT now()`.
- `FECHA_HORA_AUTORIZACION TIMESTAMPTZ NULL`.
- `MOTIVO_RECHAZO TEXT NULL`.
- `MOV_CANTIDAD` se conserva como total derivado o se recalcula; no es la fuente de verdad.

**`PRESTAMO`**

- `FECHA_HORA_SALIDA`, `FECHA_HORA_LIMITE`, `FECHA_HORA_DEVOLUCION` a `TIMESTAMPTZ`.
- `FECHA_HORA_LIMITE` por defecto a las **17:00** del día de salida.
- Unificar el estado: usar `ID_ESTADO` (catálogo) y eliminar la duplicidad `ESTADO_PRESTAMO` o mantenerla solo como valor calculado.
- `ID_AUTORIZA`, `ESTADO_APROBACION`, `FECHA_HORA_SOLICITUD`, `FECHA_HORA_AUTORIZACION`, `MOTIVO_RECHAZO`.
- `PREST_D_PRODUC` con PK `(ID_PRESTAMO, CODIGO_BARRAS)`.
- Si un préstamo puede incluir varias unidades del mismo código, agregar `CANTIDAD`; para activos unitarios, cada código es una fila.

**`BAJA`**

- `FECHA_BAJA TIMESTAMPTZ NOT NULL`.
- `TIPO_BAJA VARCHAR(10) NOT NULL` con `CHECK (TIPO_BAJA IN ('FISICA','LOGICA'))`.
- `ID_AUTORIZA INT4 NULL`, `ESTADO_APROBACION`, fechas y motivo de rechazo.
- `CODIGO_BARRAS` nullable para permitir la baja física; agregar `CODIGO_BARRAS_SNAPSHOT VARCHAR(50) NOT NULL` y `NOMBRE_PRODUCTO_SNAPSHOT VARCHAR(300) NOT NULL` para conservar el historial.
- `FECHA_REGISTRO_PRODUCTO TIMESTAMPTZ` o consulta a `PRODUCTO.FECHA_REGISTRO` al validar.

**`COMPRA`**

- `FECHA` se mantiene como fecha de compra; agregar `FECHA_HORA_SOLICITUD` y `FECHA_HORA_AUTORIZACION`.
- `ESTADO_COMPRA VARCHAR(20) NOT NULL DEFAULT 'PENDIENTE'` con `CHECK (ESTADO_COMPRA IN ('PENDIENTE','APROBADA','RECHAZADA','ANULADA'))`.
- FK de `ID_AUTORIZA` a `ADMINISTRACION`.

**`DETALLE_COMPRA`**

- `CODIGO_BARRAS NOT NULL`.
- `DET_COMP_CANTIDAD CHECK (DET_COMP_CANTIDAD > 0)`.
- `PRECIO_UNITARIO CHECK (PRECIO_UNITARIO >= 0)`.
- `DET_COMP_MONTO` calculado o validado contra cantidad × precio.

**`CATEGORIA_AREA`**

- `NOMBRE_AREA` único.
- `CODIGO_PREFIJO VARCHAR(10) UNIQUE` para generar códigos nuevos (por ejemplo `SL1`, `BM4`).
- Se conserva como una sola clasificación **Categoría/Área**; el Excel aporta las áreas.

**`PRODU_COD_PROV`**

- `CODIGO_BARRAS` no nulo y con FK.
- Índice por `CODIGO_BARRAS`.
- Se admite más de un código de proveedor por producto.

**`PROVEEDOR`**

- `CODIGO_PROVEEDOR` único.
- `LEAD_TIME_DIAS INT NULL` opcional, si se decide manejarlo por proveedor.

**Tablas de intersección**

- `MEDI_D_PROD`, `PREST_D_PRODUC`, `SAL_D_PROD` y `TALLA_PRODUCTO` con PK, `NOT NULL` y FKs completas.

#### 7.3.4 Zona horaria y fechas

- Los eventos se guardan en `TIMESTAMPTZ` (UTC en la base).
- La aplicación muestra y calcula en `America/Guayaquil` (UTC-5).
- Las fechas sin hora (adquisición, fabricación, caducidad) pueden seguir en `DATE`.
- La hora límite de préstamo se calcula a las **17:00** locales del día de salida.

#### 7.3.5 Regla de baja física

La validación se hace en el servidor, dentro de una transacción:

1. El usuario debe ser Administrador.
2. `now() - PRODUCTO.FECHA_REGISTRO <= BAJA_FISICA_DIAS` (por defecto 7).
3. El producto no debe tener compras, movimientos, préstamos ni otras relaciones que deban conservarse.
4. Si se permite, se registra la baja con `TIPO_BAJA='FISICA'`, se guarda el snapshot y se elimina el producto.
5. Si no se permite, se registra `TIPO_BAJA='LOGICA'` y el producto pasa a `ESTADO='BAJA'`.

`BAJA_FISICA_DIAS=0` desactiva la baja física; en ese caso todo es lógico.

### 7.4 Mapeo del Excel real

Archivo: `Inventario Fisico 2026 (Para codificar).xlsx`, hoja `Inventario Fisico (2)`.

| Columna Excel | Campo destino | Regla |
|---|---|---|
| A — ID | `PRODUCTO.ID_EXCEL` (nuevo, opcional) | Conservar para trazabilidad de la importación. |
| B — CANTIDAD | `PRODUCTO.CANTIDAD_ACTUAL` | Normalizar a **1** para activos; cada fila es una unidad física. |
| C — DESCRIPCION | `PRODUCTO.PROD_NOMBRE` | Obligatorio; se conserva tal cual. |
| D — AREA | `CATEGORIA_AREA.NOMBRE_AREA` + `PRODUCTO.ID_CATEGORIA` | Crear el área si no existe. |
| E — Prefijo | `CATEGORIA_AREA.CODIGO_PREFIJO` | Validar contra el código F. |
| F — Código | `PRODUCTO.CODIGO_BARRAS` | Código definitivo y único. |
| G — Code 39 | Referencia | No es la fuente; el código F es el canónico. |
| H — Code 128 | Referencia | La fórmula del Excel está rota (`#VALUE!`); se genera la etiqueta desde F. |
| Imágenes | `PRODUCTO.IMAGEN` | El Excel no trae fotos; se suben desde la app o se usa placeholder. |

Datos confirmados:

- **369 productos** (filas 4–371).
- **369 códigos F únicos.**
- **17 áreas**; las principales: Sala 1 (72), Sala 3 (56), Sala 2 (52), Bodega Mz4 (30), Co-Administración (22), Bodega MZ9 (20), Cuarto de Monitoreo (16), Garita de Entrada (15), Secretaría (15), entre otras.
- **91 filas con cantidad mayor a 1**, casi todas sillas o mesas numeradas. Se normalizan a 1 porque cada fila es una unidad con código propio.
- Excepciones a revisar: **Energizador (3)** y **Mesa plástica 1 (2)**; si representan varias unidades, se conserva la cantidad. Por defecto se normaliza a 1.
- No hay descripciones ni áreas vacías en las filas de datos.
- No hay columna de tipo consumible/activo; la importación inicial trata todo como **activo**. El sistema permite cambiar el tipo después.

### 7.5 Calidad de datos

- Código único y no vacío.
- Descripción obligatoria.
- Área obligatoria.
- Prefijo del código coherente con el área.
- Cantidad 1 para activos; cantidad positiva para consumibles.
- No se permite stock negativo.
- No se elimina físicamente un producto con historial.
- Los códigos de proveedor se validan contra `PRODU_COD_PROV`.

---

## 8. Diseño de interfaz

### 8.1 Principios

- **Tipografía grande y legible** (“apta para personas mayores”): el prototipo usa tamaños muy pequeños; producción debe subirlos de forma significativa.
- **Todo por filtros:** listas, tablas, indicadores y reportes con filtros visibles y combinables.
- **Flexibilidad de visualización:** el usuario puede elegir columnas, ordenar y guardar vistas.
- **Sin texto redundante:** si el título ya dice qué es, no repetir una descripción larga.
- **Componentes reutilizables:** botones, campos, tablas, tarjetas, modales, badges, toasts, paginación, estados vacíos y de carga.
- **Barra lateral predefinida:** 250 px expandida, 76 px colapsada, con grupos de navegación.
- **Colores predefinidos** (paleta del prototipo).
- **Accesibilidad:** escalado de fuente (100 %, 125 %, 150 %), alto contraste, foco visible y navegación por teclado.

### 8.2 Paleta

| Variable | Color | Uso |
|---|---|---|
| `--navy` | `#142139` | Texto principal, sidebar. |
| `--navy-2` | `#1c2d4a` | Sidebar secundario. |
| `--green` | `#08af7c` | Acción principal, éxito. |
| `--green-dark` | `#07986d` | Hover de acción principal. |
| `--teal` | `#15b8b6` | Acento. |
| `--violet` | `#7657e8` | Acento secundario. |
| `--blue` | `#65a8e8` | Informativo. |
| `--text` | `#1b2435` | Texto. |
| `--muted` | `#718096` | Texto secundario. |
| `--bg` | `#f4f6f8` | Fondo. |
| `--surface` | `#ffffff` | Tarjetas y superficies. |
| `--line` | `#e4e8ee` | Bordes y separadores. |

### 8.3 Tipografía

- Fuente base: Segoe UI o equivalente del sistema, con tamaños mayores a los del prototipo.
- Títulos de pantalla: 28–32 px equivalentes.
- Títulos de sección: 22–24 px.
- Texto de tabla y formularios: 16–18 px.
- Texto secundario: 14–16 px, sin sacrificar legibilidad.
- El logo es la excepción: puede usar Nasalization y Segoe UI Historic.

### 8.4 Logo

- El logo definitivo lo entrega la administración en **SVG o PNG con fondo transparente**.
- Composición indicada: la letra **M** con **Segoe UI Historic** y el resto con **Nasalization**, al mismo tamaño visual.
- No se recrea ni se inventa el logo mientras no exista el archivo aprobado.
- No se distribuye la fuente Nasalization si su licencia no lo permite; se usa el logo como imagen/vectores.

### 8.5 Imágenes de producto

- Se suben desde la aplicación al servidor.
- Se guarda la ruta relativa en `PRODUCTO.IMAGEN`.
- Si no hay imagen, se muestra un placeholder.
- Formatos permitidos: PNG, JPG/JPEG, WEBP; tamaño máximo definido en la configuración.

### 8.6 Pantallas principales

- Inicio / panel.
- Productos.
- Inventario y movimientos.
- Préstamos y devoluciones.
- Bajas.
- Compras.
- Proveedores.
- Categorías y áreas.
- Alertas.
- Indicadores y reportes.
- Importación.
- Respaldos.
- Usuarios.
- Auditoría.
- Configuración y accesibilidad.

Cada pantalla debe respetar el rol: el Asistente no ve categorías/áreas, usuarios, auditoría, importación ni respaldos.

---

## 9. División de trabajo

La conversación de división propone que cada persona haga módulos completos de punta a punta (aplicación, servidor y escritorio) para reducir choques de archivos. La persona usuaria de este repositorio es **Persona B**.

### 9.1 Asignación

| Persona A | Persona B |
|---|---|
| Productos | Autenticación y usuarios |
| Inventario | Préstamos y devoluciones |
| Proveedores | Bajas |
| Compras | Importación Excel |
| Alertas | Respaldos y restauración |
| Apoyo en indicadores | Apoyo en indicadores |

**Compartido al final:** indicadores, integración, pruebas de aceptación, instalador, manuales y documentación de seguridad.

### 9.2 Orden recomendado para Persona B

1. Autenticación, usuarios, roles, sesión única y auditoría.
2. Base transversal de aprobaciones.
3. Préstamos y devoluciones.
4. Bajas.
5. Importación Excel.
6. Respaldos y restauración.
7. Apoyo en indicadores e integración.

La dependencia principal es que Productos (A) debe existir para probar préstamos, bajas e importación. Mientras tanto, B puede usar datos semilla y contratos acordados.

### 9.3 Contratos compartidos

- DTOs en `Rerum.Contracts`.
- Envoltorio de error uniforme: `{ codigo, mensaje, detalles }`.
- Paginación: `pagina`, `tamano`, `total`.
- Filtros por query string.
- Fechas en ISO 8601.
- Enums serializados como texto.
- Identificadores de entidad estables.

### 9.4 Archivos compartidos

Para evitar conflictos:

- `DbContext`: configuraciones por entidad en archivos separados.
- `Program.cs`: cada módulo registra sus servicios en un método propio (`AddInventario()`, `AddPrestamos()`, etc.).
- Menú principal: cada módulo agrega su entrada en un archivo de configuración de navegación.
- No editar el mismo archivo de migración al mismo tiempo; coordinar.

### 9.5 Git

- Rama estable: `develop`.
- Ramas de trabajo: `feature/<modulo>` y `fix/<tema>`.
- Commits locales frecuentes, incluso sin push, para permitir rollback.
- Push, PR y merge solo cuando un módulo completo esté terminado y probado.
- Mensajes de commit en formato claro: `feat(prestamos): ...`, `fix(bajas): ...`, `docs: ...`, `test: ...`.

---

## 10. Decisiones y desviaciones del alcance

| Tema | Alcance / versión anterior | Decisión / estado | Motivo / impacto |
|---|---|---|---|
| Rol Auditor | RF-03 pide Usuarios y Auditor de solo lectura. | Solo Administrador y Asistente. | La administración definió dos roles; el Asistente tiene vistas limitadas y no borra. Se documenta la desviación. |
| Baja física | 7 días calendario (RF-09, RF-23, CA-05). | **7 días** por ahora; el plazo queda configurable (`BAJA_FISICA_DIAS`). Un plazo menor mencionado en conversación no está confirmado. | Se respeta la fuente escrita; cualquier cambio se valida antes de implementar. |
| Hora de préstamo | 17:00 por defecto (RF-22). | **17:00** por ahora. La nota “5 administrativos 5 y 30” está **por confirmar**. | No se interpreta una nota ambigua como cambio de requisito. |
| Entradas de stock | Solo por compra. | Producto nuevo: compra. Producto existente: reposición por escaneo o manual; mecanismo **por confirmar**. | El Asistente puede reponer sin crear productos; falta definir si descuenta stock directamente o pasa por compra. |
| Archivos | No estaban en el alcance original. | **Por confirmar** si se adjuntan archivos o solo se guardan rutas. | La nota “Ruta Campos… en conjunto con archivos” no está aclarada. |
| Nombre de respaldo | Fecha. | Fecha y hora exactas (propuesta). La nota “aumentar hora en respaldos” está **por confirmar**. | Poder ordenar los respaldos por antigüedad; falta aclarar si se refiere a horario o frecuencia. |
| Categorías/áreas | El prototipo muestra ambas. | Una sola clasificación `CATEGORIA_AREA` con las áreas del Excel. | El Excel solo trae área; se evita inventar categorías. |
| Cantidad de activos | Columna B del Excel. | 1 por fila/código. | Cada activo es una unidad física con código propio. |
| Logo | JPG con fondo negro. | SVG/PNG transparente entregado por la administración. | Adaptación a sidebar claro/oscuro y licencias de fuentes. |

---

## 11. Riesgos y pendientes

| Riesgo / pendiente | Impacto | Responsable / siguiente acción |
|---|---|---|
| Credenciales de PostgreSQL no definidas. | No se puede crear la base ni ejecutar migraciones. | La administración debe entregar usuario/contraseña o autorizar la creación local. |
| Nombres reales de usuarios semilla. | No se pueden cargar usuarios definitivos. | La administración debe entregar nombres, cédulas, cargos y correos. |
| Logo en SVG/PNG transparente. | No se puede cerrar la identidad visual. | La administración debe entregar el archivo. |
| Script de base no ejecutable desde cero. | Bloquea la creación de la BD. | Regularizar el DDL antes del primer módulo. |
| Plazo de baja física (7 días vs. plazo menor mencionado). | Desviación del alcance y de CA-05. | Mantener 7 días; si la administración confirma otro valor, hacerlo configurable y documentarlo. |
| Hora de préstamo (17:00 vs. nota del presidente). | Cálculos de atrasos. | Mantener 17:00; aclarar la nota “5 administrativos 5 y 30” antes de cambiarla. |
| Zona horaria. | Cálculos de fechas y atrasos. | Usar `America/Guayaquil` y `TIMESTAMPTZ`. |
| Escáner de códigos. | Lectura de Code 128 / Code 39. | Confirmar modelo y modo teclado (HID). |
| Servidor y red. | Despliegue. | Definir IP fija, nombre local y carpeta de respaldos. |
| Contraseñas de demostración en documentos. | Riesgo de seguridad. | No reutilizarlas; rotarlas y usar secretos fuera del repositorio. |
| Licencia de Nasalization. | Distribución del logo. | Usar imagen/vectores; no empaquetar la fuente sin licencia. |
| Importación de terceros. | Alcance futuro. | Primero el Excel real; plantilla de terceros después. |

---

## 12. Criterios de aceptación

| Criterio | Módulo | Verificación |
|---|---|---|
| CA-01 | Autenticación | Login, cierre de sesión y una sola sesión activa. |
| CA-02 | Productos | Registro, edición, desactivación y código único. |
| CA-03 | Préstamos | Préstamo y devolución con responsable, fecha, hora y disponibilidad. |
| CA-04 | Bajas | Justificación e historial conservados. |
| CA-05 | Bajas | Baja física solo dentro del plazo configurado y sin relaciones; bloqueo fuera de plazo. |
| CA-06 | Alertas | Productos bajo stock mínimo. |
| CA-07 | Indicadores | Consumo y compras por producto, área y período; exportación a Excel. |
| CA-08 | Concurrencia / sesiones | Sin saldos negativos, duplicados ni sesiones simultáneas. |
| CA-09 | Respaldos | Respaldo generado con fecha/hora y restauración verificada. |

---

## 13. Glosario

- **Activo:** unidad física individual, con código propio; se presta y se devuelve.
- **Consumible:** producto que se entrega y no se reingresa; descuenta stock.
- **Reposición:** incremento de stock de un producto existente.
- **Baja lógica:** el producto queda inactivo, pero su historial se conserva.
- **Baja física:** eliminación del registro del producto; solo en el plazo y condiciones configuradas.
- **Aprobación:** revisión de una operación creada por un Asistente por parte de un Administrador.
- **Sesión única:** una cuenta no puede operar desde dos equipos a la vez.
- **Snapshot:** copia de datos clave (código, nombre) que se conserva aunque el registro original se elimine.
