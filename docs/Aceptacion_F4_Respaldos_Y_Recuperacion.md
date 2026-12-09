# F.4 — Respaldos y recuperación integral

**Estado** — Aceptado por el desarrollador en el alcance implementado y probado, el 2026-12-09.

## Captura y formato

- El administrador con escritura usa `POST /respaldos/integral`. `POST /respaldos` conserva el volcado PostgreSQL histórico. El historial admite ambos formatos con los mismos campos del esquema instalado.
- En una única instancia de la API, la ventana de captura deja terminar las escrituras admitidas, rechaza nuevas escrituras con HTTP 503 y permite lecturas. El drenaje tiene un límite de 30 segundos. La captura integral cancela su trabajo tras 45 minutos y libera la ventana mediante `finally`. El historial se registra en una transacción breve posterior. Las actualizaciones técnicas de sesión pueden continuar durante consultas autenticadas y no afectan el inventario de archivos.
- `Respaldos:RaicesLocalesExclusivas` empieza en falso. Confirmarla exige que el operador verifique instancia única, escritores externos detenidos y ACL exclusivas. La API comprueba raíces locales, disco fijo en Windows, separación de la carpeta de respaldos, rutas relativas y ausencia de enlaces. Rechaza UNC, raíces remotas y archivos faltantes. Una instalación con documentos UNC queda pendiente de un mecanismo de congelación comprobable. No activar esta opción con otras instancias o escritores directos.
- El ZIP fechado contiene `postgres/base.dump` en formato custom, el subconjunto de `imagenes/` y `documentos/` referenciado por PostgreSQL, `configuracion/recuperacion.json` y `manifiesto.json` versión 1. El manifiesto incluye UUID, fecha UTC, versiones, rutas relativas, tamaños, SHA-256 y advertencias. Los límites son 20.000 entradas de datos, 64 GiB de contenido y 16 MiB de manifiesto. Se rechazan duplicados, colisiones archivo/directorio, trayectorias absolutas, escapes, enlaces, extras y faltantes. Se verifica antes de renombrar sin sobrescribir.
- El registro se compromete después del cambio de nombre. Ante un fallo de historial o commit incierto, el diagnóstico puede encontrar el archivo sin fila. `GET /respaldos/diagnostico` informa archivos sin registro, registros sin archivo y candidatos de retención. No reconcilia ni elimina. WPF distingue tipo, disponibilidad y el alcance de la última comprobación. Conservar los paquetes y su catálogo al mover las raíces. El cambio de rutas absolutas históricas exige conciliación autorizada.
- `pg_dump` y `pg_restore` se limitan a la versión mayor 17. El volcado comprueba SELECT en tablas y secuencias de `public` y comunica los objetos faltantes sin incluir credenciales. La cuenta del fixture puede tener USAGE para insertar sin disponer de SELECT de secuencia para un volcado completo. Medir los permisos efectivos en el ensayo autorizado. No se concedió ningún permiso.

## Secretos, copias y política

La configuración del ZIP se construye mediante una lista permitida de campos operativos y evidencia agregada. Reprovisionar DNS, HTTPS, firewall, raíces, rutas de herramientas, cadenas de conexión y credenciales en el equipo destino. Recuperar claves y secretos mediante custodia cifrada separada o emitirlos de nuevo. El volcado contiene información sensible de aplicación. Restringir el almacenamiento mediante ACL. SHA-256 verifica coincidencia con un manifiesto confiable. La exportación externa permanece bloqueada hasta aprobar un contenedor de cifrado autenticado y su custodia de claves. Una opción a evaluar es CMS AuthEnvelopedData con AES-GCM y certificado de destinatario, con formato e interoperabilidad aprobados antes de activarla.

La política propuesta es diaria a las 22:00 locales y retención de 30 días, con la última copia integral verificada siempre conservada. `Respaldos:HoraProgramada`, `RetencionDias`, `Carpeta` y `CarpetaSecundariaProtegida` se administran mediante configuración del servidor. La presidencia consulta la política en WPF. La edición se realiza por despliegue autorizado. La carpeta secundaria se describe en la política, pendiente de habilitar la exportación protegida.

