# A.5 — Proveedores y compras

## Proveedores

El mantenimiento permite buscar por nombre o código, filtrar por área comercial, paginar, crear áreas comerciales, crear y editar proveedores y abrir su historial de adquisiciones. Los datos provienen de `area_prov` y `proveedor`. El identificador comercial único se conserva al editar. Se validan los tamaños del esquema, el contacto y el plazo de entrega. Las compras conservan el mismo identificador y el vínculo histórico. El esquema carece de un estado de desactivación y la API carece de operaciones de borrado.

`produ_cod_prov` relaciona un código comercial globalmente único con un producto. El proveedor se conoce por la compra. El esquema actual carece de una asociación explícita entre el proveedor y el código comercial. La interfaz muestra el historial de compras por proveedor y la consulta de productos muestra los códigos alternativos. Una asociación por proveedor o un código comercial compartido necesitaría acordar otro modelo.

## Compras e inventario

- El administrador registra múltiples detalles con proveedor y fecha. Los importes por línea se redondean a dos decimales y el total se calcula en el servidor. El costo queda en el detalle histórico.
- Los consumibles existentes se seleccionan con el buscador de productos. Un escaneo que coincide con dos productos por cruce entre código interno y comercial obliga a seleccionar por nombre y código interno.
- Una compra de consumibles existentes se registra `PENDIENTE`. Aprobarla aplica el stock y registra las fechas de adquisición. Rechazarla guarda el motivo sin afectar inventario. Una resolución repetida o concurrente no reaplica los efectos. El formulario bloquea el guardado simultáneo. El esquema carece de una clave persistente de idempotencia para el alta. Si hay un corte después de enviar, consulta el historial antes de reintentar el registro.
- Con la autorización de Persona A, una compra con productos nuevos requiere una confirmación explícita y se registra y aprueba en la misma transacción. Esto permite satisfacer la referencia obligatoria de `detalle_compra` a `producto` sin reservar un producto fuera de la compra.
- Un activo nuevo usa una línea con cantidad 1. Cada unidad adicional lleva su propio código. Un activo existente conserva sus existencias e historial. Un consumible nuevo puede ingresar con cantidad positiva y hasta dos decimales. El consumible nuevo exige una unidad de medida o una distribución de tallas. El alta por tallas conserva un único producto y su total coincide con la suma de unidades enteras por talla.
- El servidor genera un sufijo hexadecimal de 12 caracteres con aleatoriedad criptográfica. Reutiliza `PrepararCodigoNuevoAsync` para el prefijo vigente y reintenta si detecta un código interno, comercial o histórico ya ocupado. Se comprueban también los códigos repetidos en la misma compra. Se reutiliza la representación de A.4 para etiquetas Code 128 y referencias Code 39.
- El orden de compra es bloqueo de gestión de usuarios, bloqueo de solicitud si aplica, `INVENTARIO_ACTIVOS` y bloqueo de catálogos antes de validar los controles de existencias. Importación toma inventario antes de catálogos. Las comprobaciones de stock se hacen después de adquirir el bloqueo. Cabecera, detalles, productos, relaciones, fechas y auditoría se confirman en la misma transacción.

El historial muestra las compras anuladas del esquema. La reversión de una compra aplicada queda pendiente de reglas aprobadas sobre stock, préstamos, bajas y consumo posterior. `documento` admite un vínculo con un préstamo o movimiento. El formulario de compra queda sin adjuntos hasta acordar un modelo compatible.

## API

| Ruta | Operaciones |
|---|---|
| `/api/proveedores` | GET con `buscar`, `idArea` y paginación. POST de alta. PUT `/{id}` de edición. |
| `/api/proveedores/areas` | GET paginado y POST de área comercial. |
| `/api/compras` | GET paginado con `idProveedor`, `id`, `estado`, `desde` y `hasta`. POST de registro. |
| `/api/compras/{id}` | GET de detalle e historial de estado. |
| `/aprobaciones/compras/{id}/aprobar` y `/rechazar` | Resoluciones del flujo existente. |
| `/api/productos/detalle?codigo=…&seleccion=true` | Búsqueda exacta que rechaza coincidencias ambiguas. |

