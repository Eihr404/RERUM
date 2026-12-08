# Correcciones de aceptación de A.6

## Salida mixta y diagnóstico

La aceptación manual informó un fallo 500 al retirar Guantes industriales por talla y Cloro de prueba por medida. El flujo valida ambas líneas antes de persistir y aplica cabecera, detalles, saldos y auditoría dentro de la misma transacción. La tabla sal_d_prod guarda el mismo formato para ambas modalidades. Durante la implementación no se encontró el registro original. El desarrollador confirmó después que el fallo se debía a permisos PostgreSQL insuficientes y que la aplicación del script de A.6 resolvió el problema en su entorno manual. El catálogo de privilegios versionado no demuestra qué concesiones se aplicaron en la instalación.

El cliente ahora muestra la referencia de correlación. El manejador de la API registra el tipo de excepción y, si PostgreSQL proporcionó los datos, SQLSTATE, tabla y restricción. Escribe estos campos en el registro protegido del servidor. El cliente recibe el error uniforme. Verifica el incidente con la conexión de la base aislada ya configurada y con el puerto HTTPS de pruebas libre:

```powershell
$registroA6 = Join-Path $env:TEMP 'rerum-a6-api.log'
dotnet run --project src/Rerum.Server/Rerum.Server.csproj --no-launch-profile --urls https://localhost:7246 2>&1 |
    Tee-Object -FilePath $registroA6
```

Reproduce la salida en WPF y copia la referencia de error. En otra consola PowerShell:

```powershell
$registroA6 = Join-Path $env:TEMP 'rerum-a6-api.log'
$correlacionA6 = Read-Host 'Referencia de correlación de WPF'
Select-String -LiteralPath $registroA6 -SimpleMatch $correlacionA6 |
    Where-Object { $_.Line -match 'Fallo de API\. Correlacion=' }
```

Para comprobar privilegios efectivos, conéctate como mantenedor autorizado a la base aislada y ejecuta exclusivamente consultas de solo lectura. Con psql en PATH, usa una cuenta autorizada y deja que psql solicite la contraseña, sin escribirla en la línea de comandos.

```powershell
$rolA6 = Read-Host 'Usuario mantenedor autorizado'
psql -h localhost -p 5432 -U $rolA6 -d rerum_pruebas_manual -W
```

```sql
BEGIN READ ONLY;
SELECT current_database();
SELECT table_name, privilege_type
FROM information_schema.role_table_grants
WHERE grantee = 'rerum_manual_app' AND table_schema = 'public'
  AND table_name IN ('movimiento','sal_d_prod','producto','talla_producto','documento','auditoria')
ORDER BY 1, 2;
SELECT table_name, column_name, privilege_type
FROM information_schema.role_column_grants
WHERE grantee = 'rerum_manual_app' AND table_schema = 'public'
  AND table_name IN ('movimiento','sal_d_prod','producto','talla_producto','documento')
  AND privilege_type IN ('INSERT','UPDATE')
ORDER BY 1, 2, 3;
SELECT has_sequence_privilege('rerum_manual_app', pg_get_serial_sequence('public.movimiento','id_movimiento'), 'USAGE'),
       has_sequence_privilege('rerum_manual_app', pg_get_serial_sequence('public.documento','id_documento'), 'USAGE');
ROLLBACK;
```

## Documentos administrados

WPF selecciona un archivo local y envía nombre, contenido en base64 e identificador aleatorio de carga en JSON sobre HTTPS. Movimientos recibe Archivo como parte de POST /api/movimientos. Préstamos y Devoluciones usan POST /prestamos/{id}/documentos/adjuntar sobre el préstamo existente. Ambas pantallas solicitan el contenido por GET sobre /documentos/{documento}/contenido dentro de la ruta de su operación. El servidor exige autorización sobre la operación y comprueba que el documento pertenezca a ella. Al guardar y abrir la descarga, WPF solicita confirmación explícita.