`scripts/Ejecutar-RespaldoRerum.ps1` usa el mismo endpoint HTTPS. `-PrepararTarea` construye una definición con ejecución pendiente tras apagado e instancias superpuestas ignoradas. El instalador operativo no ha cambiado. La cuenta de tarea necesitará una credencial DPAPI de Windows provisionada para esa identidad con ACL y una cuenta RERUM dedicada. Antes de activarlo, verificar confianza TLS, la zona local del equipo, servicio disponible tras reinicio y custodia de la cuenta. `-SimularRetencion` consulta candidatos. No existe borrado automático. Volver a verificar la última copia y los candidatos antes de aprobar cualquier política de eliminación.

## Ensayo aislado y recuperación

1. El endpoint operativo `/restaurar` sigue bloqueado. `/restaurar-prueba` exige habilitación expresa en el servidor aislado y reautenticación de la presidencia. Una contraseña de confirmación inválida devuelve conflicto y conserva la sesión. La API recibe únicamente un identificador del historial. No admite cargas de paquetes externos.
2. El entorno autorizado exige `127.0.0.1:5433`, control `rerum_test_control`, rol separado `rerum_test_mantenedor` con CREATEDB y sin superusuario, PostgreSQL 17 y un comentario de control previamente aprobado que coincida con `Respaldos:IdentidadControlRestauracion`. El DBA debe verificar y establecer esa identidad por un procedimiento autorizado. Ese comentario no pertenece al esquema de tablas. No reutilizar credenciales de producción.
3. La herramienta crea un nombre aleatorio, marca la base, comprueba propietario y conexiones y restaura con `--single-transaction --exit-on-error --no-owner --no-privileges`. Verifica tablas e invariantes representativos. En ZIP también compara recuentos de productos, usuarios y operaciones, sumatoria de stock, claves externas validadas y archivos referenciados restaurados en una raíz temporal nueva. Se comprueban marca y propietario inmediatamente antes de eliminar sin FORCE. Si aparecen conexiones o la identificación falla, se comunica el residuo para revisión autorizada.
4. Para pérdida del servidor, conservar el medio original y preparar un equipo aislado nuevo. Elegir un paquete íntegro de procedencia confiable, recuperar la base y las raíces en ubicaciones nuevas y reprovisionar las credenciales, propietarios y ACL granulares desde la matriz aprobada. No restaurar roles globales ni aplicar el script histórico `database/03_roles.sql` a una base existente. Revisar permisos efectivos con la identidad operativa real y verificar login, roles, lectura de inventario, documentos e imágenes por HTTPS. Confirmar identidad TLS desde un cliente. La prueba en otro equipo, la transferencia de DNS y la promoción requieren autorización separada.
5. Los dos ensayos PostgreSQL del repositorio cubren el volcado/restauración sintéticos y la limpieza tras un archivo inválido. Aún falta validar aisladamente el flujo ZIP completo con API y PostgreSQL, recuperación de permisos efectivos, consistencia bajo carga y reinicio HTTPS. La comparación automática de contenido es representativa y no acredita equivalencia exhaustiva del catálogo o recuperación física.

## Comandos de validación

Validación focalizada segura, sin PostgreSQL:

```powershell
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File scripts/validacion/Validar-Rerum.ps1 -Modo F4Focalizado -SinPostgreSQL
```

Después de autorización expresa, con la identidad aprobada del comentario de `rerum_test_control` y herramientas PostgreSQL 17:

```powershell
$identidadF4 = Read-Host 'Identidad de control F.4 previamente verificada'
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File scripts/validacion/Validar-Rerum.ps1 -Modo F4Focalizado -EnsayoRestauracionAutorizado -IdentidadControlF4 $identidadF4
```

El modo de ensayo selecciona únicamente los dos casos PostgreSQL y solicita los roles localmente mediante `Get-Credential`. Si el preflight detecta SELECT faltante, registrar objetos y obtener aprobación antes de preparar/aplicar permisos. No convertir un fallo de permisos en una prueba omitida.

## Aceptación pendiente

- Aprobar la configuración de captura para una instancia de prueba con raíces locales y datos sintéticos.
- Verificar desde WPF con administrador, presidencia y asistente. Comprobar en ambos temas creación, historial, progreso, rechazo de duplicados y manejo de contraseña presidencial incorrecta.
- Ensayar paquete sintético íntegro y daños controlados en el entorno aislado, y confirmar limpieza, auditoría y ausencia de cambios en bases y raíces operativas.
- Cotejar requisitos con los documentos institucionales firmados cuando estén disponibles. Preservar F.5 para la recuperación física y promoción autorizadas.

