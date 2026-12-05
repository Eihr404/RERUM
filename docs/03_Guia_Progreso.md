# RERUM — Guía de progreso

**Proyecto:** RERUM — Sistema de inventario del Conjunto Habitacional Dos Hemisferios  
**Documento:** Bitácora y estado del avance  
**Versión:** 1.0 — borrador para revisión  
**Fecha:** 2026-12-04  
**Rama actual:** `feature/base-documentacion` (desde `develop`)  
**Responsable de este seguimiento:** Persona B — Paula Daniela Pozo Rivera

> Esta guía es la fuente de verdad del avance real. Cada paso terminado se registra aquí con lo que se hizo y con la frase **“falta por hacer el paso X sobre …”**. Si un paso no está en esta guía, no se considera terminado.

---

## 1. Estado general

| Área | Estado | Observación |
|---|---|---|
| Documentos base | Terminados en borrador | 5 documentos creados y commiteados localmente. |
| Solución .NET | No iniciada | Solo existen carpetas con `vacio.txt`. |
| Base de datos | Script recibido, no ejecutable aún | Falta regularizar el DDL (Paso 0.3). |
| API | No iniciada | Depende del Paso 0.1. |
| Cliente WPF | No iniciado | Depende del Paso 0.1. |
| Pruebas | No iniciadas | Dependen de la solución. |
| Módulos de Persona B | No iniciados | Autenticación, préstamos, bajas, importación y respaldos. |
| Módulos de Persona A | No iniciados | Productos, inventario, proveedores, compras y alertas. |
| Push / PR | No realizado | Solo hay commits locales; no se publica hasta cerrar un módulo completo. |

---

## 2. Decisiones cerradas y pendientes

### 2.1 Cerradas con fuente escrita o decisión de la administración

| Tema | Decisión | Fuente |
|---|---|---|
| Arquitectura | WPF + ASP.NET Core API + PostgreSQL, cliente-servidor en LAN. | Acta, Alcance, `ConversacionDivision.txt`. |
| Roles | `r_admin` y `r_asistente`. | Script de base y decisión de la administración. |
| Asistente | No crea productos, no da de baja, no gestiona usuarios/categorías/proveedores/compras/respaldos; sus operaciones requieren aprobación. | Decisión de la administración. |
| Entradas de producto nuevo | Solo por compra. | Decisión de la administración. |
| Código canónico | Columna F del Excel. | Excel real. |
| Códigos de barras | Code 128 para etiquetas nuevas; Code 39 histórico aceptado. | Decisión de la administración. |
| Cantidad de activos | 1 por fila/código; 369 unidades. | Análisis del Excel. |
| Imágenes | Se suben desde la app; ruta relativa en `PRODUCTO.IMAGEN`; placeholder si falta. | Decisión de la administración. |
| Logo | SVG/PNG transparente entregado por la administración. | Decisión de la administración. |
| Reportes | Exportación a Excel; sin PDF. | Declaración de Alcance. |
| Baja física | 7 días calendario, configurable. | RF-09, RF-23, CA-05 y `EstructuraProyecto.txt`. |
| Hora de préstamo | 17:00 por defecto. | RF-22 y `EstructuraProyecto.txt`. |

### 2.2 Pendientes de confirmación

| Tema | Estado | Qué falta |
|---|---|---|
| Baja física: 7 días vs. plazo menor mencionado | POR CONFIRMAR | La administración debe confirmar si mantiene 7 días o autoriza otro valor. |
| Hora de préstamo: 17:00 vs. nota “5 administrativos 5 y 30” | POR CONFIRMAR | Aclarar si la nota cambia la hora o es otra regla. |
| Reposición del Asistente | POR CONFIRMAR | Definir si es ajuste directo aprobado o compra aprobada. |
| Archivos adjuntos y “Ruta Campos” | POR CONFIRMAR | Definir si se adjuntan archivos o solo se guardan rutas. |
| “Aumentar hora en respaldos” | POR CONFIRMAR | Definir si es horario, frecuencia o retención. |
| Rol Auditor | Descartado por la administración | Documentar la desviación del Alcance. |
| Credenciales de PostgreSQL | PENDIENTE | La administración o el equipo deben definir usuario/clave. |
| Nombres reales de usuarios | PENDIENTE | La administración debe entregar nombres, cédulas y cargos. |
| Logo definitivo | PENDIENTE | La administración debe entregar SVG/PNG transparente. |
| Escáner de códigos | PENDIENTE | Confirmar modelo y modo HID. |
| Servidor y red | PENDIENTE | Definir IP fija, nombre local y carpeta de respaldos. |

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
- **Verificación:** se corrigieron los valores de baja física y hora de préstamo para que coincidan con las fuentes escritas (7 días y 17:00). Las notas ambiguas quedaron marcadas **POR CONFIRMAR**.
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
- **Commit:** `PENDIENTE_DE_REGISTRAR` — `docs: guia de progreso`.
- **Falta por hacer el paso 0.1 sobre creación de la solución y los proyectos.**

