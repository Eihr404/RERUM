# A.6 — Movimientos de inventario

## Decisión F.2: reposiciones nuevas

Desde la aceptación F.2, las altas y reposiciones nuevas se registran en **Compras**. Movimientos permite registrar únicamente salidas de consumibles. WPF presenta el tipo de salida sin un selector para crear operaciones, y la API rechaza `REPOSICION` nueva con `reposicion_movimientos_retirada`. Los filtros e historial siguen mostrando las reposiciones antiguas y no alteran sus existencias. Las solicitudes de reposición pendientes anteriores deben permanecer visibles; su aprobación, rechazo o cancelación requiere una decisión de transición y no se hace automáticamente.

Las secciones siguientes describen compatibilidad histórica del modelo y de registros existentes. No autorizan crear reposiciones nuevas desde Movimientos.

## Operaciones y permisos

El modelo admite SALIDA y REPOSICION, con estados PENDIENTE, APROBADA y RECHAZADA. La reposición es un ajuste positivo de un consumible existente. Compras conserva sus entradas, las altas y las adquisiciones. El movimiento carece de vínculo con una compra y se reserva para ajustes independientes. Los activos individuales se gestionan mediante préstamos, devoluciones y bajas.

La autorización inmediata está disponible al registrar operaciones propias con escritura. El administrador conserva la resolución de solicitudes pendientes. Las reposiciones pendientes por talla conservan el total y reciben la distribución al aprobar. Las salidas pendientes por talla se bloquean para evitar perder la talla solicitada. [Matriz actual y ratificación pendiente](A6_Autorizacion_Y_Prestamos.md)

## Datos, stock y auditoría

La cabecera usa movimiento y los detalles usan sal_d_prod. Cada producto aparece una sola vez. Se conserva el código interno y la unidad registrada. Unidad exige un entero. El sistema verifica saldo real, exclusión medida/talla, stock agregado y stock por talla. Los productos históricos con control ausente o incoherente se pueden consultar. La corrección requiere revisar el catálogo y los saldos antes de volver a operar.

sal_d_prod guarda el total por producto. Las solicitudes de salida por talla se bloquean hasta definir cómo conservar el desglose solicitado. Para las reposiciones se acuerda explícitamente al aprobar. En la salida directa la distribución seleccionada se aplica en la misma transacción y se conserva en auditoría. PostgreSQL exige que cantidad_talla sea positiva. Cuando una talla se agota se retira su relación, siempre que queden otras tallas con saldo. La salida que agotaría todas las tallas queda bloqueada porque se perdería la modalidad registrada.

La resolución reutiliza AprobacionesService y el bloqueo MOVIMIENTO por identificador. El orden de adquisición para una aprobación de movimiento es gestión de cuentas, solicitud, INVENTARIO_ACTIVOS, trabajadores y catálogos. Tras el bloqueo se revalidan permisos, estado, trabajador y saldo. Los efectos se confirman junto con la cabecera, detalles y auditoría. El rechazo conserva saldos. El interceptor registra cambios de estado. MOVIMIENTO_SALIDA y MOVIMIENTO_REPOSICION registran el actor, el movimiento, el código, el trabajador y los valores de stock. Las salidas por talla registran un evento por talla afectada.

## API y WPF

- GET /api/movimientos devuelve historial paginado con filtros por búsqueda, tipo, estado, código, identificador de trabajador y fechas de Ecuador.
- GET /api/movimientos/{id} devuelve cabecera y productos. POST /api/movimientos registra líneas con código, cantidad, tallas opcionales para salidas directas y una referencia documental opcional.
- GET /api/movimientos/{id}/documentos lista referencias relativas. POST /api/movimientos/{id}/documentos/{documento}/verificar actualiza el estado. PUT sobre el mismo documento cambia la ruta validada. El servidor usa la raíz autorizada, las extensiones permitidas y el comprobador de puntos de reanálisis existente.
- GET /aprobaciones/pendientes y POST /aprobaciones/movimientos/{id}/aprobar o /rechazar conservan el flujo del Paso 1.4. El rechazo recibe el motivo.
- La pantalla Movimientos reutiliza ClienteApi, el selector de Productos y su búsqueda con lector HID, el editor de tallas y las consultas de Trabajadores. Se pueden editar y retirar líneas antes de registrar. El detalle permite resolver pendientes con las políticas de la API y seleccionar archivos locales y abrir documentos mediante la API autenticada.

## Aceptación manual

1. Con autorización, un mantenedor aplica scripts/movimientos-manual/Privilegios.sql exclusivamente en localhost:5432/rerum_pruebas_manual y verifica permisos efectivos. El script usa transacción y concede solo los accesos operativos adicionales, incluida la eliminación de una relación por talla agotada. La auditoría conserva permisos de lectura e inserción.
2. Si faltan trabajadores sintéticos, crear un área y un trabajador activo desde Trabajadores con un usuario administrador. Usar datos ficticios que cumplan el formulario.
3. Ingresar como asistente. Registrar una reposición y una salida por medida. Verificar que el stock se conserva hasta aprobar y que el asistente solo ve sus solicitudes. Verificar el bloqueo de modo solo lectura y de solicitudes por talla.
4. Ingresar como administrador. Aprobar una solicitud, intentar repetir la aprobación y rechazar otra con motivo. Comprobar el saldo y los eventos. Registrar una salida directa de Guantes industriales con una talla y comprobar el total y el evento por talla.
5. Comprobar filtros, detalle, edición y cancelación de líneas, apertura en ambos temas y desconexión. Adjuntar un archivo sintético desde el selector local, verificar su estado y abrirlo mediante la API.
6. La prueba de concurrencia requiere un entorno PostgreSQL aislado autorizado y aprovisionado con el esquema vigente. El fixture que crea una base y ejecuta migraciones sigue pendiente de adaptación.

## Fuentes para A.7

Usar sal_d_prod con movimientos aprobados de tipo SALIDA para consumo por producto y categoría. Agrupar por trabajador y su área de trabajo, teniendo en cuenta que el área visible es la del directorio actual. Usar la fecha de autorización al imputar el efecto al período. Las entradas por compra se obtienen de compra y detalle_compra aprobados, y las reposiciones independientes de movimientos aprobados de tipo REPOSICION. Contar solicitudes por estado desde movimiento. Consultar stock y mínimo en producto y actividad en auditoria. Los reportes y el dashboard siguen fuera de A.6.

[Correcciones de aceptación y almacenamiento documental](A6_Correcciones_Y_Documentos.md)