### Evidencia focalizada

`20261208-214009-308` registra restore desde caché, compilación con 0 advertencias y 0 errores, formato correcto y 34 pruebas aprobadas (14 unitarias, 1 Desktop WPF y 19 de integración sin PostgreSQL), 0 fallidas y 0 omitidas en el filtro. Se corrigieron bloqueos de salida mediante artefactos separados y los hallazgos de formato de la revisión inicial. Los dos ensayos PostgreSQL quedaron fuera del filtro seguro. Sigue pendiente validar la captura y recuperación integrales con PostgreSQL aislado y la aceptación interactiva del módulo.

### Ensayo PostgreSQL y corrección de lectura de secuencias

El TRX `20261208-223418-896` registra restore, compilación y formato correctos, con 1 ensayo aprobado, 1 fallido y 0 omitidos. `ArchivoInvalidoNoDejaLaBaseTemporalDeRestauracion` pasó. `GeneraVerificaYRestauraEnUnaBaseTemporalQueLuegoElimina` falló en el control preventivo de generación, porque al operador le faltaba `SELECT` en las 19 secuencias que el TRX identifica. `pg_dump` necesita leer el estado de las secuencias para incluirlo en el volcado.

`scripts/pruebas-postgresql/PrivilegiosPruebas.sql` prepara solo `SELECT` para esas 19 secuencias y para el operador validado por el script. Conserva los permisos existentes y las comprobaciones de nombre, marca y propietario de la base temporal. El fixture invoca el script después de verificar la base creada por esa ejecución. Este ajuste corresponde al aprovisionamiento aislado de pruebas. Los privilegios efectivos del entorno operativo real requieren su propia revisión y autorización.

La comprobación posterior del desarrollador confirmó que no quedaron nuevos residuos. El residuo previo de F.1 se mantuvo fuera de esta intervención. La corrección se revisó estáticamente y queda pendiente repetir los dos ensayos autorizados.

## Evidencia PostgreSQL aprobada y ensayo ZIP

El informe `%LOCALAPPDATA%\Temp\rerum-validacion-resultados\20261208-225608-111` registra restore, compilación y formato correctos y 2 pruebas aprobadas, 0 fallidas y 0 omitidas. Pasaron `GeneraVerificaYRestauraEnUnaBaseTemporalQueLuegoElimina` y `ArchivoInvalidoNoDejaLaBaseTemporalDeRestauracion`. Se comprobó la recuperación de un volcado PostgreSQL y la limpieza ante archivo inválido. Esta ejecución precede al ensayo ZIP nuevo y complementa las 34 pruebas focalizadas sin PostgreSQL.

El escenario ZIP usa Kestrel con HTTPS real en loopback, puerto efímero, certificado sintético fijado por igualdad de certificado y comprobación de nombre, inicio de sesión real y operaciones autenticadas. Crea datos y archivos sintéticos en recursos propios del fixture, verifica el ZIP y comprueba registros, cuatro secuencias representativas y SHA-256 de los archivos recuperados mientras el destino temporal está vivo. El observador existe solo en la composición de pruebas. Los endpoints, la restauración y la limpieza siguen su flujo normal. El caso comprueba la eliminación de su base de recuperación. El fixture conserva la limpieza de la base fuente.

Tras autorizar el ensayo ZIP, desde la raíz del repositorio:

```powershell
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File scripts/validacion/Validar-Rerum.ps1 -Modo F4Focalizado -EnsayoRestauracionAutorizado -ZipIntegral -IdentidadControlF4 'RERUM-F4-CONTROL-AISLADO-5433'
```

Ese comando selecciona únicamente `RespaldoZipHttpsTests.CapturaVerificaYRestauraUnZipPorHttps` y solicita ambas credenciales mediante `Get-Credential`. La aceptación HTTPS y WPF con el certificado y el cliente del entorno manual sigue pendiente. También quedan pendientes la recuperación física y la exportación cifrada. La automatización está preparada y su activación requiere autorización.

## Preparar la API manual de WPF