---

## 4. Próximos pasos

| Orden | Paso | Qué sigue | Estado |
|---|---|---|---|
| 1 | 0.1 | Crear `Rerum.sln` y los proyectos `src/` y `tests/`. | Pendiente de confirmación. |
| 2 | 0.2 | Crear `.gitignore`, `.editorconfig`, `Directory.Build.props` y `README.md`. | Pendiente. |
| 3 | 0.3 | Regularizar el script de base de datos y probarlo desde cero. | Pendiente. |
| 4 | 0.4 | Configurar la API, logging, health check y carpetas. | Pendiente. |
| 5 | 0.5 | Cargar catálogos, áreas, administrador inicial y 369 productos. | Pendiente. |
| 6 | 1.1 | Dominio, contratos y reglas. | Pendiente. |
| 7 | 1.2 | Persistencia con EF Core y migraciones. | Pendiente. |
| 8 | 1.3 | Autenticación y sesión única. | Pendiente. |
| 9 | 1.4 | Autorización y aprobaciones. | Pendiente. |
| 10 | 1.5 | Auditoría y manejo de errores. | Pendiente. |
| 11 | 2.1 | Usuarios. | Pendiente. |
| 12 | 2.2 | Préstamos y devoluciones. | Pendiente. |
| 13 | 2.3 | Bajas. | Pendiente. |
| 14 | 2.4 | Importación Excel. | Pendiente. |
| 15 | 2.5 | Respaldos y restauración. | Pendiente. |
| 16 | 2.6 | Apoyo en indicadores. | Pendiente. |

**Siguiente acción concreta:** confirmar con la administración las decisiones pendientes de la sección 2.2 y autorizar el Paso 0.1. Mientras no se confirmen, no se implementan cambios en esas reglas.

---

## 5. Reglas de registro

1. Se registra un paso solo cuando compila, pasa sus pruebas y tiene commit local.
2. Cada entrada debe decir qué se hizo y qué falta.
3. La frase de cierre debe seguir el formato: **“falta por hacer el paso X sobre …”**.
4. Si un paso se bloquea, se registra el bloqueo y la decisión necesaria.
5. No se borran entradas anteriores; se agrega una nueva con la corrección.
6. No se hace push ni merge hasta que un módulo completo esté terminado y probado.
7. Los commits se hacen en `feature/*`; `develop` recibe el módulo al cerrarse.

---

## 6. Historial de commits locales

| Commit | Mensaje | Estado |
|---|---|---|
| `e874ea3` | `docs(db): incorporar script con tabla DOCUMENTO_MOV` | Local |
| `6255163` | `docs: contexto, alcance y arquitectura` | Local |
| `ccfde22` | `docs: plan de implementacion por fases` | Local |
| `47cb11f` | `docs: guia de instalacion y desarrollo` | Local |
| `22bf0a9` | `docs: seguridad, codificacion y estandarizacion` | Local |
| Pendiente | `docs: guia de progreso` | Local |

No se ha hecho push. La rama `develop` existe localmente; la rama de trabajo es `feature/base-documentacion`.

---

## 7. Bloqueos actuales

| Bloqueo | Impacto | Qué se necesita |
|---|---|---|
| Decisiones pendientes de la sección 2.2 | No se puede cerrar el modelo de datos definitivo. | Confirmación de la administración. |
| Script de base no ejecutable | No se puede crear la base desde cero. | Ejecutar el Paso 0.3. |
| Credenciales de PostgreSQL | No se puede conectar la API. | Definir usuario/clave local y del servidor. |
| Nombres reales de usuarios | No se pueden cargar cuentas definitivas. | Datos de la administración. |
| Logo definitivo | No se puede cerrar la interfaz. | SVG/PNG transparente. |
