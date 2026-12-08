# A.6 — Aprobación de préstamos y selector HID

## Error de aprobación

El desarrollador suministró SQLSTATE 42501 en las referencias 0HNQKT6EGSS77:00000009 y 0HNQKT6EGSS7B:0000000C. PostgreSQL reportó privilegios insuficientes y dejó vacíos el nombre de tabla y la restricción. La inspección confirmó un defecto que explica el fallo con las concesiones del rol operativo. AprobacionesService llamaba a Prestamos.Actualizar sobre un préstamo ya rastreado. Este método implementa DbSet.Update, que marca toda la cabecera modificable. El permiso INSERT de fecha_hora_salida y fecha_hora_limite no concede UPDATE sobre esas columnas. La misma actualización amplia incluía id_trabajador, id_admin y fecha_hora_solicitud, que tampoco forman parte de la decisión.

| Operación | Escrituras del flujo |
| --- | --- |
| Registro directo | INSERT de prestamo y prest_d_produc. UPDATE de producto.estado y auditoría, con el solicitante como autorizador. |
| Registro pendiente | INSERT de prestamo y prest_d_produc y auditoría. El activo conserva su estado. |
| Aprobación posterior | UPDATE de prestamo.id_autoriza, estado_aprobacion y fecha_hora_autorizacion. motivo_rechazo únicamente si cambia. UPDATE de producto.estado y auditoría. |
| Rechazo | UPDATE de los campos de resolución, incluido motivo_rechazo, y de prestamo.id_estado a finalizado. No cambia el activo. |
| Devolución | UPDATE de prestamo.fecha_hora_devolucion e id_estado. UPDATE de producto.estado y auditoría. |

La corrección deja a EF Core detectar los cambios de la entidad rastreada. La cabecera conserva el trabajador, solicitante, fecha de salida, fecha límite y fecha de solicitud. prest_d_produc se lee al aprobar y no se actualiza. El bloqueo de solicitud y luego INVENTARIO_ACTIVOS protege la lectura y aplicación. La disponibilidad se vuelve a validar antes de marcar el producto. Una solicitud resuelta no puede aplicarse dos veces. La resolución ya no necesita que el script conceda UPDATE sobre fechas o datos de alta. El script de A.6 conserva el UPDATE granular del préstamo y del producto y las concesiones de auditoría. En el esquema versionado no se encontró un trigger de aprobación que requiera nuevos privilegios.

## Modalidades y cancelación

Un administrador con escritura no ve un selector de autorización y la API aplica directamente sus nuevas operaciones de Movimientos y Préstamos, incluso si el cuerpo pide modo pendiente. Esto no altera las solicitudes ya registradas. El Asistente con escritura puede autorizar su registro o enviar la solicitud al administrador. El modo solo lectura queda bloqueado, y la ratificación formal de la política del Asistente permanece pendiente.

El formulario lee el archivo antes de enviar el POST. El cliente conserva el plazo y el token de cancelación vinculados a la sesión y al destino. Si el POST pierde la conexión, agota el tiempo o se cancela durante la espera, WPF indica que falta confirmar el registro y pide consultar el historial. No hay reintento automático. Un adjunto conserva su identificador de carga mientras permanezca seleccionado. La compensación documental y el tratamiento del resultado incierto de COMMIT se mantienen. El mensaje anterior no permite atribuir retrospectivamente la cancelación a un timeout, al ciclo de vida de la vista o a PostgreSQL. Falta reproducir la carga manual.

## Selector compartido

- Para buscar por nombre, escriba el texto y pulse Buscar. Seleccione el producto en la tabla.
- Para un código interno o comercial, escríbalo y pulse Código exacto. Una coincidencia válida queda seleccionada. Confirme su incorporación con el botón del formulario.
- Pulse Escanear para enfocar el campo. Si el lector USB HID envía Enter, la consulta exacta se inicia automáticamente. Si no lo envía, pulse Enter o Código exacto después de escanear. La captura se limita al campo de búsqueda. Después de añadir un activo al préstamo, el foco regresa al campo.
- Un código inexistente y un producto no elegible producen mensajes distintos. Escanear no registra la operación ni actualiza existencias. Compras y Movimientos conservan sus restricciones de selección. Préstamos muestra por separado disponibilidad y condición operativa.

## Aceptación mínima

Con la conexión autorizada de rerum_pruebas_manual configurada fuera de Git y el certificado local válido, inicie la API y WPF en consolas separadas desde la raíz:

```powershell
dotnet run --project src/Rerum.Server/Rerum.Server.csproj --no-launch-profile --urls https://localhost:7246
```

```powershell
dotnet run --project src/Rerum.Desktop/Rerum.Desktop.csproj
```

1. Reinicie la API y WPF con la revisión compilada y apuntando a rerum_pruebas_manual mediante HTTPS. No reaplique el script si sus concesiones granulares ya están vigentes. En Préstamos, apruebe una solicitud pendiente histórica de administrador y otra de asistente. Compruebe el autor, el activo, la fecha límite y auditoría. Intente repetir una aprobación.
2. Rechace otra solicitud y verifique que su activo conserva la disponibilidad. Con una nueva solicitud, haga que el activo deje de estar disponible antes de resolver y confirme que la segunda aprobación se rechaza.
3. Registre como administrador y verifique que el formulario no ofrece solicitud pendiente. Registre con un asistente en cada modalidad y compruebe solo lectura. Adjunte evidencia en uno de los registros y consulte el historial si aparece un resultado incierto.
4. Pruebe nombre, código comercial, escaneo con Enter, escaneo sin sufijo y código inexistente. Verifique que el producto queda seleccionado y que después de añadir un activo puede escanear el siguiente. Repita con un lector físico.

### Regresión PostgreSQL granular preparada

La prueba AprobacionPrestamosPermisosTests requiere una base **rerum_test_prestamos** previamente aprovisionada, en localhost, con el rol **rerum_manual_app**. Usa dos préstamos sintéticos pendientes de solicitantes distintos, uno administrador y otro asistente, con activos disponibles distintos. Asegure que las fechas de los préstamos y sus datos de alta no tengan permiso UPDATE. La prueba usa dos conexiones para competir por cada aprobación, comprueba la auditoría y conserva las fechas. Consume ambas solicitudes sintéticas al pasar. El fixture no crea bases ni ejecuta migraciones.

```powershell
$env:RERUM_TEST_PRESTAMOS_APROBADOR = Read-Host 'ID del administrador de prueba'
$env:RERUM_TEST_PRESTAMO_ADMIN = Read-Host 'ID del préstamo pendiente del administrador'
$env:RERUM_TEST_PRESTAMO_ASISTENTE = Read-Host 'ID del préstamo pendiente del asistente'
# RERUM_TEST_PRESTAMOS_CONNECTION debe estar configurada localmente mediante el mecanismo autorizado.
dotnet test tests/Rerum.IntegrationTests/Rerum.IntegrationTests.csproj --filter 'FullyQualifiedName~AprobacionPrestamosPermisosTests'
```