Desde una **consola PowerShell nueva** en la raíz del repositorio, con el puerto 7246 libre. Indicar las raíces locales existentes del entorno manual que correspondan a las referencias de esa base. El directorio de respaldo se crea por ejecución. La comprobación del certificado es de solo lectura. Si falla, resolver primero la confianza del certificado para `localhost`.

```powershell
dotnet dev-certs https --check --trust
if ($LASTEXITCODE -ne 0) { throw 'Falta un certificado HTTPS de desarrollo válido y confiable para localhost.' }

$imagenesF4 = Get-Item -LiteralPath (Read-Host 'Ruta local de imágenes del entorno manual') -ErrorAction Stop
$documentosF4 = Get-Item -LiteralPath (Read-Host 'Ruta local de documentos del entorno manual') -ErrorAction Stop
if (-not $imagenesF4.PSIsContainer -or -not $documentosF4.PSIsContainer) { throw 'Se requieren dos directorios locales existentes.' }

$binPgF4 = Join-Path $env:ProgramFiles 'PostgreSQL\17\bin'
$env:Respaldos__RutaPgDump = (Get-Item -LiteralPath (Join-Path $binPgF4 'pg_dump.exe') -ErrorAction Stop).FullName
$env:Respaldos__RutaPgRestore = (Get-Item -LiteralPath (Join-Path $binPgF4 'pg_restore.exe') -ErrorAction Stop).FullName
$env:Archivos__Imagenes = $imagenesF4.FullName
$env:Archivos__Documentos = $documentosF4.FullName
$env:Respaldos__Carpeta = (New-Item -ItemType Directory -Path (
    Join-Path $env:LOCALAPPDATA ('Rerum-F4-Manual-' + [guid]::NewGuid().ToString('N'))
)).FullName

# Cambiar manualmente a 'true' solo después de verificar exclusividad y autorizar la captura.
$env:Respaldos__RaicesLocalesExclusivas = 'false'
$env:Respaldos__HabilitarEnsayoAislado = 'false'
$env:ASPNETCORE_ENVIRONMENT = 'Production'
$env:DOTNET_ENVIRONMENT = 'Production'

$secretoF4 = Read-Host 'Contraseña local de rerum_manual_app' -AsSecureString
$conexionF4 = [System.Data.Common.DbConnectionStringBuilder]::new()
try {
    $conexionF4['Host'] = '127.0.0.1'
    $conexionF4['Port'] = 5432
    $conexionF4['Database'] = 'rerum_pruebas_manual'
    $conexionF4['Username'] = 'rerum_manual_app'
    $conexionF4['Password'] = [System.Net.NetworkCredential]::new('', $secretoF4).Password
    $env:ConnectionStrings__Rerum = $conexionF4.ConnectionString
    dotnet run --project src/Rerum.Server/Rerum.Server.csproj --no-launch-profile -- --urls=https://localhost:7246 --ConnectionStrings:RerumMantenimiento=
} finally {
    Remove-Item Env:ConnectionStrings__Rerum -ErrorAction SilentlyContinue
    $conexionF4.Clear()
    $secretoF4.Dispose()
}
```

Para permitir capturas integrales manuales, ajustar `Respaldos__RaicesLocalesExclusivas=true` **antes de iniciar la API** solo cuando las tres raíces sean locales en disco fijo, estén libres de enlaces o puntos de reanálisis, el respaldo esté separado de imágenes y documentos, se haya verificado la ACL exclusiva, haya una sola instancia y se hayan detenido los escritores externos. Confirmar que todos los archivos referenciados por la base de pruebas existen dentro de esas raíces. La cuenta de mantenimiento queda vacía y el ensayo aislado deshabilitado incluso tras autorizar la captura manual.

### Preflight manual de permisos de solo lectura

```powershell
& "$env:ProgramFiles\PostgreSQL\17\bin\psql.exe" -X -W -v ON_ERROR_STOP=1 -h 127.0.0.1 -p 5432 -d rerum_pruebas_manual -U rerum_manual_app
```