Se reutilizan los contratos de proveedor y compra. `DetalleCompraRequest.ProductoNuevo` describe un alta, y `CrearCompraRequest.ConfirmarAltas` confirma su aplicación. Consultar proveedores y compras exige Administrador. Mantener o registrar exige escritura. Resolver usa la política de aprobación vigente. WPF reutiliza `ClienteApi`, el selector de productos y los recursos de tema. El selector de proveedores se puede abrir desde otros formularios autorizados.

## Privilegios y aceptación manual

El mantenedor autorizado ejecutará desde PowerShell, en la raíz del repositorio:

```powershell
$usuarioMantenimiento = Read-Host 'Usuario PostgreSQL de mantenimiento'
psql -X -W -h localhost -p 5432 -U $usuarioMantenimiento -d rerum_pruebas_manual `
  -v ON_ERROR_STOP=1 -f scripts/adquisiciones-manual/Privilegios.sql
```

El archivo limita la lectura a las tablas del módulo, el alta a las columnas escritas y la edición a los datos comerciales, las decisiones de compra y `producto.cantidad_actual` además de los permisos de A.4. La lectura de bajas se limita a la columna de código histórico. Requiere la protección previa de auditoría, con lectura e inserción y sin modificación, borrado o truncado. Las claves generadas usan las columnas identity del esquema y la aplicación carece de llamadas directas a secuencias. El bloque conserva los privilegios existentes de auditoría. [Identidades e INSERT en PostgreSQL 17](https://www.postgresql.org/docs/17/sql-insert.html)

1. En HTTPS con la base aislada, crear un área comercial si hace falta, crear un proveedor sintético y editar un dato de contacto.
2. En Compras, seleccionar proveedor y fecha. Añadir un consumible nuevo y dos activos de cantidad 1 con sufijos distintos. Confirmar el alta y comprobar compra aprobada, monto, códigos, stock y auditoría.
3. Crear otra compra del consumible y comprobar que queda pendiente con stock intacto. Aprobarla y comprobar un único ingreso de existencias. Repetir la solicitud de aprobación y confirmar el conflicto sin un segundo ingreso.
4. Rechazar otra compra pendiente con motivo y comprobar que el stock se conserva. Verificar filtros e historial del proveedor. Intentar guardar cantidades inválidas y comprobar que el formulario permanece abierto.
5. Probar ambos temas y comprobar que el Asistente carece de menú y permisos de compras y proveedores.

A.6 puede reutilizar el selector de productos, la identificación por código y el bloqueo de inventario. Una salida o reposición deberá revalidar su estado y cantidad en el servidor, en una transacción con auditoría.

## Validación ejecutada

Codex compiló la solución en una salida temporal con 0 advertencias y 0 errores y verificó formato y Git. Pasaron 262 pruebas unitarias, 49 WPF y 55 de integración seleccionadas, sin fallos ni omisiones. WPF abrió y canceló ventanas con ambos temas y comprobó que un rechazo de guardado preserva la ventana. Las pruebas PostgreSQL de altas, edición, códigos, historial, concurrencia, rollback y auditoría quedan pendientes de conexión autorizada y ejecución. El SQL de permisos queda disponible para la aceptación manual.

## Existencias por modalidad y edición del borrador

La compra presenta el proveedor en una tarjeta y permite editar una línea con su formulario precargado. Cancelar la edición conserva la línea anterior. Se recalculan cantidad de tallas, subtotales y total antes de registrar. Los errores por campo de la API se muestran con su mensaje específico y el formulario mantiene los valores ingresados.

Los consumibles históricos sin una modalidad definida se pueden consultar. Se bloquea su reposición hasta conciliar el catálogo, sin cambiar datos históricos. La reposición por medida conserva la unidad registrada. Una medida denominada Unidad requiere cantidades enteras. Si el producto tiene varias medidas, ambas modalidades o un total por talla incoherente, se bloquea el incremento hasta la conciliación. Los activos conservan identidad individual.

### Reposición por tallas y esquema fijo

Las altas confirmadas se aplican de inmediato. Las reposiciones de consumibles existentes quedan pendientes. Si una solicitud reúne altas y reposiciones, se rechaza antes de escribir.

Para una reposición por talla, `compra` y `detalle_compra` guardan el proveedor, la fecha, el estado, el producto existente, el total entero positivo, el costo unitario y el subtotal. La distribución se determina al aprobar. El detalle conserva la cantidad total histórica. Los saldos y códigos permanecen intactos mientras la compra esté pendiente.

El administrador revisa en WPF las existencias vigentes y estimadas, incorpora tallas del catálogo y cuadra el total de cada línea. La API conserva el mismo endpoint de aprobación de compras y acepta un cuerpo opcional con el ID de cada detalle y sus cantidades por talla. Las compras exclusivamente por medida conservan la aprobación sin cuerpo. El servidor revalida al actor, el estado pendiente, productos, controles, tallas, cantidades, duplicados y saldos. Las líneas por medida y por talla se aplican en una sola transacción protegida por los bloqueos de compra e inventario. Cancelar el diálogo o rechazar la compra conserva los saldos.

Cada talla incrementada genera `COMPRA_REPOSICION_TALLA` con compra, detalle, producto, talla, actor y cantidades anterior, incorporada y posterior. El alta conserva `ALTA_COMPRA_TALLA`. Los eventos se confirman con la compra y documentan la distribución aplicada. Las solicitudes pendientes se consultan en las tablas de compras.

El script conserva INSERT por columnas sobre `talla_producto` y añade UPDATE exclusivamente sobre `cantidad_talla`. La aplicación del script en instalaciones existentes queda pendiente.


### Compatibilidad con Persona B y A.6

- Importación Excel crea activos individuales y comparte el bloqueo de inventario. Su alta histórica se conserva. La revisión final debe comprobar colisiones con códigos comerciales y códigos de bajas y verificar contratos de consulta compartidos.
- Préstamos solo admite activos con disponibilidad válida. Su lógica no consume existencias por talla. Bajas físicas comprueba las referencias a tallas. Una baja lógica puede poner en cero la cantidad general y dejar las tallas actuales intactas. El caso queda registrado para depuración conjunta antes de aceptar bajas de consumibles por talla.
- Las consultas de Productos siguen usando los DTO existentes y muestran la medida o distribución vigente. El cambio de auditoría amplía únicamente la lista de campos numéricos protegidos.
- A.6 debe revalidar el control por medida o talla bajo `INVENTARIO_ACTIVOS`. `sal_d_prod` solo guarda movimiento, producto y cantidad, sin talla. Un movimiento pendiente por talla carece del desglose necesario para aplicarse después. La política de compras de altas no se traslada a movimientos del Asistente ni se usa auditoría para persistir su solicitud.

### Aceptación de las correcciones

1. Abrir Compras en ambos temas, elegir proveedor y comprobar la tarjeta informativa.
2. Registrar un consumible por talla con S, M, L y XL de 10, 30, 40 y 20 unidades. Verificar un único código, un total de 100 y las cuatro relaciones en el detalle del producto. El historial de compra debe mostrar el total y auditoría debe mostrar un evento por talla con el actor y los saldos.
3. Registrar otro consumible con medida Unidad. Crear una compra pendiente, verificar el saldo y aprobarla una sola vez. Rechazar una segunda compra y comprobar que el saldo se conserva.
4. Probar tallas repetidas, cantidades inválidas, selección simultánea de modalidades, teléfono y correo inválidos y código de proveedor duplicado. Editar y cancelar una línea para constatar la conservación de sus datos.
5. Registrar una reposición de 30 unidades de Guantes industriales con saldo inicial 50. Comprobar el saldo pendiente y cancelar el diálogo. Reabrir e ingresar M +5, L +10 y XL +15. Comprobar que el botón exige una distribución exacta, aprobar y verificar S 10, M 25, L 25 y XL 20, total 80 y tres eventos. Rechazar otra reposición y comprobar que el saldo sigue en 80. Verificar por separado que mezclar una alta con una reposición se bloquea.

La validación de las correcciones añadió regresiones de alta y suma por tallas, exclusividad, cantidad, rechazo y códigos históricos. WPF verificó edición, cancelación y recálculo en ambos temas. Codex ejecutó 269 unitarias, 49 WPF y 55 de integración seleccionadas. El desarrollador confirmó después la aceptación manual de proveedores, compras, altas por talla y reposiciones por medida. Codex ejecutó 377 pruebas seleccionadas para la reposición por talla. El desarrollador confirmó las nueve comprobaciones finales de reposición por talla. Guantes industriales terminó con 80 unidades (S 10, M 25, L 25 y XL 20). Las pruebas automatizadas PostgreSQL, la aplicación del permiso en instalaciones existentes y las mejoras de presentación siguen pendientes.
