# F.1 — Infraestructura de pruebas PostgreSQL

## Esquema, datos y aislamiento

El fixture anterior instalaba las migraciones históricas, usaba la cuenta aprovisionadora para operar y sembraba catálogos mínimos. Una prueba de préstamos dependía de una base persistente aprovisionada aparte. Este procedimiento prueba la instalación basada en SQL y permite detectar permisos insuficientes que el propietario de las tablas no encuentra.

La fuente de construcción es `database/01_schema.sql`. El fixture aplica ese script una vez en una base vacía. La suite de aceptación verificó las 27 tablas y el conjunto de columnas del modelo relacional de EF Core frente a `information_schema`, así como los conteos de restricciones CHECK, restricciones únicas e índices. Quedan pendientes el cotejo con cada instalación existente y la reconciliación de `__EFMigrationsHistory`.

Cada fixture crea `rerum_test_<32 caracteres hexadecimales>` desde `template0` y registra el comentario `RERUM F.1:<identificador>`. Comprueba identidad del destino antes de aplicar el SQL. Los scripts propios vuelven a comprobar nombre, marca y propietario. La cuenta operativa se abre y se verifica antes de exponer el contexto a las pruebas. Cada contexto usa una conexión sin pooling. Los casos de una misma clase comparten base y las clases tienen bases independientes. Las carreras abren contextos separados.

La semilla común contiene tres estados de préstamo y dos configuraciones. Los casos construyen cuentas, relaciones y operaciones sintéticas según su escenario. Los flujos de autenticación generan hashes con el servicio del proyecto. Los valores de relleno de escenarios que nunca autentican carecen de credenciales utilizables. Las pruebas de importación usan libros sintéticos. La aceptación específica sobre el libro institucional requiere `RERUM_INVENTARIO_XLSX` y una ruta autorizada.

## Privilegios

Las columnas exactas están en [PrivilegiosPruebas.sql](../scripts/pruebas-postgresql/PrivilegiosPruebas.sql). La matriz combina los flujos del código y los permisos de auditoría, adquisiciones y movimientos ya documentados. Su equivalencia con los privilegios efectivos del despliegue queda pendiente de la validación real.

| Responsabilidad | Privilegios de la cuenta operativa |
|---|---|
| Conexión y lectura | CONNECT de la base temporal, USAGE de `public` y SELECT en las tablas que usa la API, incluidos seguridad, reportes y catálogos. |
| Usuarios y sesiones | INSERT por columnas en cuentas y sesiones, UPDATE de datos editables y del ciclo de autenticación. DELETE de cuentas prohibido. `UPDATE(es_presidente)` se limita a la transferencia validada por la API y su transacción; el permiso por columna no sustituye la autorización presidencial de aplicación. |
| Catálogos, trabajadores y proveedores | Altas y cambios por columnas. DELETE solo de áreas de trabajo cuando el flujo y la integridad referencial lo permiten. |
| Inventario | Altas y actualización de atributos editables, existencias y estado. DELETE solo en producto para baja física y relaciones de talla para agotamiento. |
| Compras, movimientos, préstamos y bajas | Altas de cabeceras y detalles por columnas. Actualización parcial de aprobación, devolución o referencia de baja según corresponda. |
| Documentos, importaciones y respaldos | Registro por columnas y cambios acotados de documento o respaldo. |
| Configuración y auditoría | Cambio de valores de configuración existentes. SELECT e INSERT por columnas en auditoría. UPDATE, DELETE y TRUNCATE denegados en auditoría. |
| Secuencias y DDL | USAGE en secuencias de identidad asociadas a altas permitidas. Sin propiedad, DDL, roles administrativos ni acceso para asumir al propietario. |

El mantenedor posee sus bases temporales y puede sembrar datos fuera de los flujos de negocio cuando lo requiere una prueba. Se recomienda un login dedicado con CREATEDB. El operador debe ser otro login sin membresías ni atributos administrativos. La aplicación sigue siendo responsable de distinguir administrador, asistente, solo lectura y presidencia.

## Ejecución autorizada

El administrador del entorno debe proporcionar la instancia PostgreSQL local **aislada** en `127.0.0.1:5433`, una base de control vacía `rerum_test_control` y los logins `rerum_test_mantenedor` y `rerum_test_operador`. Ambos deben poder conectarse al servidor. El fixture rechaza una cadena dirigida a otra base de control, host o puerto.

