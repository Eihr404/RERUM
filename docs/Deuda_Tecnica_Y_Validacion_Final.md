# Deuda técnica y validación final

El candidato temporal parte de `origin/develop` en `4f68976` y conserva el merge pendiente de `98d5aa7`. La prioridad es habilitar el desarrollo de Persona A. Las incidencias de Persona B se reservan para la depuración final, salvo que se reproduzcan en un flujo compartido o bloqueen un módulo de A.

## Registro de hallazgos

| ID | Módulo y hallazgo | Evidencia y posible causa | Severidad | Dependencias | Responsable | Criterio de aceptación | Estado |
|---|---|---|---|---|---|---|---|
| DT-01 | Usuarios: el alta no persistió. | Reportado por Persona A en la prueba manual. La falta de INSERT en `administracion` es compatible con el síntoma. Falta correlacionar la solicitud y repetir con el rol corregido. | Alta | API, rol PostgreSQL, auditoría | B | El alta persiste y se puede consultar, registra auditoría y una operación fallida revierte todos sus efectos. | Confirmado por la prueba manual. Causa exacta por verificar. Diferido. |
| DT-02 | Trabajadores: WPF se cerró al crear. | Reportado en la prueba manual. El formulario de trabajadores tenía recursos XAML ausentes, igual que el de catálogos. El registro disponible identifica el cierre de catálogos. Falta confirmar la excepción del incidente original de trabajadores y repetir la escritura con el rol aislado. | Alta | ClienteApi, comandos WPF, API, registro correlacionado | B, con A para infraestructura común | Guardar o mostrar un error controlado. Repetir con un fallo de permisos inducido y comprobar que el proceso y la navegación siguen operativos. | Corregida la carga de recursos de los formularios. Pendiente la aceptación manual de la escritura. |
| DT-03 | Sesión administrativa activa tras el cierre inesperado. | Reportado tras DT-02. El cierre abrupto puede impedir el logout remoto. La expiración real y la recuperación del acceso en ese escenario quedan por medir. | Alta | DT-02, sesión única, expiración y revocación | B | Verificar que un cierre abrupto no deja una sesión válida más allá del límite vigente y que se puede recuperar el acceso por los mecanismos autorizados. | Observación confirmada. Causa y alcance pendientes. |
| DT-04 | PostgreSQL: privilegios insuficientes en `rerum_pruebas_manual`. | Persona A confirmó falta de INSERT en `administracion` e INSERT y UPDATE en `trabajadores` y `area_trabajo`. Los scripts versionados describen concesiones, pero su contenido no demuestra los permisos efectivos de esta instalación. | Alta | Rol efectivo de ejecución, tablas, secuencias y auditoría | A y B | Comparar privilegios efectivos en una instalación aislada y validar escrituras y denegaciones con el rol real de API. Conservar la separación de DDL y mantenimiento. | Confirmado. Diferido para tablas de B. Es requisito previo a validar escrituras de A si faltan sus propios permisos. |
| DT-05 | Préstamos y devoluciones: vencimiento y concurrencia pendientes de aceptación. | El plan indica 17:30 del día de salida salvo fecha/hora alternativa. El candidato desplaza al día siguiente. Existe bloqueo de activos en código. | Alta | Productos, trabajadores, aprobaciones, inventario | B con A | Resolver la regla y probar disponibilidad concurrente, devolución, historial y auditoría en PostgreSQL. | Discrepancia confirmada. Validación pendiente. |
| DT-06 | Bajas: validar escenarios con historial. | El plan técnico fija 48 horas y restringe baja física con relaciones. Queda por acordar préstamos múltiples y el flujo posterior al rechazo de una baja física. | Alta | Productos, préstamos, aprobaciones, inventario | B con A | Validar plazos, relaciones, concurrencia, confirmaciones y conservación de historial con la regla aprobada. | Decisión y validación pendientes. |
| DT-07 | Importación: política parcial y consistencia de códigos. | El candidato conserva filas válidas según la política original de Persona B. Hay límites del lector y cobertura de archivos inválidos. | Media | Categorías, productos, códigos, auditoría | B con A | Acordar política parcial y comprobar duplicados, reimportación, rollback y auditoría con catálogos vigentes. | Integrada. Validación PostgreSQL y decisión pendientes. |
| DT-08 | Respaldos: generación y protección de archivos. | Existe generación de dump y lectura de catálogo con `pg_restore --list`. Falta comprobar permisos y comportamiento con herramientas reales. | Alta | PostgreSQL, proceso de respaldo, permisos de carpeta | B | Generar y verificar catálogo con el rol de ejecución y comprobar acceso restringido a los archivos y errores sin datos sensibles. | Implementación integrada. Validación operativa pendiente. |
| DT-09 | Restauración: procedimiento de recuperación sin habilitar. | Las dos rutas se bloquean en API y tienen prueba HTTP. Leer el catálogo de un dump no verifica que pueda restaurarse. | Alta | DT-08, cuenta de mantenimiento, instalación, documentos y configuración | B con A | Restaurar en una base nueva inequívocamente identificada, verificar datos, archivos y permisos, y documentar recuperación en otro equipo. | Bloqueo vigente. Recuperación integral pendiente. |
| DT-10 | WPF: flujos funcionales pendientes de Persona B. | Usuarios y trabajadores tienen pantallas integradas. Préstamos, devoluciones, bajas, importación y respaldos tienen consultas. | Media | Selectores de productos, catálogos, contratos, decisiones DT-05 a DT-09 | B | Validar flujos y permisos por rol. Completar las acciones aprobadas con transporte común, cancelación y manejo de errores. | Parcial. Diferido. |
| DT-11 | LAN: descubrimiento y recuperación ante cambios de dirección. | Existen configuración manual y validación HTTPS. Descubrimiento y pruebas entre computadores siguen pendientes. | Media | Identidad HTTPS, instalación y recuperación | A con B | Descubrir servidor en LAN, conservar configuración manual, recuperar tras cambio de IP, verificar identidad antes de enviar credenciales y operar sin Internet. | Requisito pendiente. |
| DT-12 | EF Core: reconciliación del esquema instalado por SQL. | Existen mapeos, scripts y migraciones versionadas. La correspondencia con el historial y los permisos de cada instalación requiere verificación. | Alta | PostgreSQL, guía de desarrollo, despliegue | A y B | Comparar en solo lectura la estructura y el historial y adaptar las pruebas a un entorno aislado ya aprovisionado. | Pendiente. El esquema y las migraciones se conservan. |