```sql
BEGIN READ ONLY;
SELECT current_database(), current_user, inet_server_addr(), inet_server_port();
SELECT n.nspname AS esquema, c.relname AS objeto, c.relkind AS tipo
FROM pg_catalog.pg_class AS c
JOIN pg_catalog.pg_namespace AS n ON n.oid = c.relnamespace
WHERE current_database() = 'rerum_pruebas_manual'
  AND current_user = 'rerum_manual_app'
  AND inet_server_addr() = '127.0.0.1'::inet AND inet_server_port() = 5432
  AND n.nspname = 'public'
  AND ((c.relkind IN ('r', 'p', 'm') AND NOT has_table_privilege(c.oid, 'SELECT'))
       OR (c.relkind = 'S' AND NOT has_sequence_privilege(c.oid, 'SELECT')))
ORDER BY esquema, objeto;
ROLLBACK;
```

### Recorrido WPF

1. Comprobar `https://localhost:7246/health/ready` desde otra consola con `Invoke-RestMethod` y conectar WPF a esa misma URL. Confirmar la identidad TLS antes de iniciar sesión.
2. **Administrador** — abrir Respaldos y comprobar historial. Tras autorizar la captura y verificar permisos, crear un ZIP sintético en la carpeta de pruebas, comprobar progreso y verificar el paquete. Confirmar que no dispone de autorización presidencial.
3. **Presidente** — comprobar historial, verificación y consulta de política. Verificar que el ensayo está deshabilitado en esta API manual. Reservar la restauración y la confirmación presidencial para el entorno aislado con autorización técnica.
4. **Asistente** — confirmar que Respaldos no aparece y que la API deniega acceso con una sesión de asistente. Probar ambos temas y dejar los archivos e informes en la carpeta exclusiva de pruebas.

## Cierre aceptado — 2026-12-09

La regresión completa `20261209-001526-121` pasó restore, compilación y formato. Registró 320 unitarias, 63 Desktop WPF y 135 de integración aprobadas. Total de 522 casos, con **518 aprobadas, 0 fallidas y 4 omitidas**.

El TRX identifica estas omisiones:

- `RespaldosPostgresTests.GeneraVerificaYRestauraEnUnaBaseTemporalQueLuegoElimina` — restauración sintética que requiere autorización separada.
- `RespaldosPostgresTests.ArchivoInvalidoNoDejaLaBaseTemporalDeRestauracion` — restauración sintética que requiere autorización separada.
- `RespaldoZipHttpsTests.CapturaVerificaYRestauraUnZipPorHttps` — restauración sintética que requiere autorización separada.
- `BajasImportacionApiTests.LectorExcelLeeElLibroRealCuandoSeConfiguraSuRuta` — aceptación externa que requiere un archivo autorizado mediante `RERUM_INVENTARIO_XLSX`.

La focalizada `20261208-214009-308` aprobó 34 casos. Los dos ensayos PostgreSQL se aprobaron en `20261208-225608-111`. El ensayo integral ZIP por HTTPS real se aprobó en `20261208-233334-547` y comprobó registros, secuencias, imágenes, documentos, manifiesto, configuración depurada y SHA-256. Se comprobó la limpieza de bases temporales. Estas ejecuciones son evidencia independiente y sus conteos quedan fuera del total de la regresión completa.

El desarrollador comprobó en WPF la generación, el historial, la existencia del ZIP, su fecha, tamaño y estado de integridad. El respaldo `respaldo001-09-12-2026-00-06.zip` se generó el 09/12/2026 a las 00:06:06 y mide 164738 bytes. Confirmó la política propuesta diaria a las 22:00 y de 30 días, la diferenciación de acciones administrativas y presidenciales, la solicitud de contraseña presidencial y la respuesta «No configurado» en la API manual con el ensayo deshabilitado. El entorno manual recibió SELECT sobre las 19 secuencias necesarias para el volcado y se verificó la denegación de UPDATE. El almacenamiento se mantuvo en una carpeta independiente protegida por ACL de Windows. Los tres documentos referenciados se copiaron y verificaron mediante SHA-256.

Siguen pendientes la activación autorizada de respaldos automáticos y retención efectiva, la exportación externa cifrada y su custodia de claves, la congelación verificable de UNC, la recuperación en otro servidor y la comprobación de sus permisos efectivos, el cotejo institucional y la limpieza autorizada del residuo anterior de F.1. Las mejoras de presentación pasan a la [deuda de F.6](Deuda_Tecnica_Y_Validacion_Final.md#pendientes-para-f6).