```powershell
$puertoRerumF1 = 5433
function Nueva-ConexionRerumF1([pscredential]$cuenta, [int]$puerto) {
    if (-not $cuenta) { throw 'Falta una cuenta autorizada de pruebas.' }
    $cadena = [System.Data.Common.DbConnectionStringBuilder]::new()
    $cadena['Host'] = '127.0.0.1'
    $cadena['Port'] = $puerto
    $cadena['Database'] = 'rerum_test_control'
    $cadena['Username'] = $cuenta.UserName
    $cadena['Password'] = $cuenta.GetNetworkCredential().Password
    return $cadena.ConnectionString
}

try {
    $env:RERUM_TEST_CONNECTION = Nueva-ConexionRerumF1 (Get-Credential -Message 'Mantenedor PostgreSQL aislado') $puertoRerumF1
    $env:RERUM_TEST_OPERATIVA = Nueva-ConexionRerumF1 (Get-Credential -Message 'Operador PostgreSQL aislado') $puertoRerumF1
    Remove-Item Env:RERUM_TEST_AUTORIZAR_RESTAURACION,Env:RERUM_INVENTARIO_XLSX -ErrorAction SilentlyContinue
    $env:RERUM_TEST_AUTORIZAR_TEMPORALES = 'SI'
    dotnet test Rerum.sln
    if ($LASTEXITCODE -ne 0) { throw 'La suite de RERUM falló.' }
}
finally {
    Remove-Item Env:RERUM_TEST_AUTORIZAR_TEMPORALES,Env:RERUM_TEST_CONNECTION,Env:RERUM_TEST_OPERATIVA -ErrorAction SilentlyContinue
}
```

Para ejecutar el procedimiento reutilizable, desde la raíz del repositorio use `powershell -ExecutionPolicy Bypass -File scripts/validacion/Validar-Rerum.ps1 -Modo Completa`. El script solicita una vez las dos cuentas con `Get-Credential`, ejecuta restore/build/formato y las suites unitarias, WPF y PostgreSQL, y guarda resultados TRX en `%TEMP%\rerum-validacion-resultados`. Los modos funcionales usan `-Modo Usuarios`, `Inventario`, `Compras`, `Movimientos`, `Prestamos`, `Bajas` o `Importacion`; `-Modo WPF` ejecuta las pruebas STA. `-SinPostgreSQL` se reserva a una validación sin base y no acredita integración real.

Las dos pruebas que invocan `pg_restore` quedan reservadas a una autorización separada mediante `RERUM_TEST_AUTORIZAR_RESTAURACION=SI`. Ese procedimiento histórico usa el catálogo `postgres` para mantenimiento de la restauración y requiere revisión específica de su aislamiento antes de habilitarlo. No forma parte de la ejecución anterior.

## Recuperación tras una interrupción

El fixture cierra conexiones y elimina por nombre exacto solo si el nombre, comentario y dueño coinciden. Ante interrupción, recupere el identificador exacto desde la ejecución y conéctese a `rerum_test_control` como el mantenedor autorizado. Revise los resultados de la siguiente consulta. Si falló la escritura de la marca, conserve el recurso hasta confirmar su origen mediante el registro de la ejecución.

```sql
SELECT datname, pg_get_userbyid(datdba) AS propietario, shobj_description(oid, 'pg_database') AS marca
FROM pg_database
WHERE datname = 'rerum_test_<identificador_exacto>'
  AND datname ~ '^rerum_test_[0-9a-f]{32}$'
  AND datdba = (current_user::regrole)::oid
  AND shobj_description(oid, 'pg_database') = 'RERUM F.1:' || substring(datname FROM 12);
```

Con una única coincidencia, el proceso de prueba detenido y todas sus conexiones cerradas, ejecute `DROP DATABASE "rerum_test_<identificador_exacto>";` desde la conexión de control, sustituyendo el identificador. Si no hay coincidencia, detenga la limpieza. Evite borrar por prefijo o forzar el cierre de sesiones.

Si se necesita contrastar una instalación real, el desarrollador puede solicitar un volcado de **solo estructura** a la cuenta autorizada de esa instalación. El volcado no sirve como copia de datos ni debe aplicarse a una base.

```powershell
pg_dump --schema-only --no-owner --no-privileges --schema=public --exclude-table='public."__EFMigrationsHistory"' --host=127.0.0.1 --port=5432 --username=ROL_LECTURA_AUTORIZADO --password --dbname=rerum --file="$env:TEMP/rerum-esquema-revision.sql"
```