Archivos__Documentos define una raíz accesible únicamente a la cuenta operativa del servidor y mantenedores. Archivos__MaximoDocumentoBytes permite ajustar el límite de archivo, con 5 MiB por defecto y un máximo de 10 MiB. El cuerpo JSON tiene un límite de 15 MiB. En desarrollo puede usarse storage fuera del control de versiones. En producción usa almacenamiento persistente separado de los ejecutables y los respaldos.

El servidor valida nombre, extensión, tamaño y firmas. Para formatos Office modernos verifica la estructura mínima del contenedor. Esto no constituye un análisis antimalware. Bajo adjuntos guarda nombres internos opacos y conserva el nombre original para la interfaz. Rechaza alias relativos al directorio administrado desde los contratos históricos, revisa puntos de reanálisis y sirve los archivos solo por la API autenticada. Las referencias históricas se conservan y se descargan si su ruta y contenido cumplen la política vigente.

### Consistencia y recuperación

1. El almacenamiento escribe un temporal exclusivo en el volumen de destino y lo promueve sin sobrescribir antes de confirmar las filas en PostgreSQL. El documento se guarda dentro de la transacción de la operación cuando es parte del registro de un movimiento.
2. Ante un fallo conocido antes de iniciar COMMIT, la unidad de trabajo revierte los datos y el servicio intenta retirar el archivo preparado. Los temporales se retiran al finalizar la escritura o tras una cancelación controlada. Repetir el mismo identificador de carga encuentra el archivo ya reservado y devuelve conflicto en lugar de crear un duplicado.
3. Si el resultado de COMMIT es incierto se conserva el archivo para evitar perder evidencia de una transacción que sí pudo confirmarse. Después de un fallo abrupto pueden quedar archivos no referenciados o .part. En mantenimiento y sin escrituras simultáneas, compara el contenido de adjuntos con las rutas de documento en la base, revisa los resultados y aísla los huérfanos antes de borrarlos. La reconciliación es operativa y requiere aprobación. Para movimientos sin archivo, comprueba el historial antes de repetir una solicitud con resultado incierto.

### Respaldo integral pendiente

El respaldo existente usa pg_dump. Para cubrir documentos e imágenes se requiere coordinar la captura de la base con una copia de la raíz documental y la ubicación configurada de imágenes, indicar las rutas relativas y generar un manifiesto con tamaño y SHA-256 por archivo. Incluye solo la configuración recuperable y excluye secretos, temporales y el directorio de respaldos del propio paquete. Restaura en una instancia aislada y verifica el manifiesto y las referencias de la base antes de promover. La restauración sobre la base activa permanece bloqueada.

No se requieren columnas ni tablas adicionales. La cuenta del servidor requiere permiso de lectura, escritura y borrado de temporales en la carpeta administrada. El rol PostgreSQL reutiliza las concesiones de documento y auditoría del script de A.6, además de la consulta del préstamo relacionada. Las concesiones de ejecución se verifican en la instalación aislada.

## Préstamos

El cliente común rechaza rutas sin barra inicial para preservar el origen. Préstamos ahora utiliza rutas /prestamos y /configuracion, con el mismo HTTPS y autenticación que Compras. Se retiró la ruta alternativa mediante HttpClient. La vista tiene un solo encabezado, filtros de trabajador y categoría, controles de fecha, estado de carga o vacío y acciones sujetas a la selección. Se conservan los estados y reglas de aprobación y devolución del módulo.

## Aceptación pendiente

- Registrar la salida mixta con una talla disponible, primero con una línea inválida y luego con ambas válidas. Comprobar la conservación de saldos ante el fallo y un movimiento con dos detalles en el caso válido.
- Adjuntar un PDF sintético, retirarlo antes de registrar y volver a seleccionarlo. Abrir el documento guardado con el propietario o administrador y confirmar que otra cuenta no obtiene el contenido. Probar una extensión no admitida, un exceso del límite y el reintento de una carga.
- Abrir Préstamos sin selección y con solicitudes pendientes, aprobadas y devueltas. Comprobar filtros y acciones. Adjuntar y abrir evidencia desde Préstamos y Devoluciones.