## Infraestructura disponible y orden de Persona A

| Orden | Entrega vertical | Reutilización y dependencia |
|---|---|---|
| 1 | Paso 2.2 de Persona A. Catálogos y áreas de inventario. | `CategoriaArea`, `Medida`, `Talla`, `CatalogosContracts`, repositorios y mapeos EF. Usar `categoria_area`, `medida` y `talla` según el esquema. `area_trabajo` sigue en trabajadores. |
| 2 | Pasos 2.3 y 2.4. Consulta de productos y códigos, más proveedores. | `Producto`, códigos de proveedor, contratos de productos, `ProductoRepositorio`, `ProveedorRepositorio` y `AreaProveedorRepositorio`. Distinguir activos unitarios y consumibles. Compartir consultas de producto con préstamos, bajas e importación. |
| 3 | Paso 2.5. Compra con detalle e ingreso de inventario autorizado. | `Compra`, `DetalleCompra`, repositorio, contratos, documentos y auditoría. Completar el alta de producto nuevo por compra, con transacción y revalidación de inventario. |
| 4 | Paso 2.6. Movimientos, consumos y reposición. | `Movimiento`, `DetalleMovimiento`, repositorio, contratos y aprobaciones. Reposición de productos existentes por ajuste y protección de stock no negativo. |
| 5 | Alertas de stock e indicadores operativos. | Usar las consultas de stock, compras y movimientos una vez comprobados sus efectos. `DashboardView` proporciona la vista base. Verificar consultas, permisos y presentación antes de declarar completos los indicadores. |

El primer bloque de A debe entregar consultas y mantenimiento de categorías y áreas con API autorizada, validación de unicidad y referencias según el esquema, auditoría y errores de A.3. La vista WPF debe reutilizar el shell, ClienteApi, filtros y recursos vigentes. La aceptación requiere pruebas de lectura y escritura por rol, persistencia, colisiones y navegación en el entorno aislado.

Para operaciones que alteren disponibilidad, reutilizar `EfectosInventario.BloquearActivosAsync` dentro de la transacción. PostgreSQL usa `pg_advisory_xact_lock` con la clave `INVENTARIO_ACTIVOS` y el identificador 1. Revalidar disponibilidad después del bloqueo y confirmar la escritura y la auditoría juntas. Si la operación también necesita el bloqueo de trabajadores, adquirir inventario primero. La importación tiene un bloqueo propio. Coordinar ese flujo con la administración de códigos y productos para respaldar su unicidad en la misma base.

La comparación de esquema en esta etapa es estática. Antes de aceptar la primera escritura de Persona A verificar permisos efectivos, claves únicas, referencias y auditoría en una base aislada. Mantener el historial de EF Core como actividad separada.

### Compatibilidad de inventario por talla

- **Bajas.** La baja lógica pone a cero la cantidad general. Revisar con Persona B cómo reconciliar el saldo por talla en la misma transacción antes de aceptar bajas de esos consumibles. Las bajas físicas conservan el bloqueo por referencias.
- **Importación.** Validar en la depuración final la interoperabilidad de los códigos históricos importados con códigos comerciales y bajas. Se mantiene el alta de activos y el orden de bloqueos acordado.
- **Préstamos y consultas.** Validar que los activos históricos siguen siendo elegibles según la regla vigente, y que las consultas muestran medidas o tallas sin cambiar sus contratos.

## Presentación detectada en A.5

- Unificar el formato de fechas entre la tabla y el detalle de compras.
- Mostrar en horario local las fechas UTC en los detalles de auditoría.
- Traducir los nombres técnicos de entidades y propiedades en auditoría.
- Revisar los identificadores de productos y relaciones que aparecen vacíos.
- Mostrar etiquetas legibles para los estados que aparecen como números.

## Decisiones pendientes de movimientos

- Acordar la conservación o confirmación de las tallas en solicitudes y la modalidad de control al agotar todas las tallas, dentro del esquema vigente.
- Confirmar quién figura como trabajador responsable en un ajuste sin destinatario y qué validación operativa evita registrar como ajuste una entrada ya aplicada por Compras.
- Verificar permisos efectivos y concurrencia en el entorno PostgreSQL aislado compatible durante la aceptación.

## Cierre de aceptación de A.6

- El desarrollador atribuyó el 500 previo a permisos insuficientes y confirmó la corrección manual. Sigue pendiente la regresión automatizada PostgreSQL y la ratificación formal de la autoautorización del Asistente.
- Incorporar documentos e imágenes al respaldo integral y verificar una restauración aislada con manifiesto. La restauración sobre la base activa permanece bloqueada.