## Cobertura y límites

- El cambio de persistencia conserva la detección de cambios de EF Core para entidades rastreadas. Un caso local verifica que al reducir el saldo se modifica solo `cantidad_actual`. Los flujos de préstamos, trabajadores, configuración y sesiones ejercitan también la matriz operativa cuando se habilita PostgreSQL.
- Hay casos preparados para doble aprobación de compra, movimiento, préstamo y baja, y salidas concurrentes por medida y por talla. El caso de movimiento mixto comprueba que una salida rechazada deja el saldo y la cabecera anteriores. El repositorio conserva el orden de bloqueos existente de `INVENTARIO_ACTIVOS`.
- Pendientes de pruebas cruzadas específicas: préstamos simultáneos del mismo activo, compra contra movimiento, baja con préstamo activo concurrente, importación contra inventario y revocación durante una operación autorizada. La carrera de login contra restablecimiento existente cubre un escenario distinto.
- Pendiente la prueba PostgreSQL de rollback integral con cabecera, detalles, auditoría, disponibilidad y archivos. Los archivos requieren compensación aparte de la transacción y deben preservarse cuando el resultado de COMMIT sea incierto. Conservada la limitación de agotamiento por talla y la ratificación formal de la autoautorización.
- Los permisos se validaron para los flujos ejecutados en la instancia aislada. La equivalencia con las concesiones de cada instalación existente sigue pendiente.

## Aceptación de F.1

El desarrollador ejecutó el procedimiento autorizado en PostgreSQL 17 aislado en `localhost:5433`, con cuentas distintas para mantenimiento y operación. Confirmó **464 pruebas, 461 aprobadas, 0 fallidas y 3 omitidas**, en 77,5 segundos de pruebas y 79 segundos en total. La compilación fue satisfactoria.

La aceptación comprende el aprovisionamiento desde SQL y el acceso de la API a la base temporal, la concordancia de tablas y columnas, la autenticación y la revocación de sesiones, el alta y las mutaciones concurrentes de cuentas, los catálogos, los productos, los trabajadores y las compras. También comprende las dobles aprobaciones de compra, movimiento, préstamo y baja, las salidas concurrentes con saldo insuficiente por medida y por talla, la persistencia de préstamos y documentos, la consulta de indicadores, la inmutabilidad de auditoría y el rollback de base de datos en los casos de fallo de auditoría y de reversión de una transacción de unidad de trabajo.

| Caso omitido | Condición para ejecutarlo |
| --- | --- |
| `RespaldosPostgresTests.GeneraVerificaYRestauraEnUnaBaseTemporalQueLuegoElimina` | Autorización independiente con `RERUM_TEST_AUTORIZAR_RESTAURACION=SI`, además de las conexiones aisladas y el acceso del mantenedor al catálogo `postgres` de esa instancia. Requiere `pg_dump` y `pg_restore`. |
| `RespaldosPostgresTests.ArchivoInvalidoNoDejaLaBaseTemporalDeRestauracion` | Misma autorización independiente y acceso aislado de mantenimiento. Requiere `pg_restore` y usa un archivo inválido sintético. |
| `BajasImportacionApiTests.LectorExcelLeeElLibroRealCuandoSeConfiguraSuRuta` | Establecer `RERUM_INVENTARIO_XLSX` con la ruta a una copia autorizada del libro institucional. |

F.1 queda aceptado para la cobertura ejecutada. Permanecen pendientes las carreras cruzadas enumeradas arriba, el rollback documental integral, la restauración opcional, la reconciliación del historial EF Core, el agotamiento completo por talla y la ratificación formal de la autoautorización.

## Comprobaciones previas de Codex sin PostgreSQL

- La restauración de dependencias, la compilación con 0 advertencias y 0 errores, la verificación de formato y las comprobaciones de diferencias Git finalizaron correctamente.
- La comprobación estática de la matriz confirmó 27 tablas y la existencia de cada columna especificada para escritura.
- La ejecución sin PostgreSQL obtuvo 304 pruebas unitarias aprobadas y 74 pruebas de integración aprobadas, incluidas las de HTTP y HTTPS. Hubo 31 omisiones por PostgreSQL, restauración opcional y archivo institucional. En la ejecución conjunta, WPF obtuvo 54 aprobadas y un tiempo de espera agotado en el selector de activos.
- La repetición de WPF por separado obtuvo 55 de 55 aprobadas. El tiempo de espera agotado en la ejecución conjunta no se reprodujo.
