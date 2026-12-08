# F.2 — Aceptación de módulos operativos

## Cierre aceptado por el desarrollador — 2026-12-08

El desarrollador acepta F.2, incluida la jerarquía presidencial, desde WPF. La regresión completa final, ejecutada después de la corrección de reautenticación y la normalización CRLF de `ClienteUsuariosApiTests.cs`, corresponde al informe `20261208-171327-870`: restore, build y formato correctos; 317 unitarias y 62 Desktop WPF aprobadas; 117 de integración aprobadas y 3 omitidas justificadamente. Total: 496 aprobadas, 0 fallidas y 3 omitidas. El informe anterior `20261208-162152-233` (494/0/3) queda como evidencia histórica, no como validación final.

El desarrollador confirma que los privilegios PostgreSQL necesarios fueron aplicados y comprobados en el entorno manual; la transferencia presidencial y el ascenso/degradación de administradores fueron aceptados desde WPF. La corrección para que una contraseña de confirmación incorrecta no cierre una sesión presidencial válida también fue aceptada manualmente. La validación focalizada disponible tras esa corrección registró 2 pruebas API y 2 pruebas Desktop aprobadas, sin fallos; la focalizada API final se conserva en `%TEMP%\rerum-validacion-resultados\reauth-f2-api-final`. No existe una regresión completa posterior a esa corrección en el informe citado.

La presidencia es una facultad de `r_admin`. El presidente activo puede designar, cambiar rol, desactivar y restablecer la contraseña de otras cuentas administrativas; los administradores ordinarios gestionan asistentes y solo editan su perfil permitido. Los flujos presidenciales reautentican y auditan las decisiones. El cambio de rol revoca las sesiones del objetivo. Una contraseña de confirmación incorrecta produce un error de negocio recuperable y conserva la sesión válida; una sesión realmente expirada o revocada conserva el tratamiento de autenticación correspondiente.

Permanecen como deuda técnica los puntos no cubiertos por la aceptación de F.2, incluidos descubrimiento y pruebas LAN, recuperación integral de respaldos, reconciliación de historial EF Core, rollback documental y concurrencia cruzada, y las reglas de negocio pendientes ya enumeradas en `Deuda_Tecnica_Y_Validacion_Final.md`. No se inicia F.3 en este cierre.

Ejecutar las pruebas automatizadas contra bases temporales mediante [el procedimiento de F.1](Infraestructura_Pruebas_PostgreSQL.md). Para el recorrido WPF, usar una instancia y una base de aceptación desechables y autorizadas, con la API HTTPS, operador granular y datos sintéticos. Reservar las cuentas de preparación para semillas. Usar administrador, asistente con escritura y asistente en solo lectura. Al terminar, retirar las credenciales de proceso y los archivos de prueba. Revisar la navegación y los formularios en ambos temas.

| Módulo | Procedimiento y resultado esperado |
| --- | --- |
| Usuarios | Crear un administrador y un asistente sintéticos. Buscar por nombre, rol y estado. Editar campos permitidos, cambiar solo lectura, desactivar y volver a activar. Restablecer la contraseña temporal, confirmar revocación y cambio obligatorio. Verificar que la cuenta presidencial conserva su protección y que el asistente carece de administración de cuentas. |
| Trabajadores y áreas | Crear un área con el directorio vacío y registrarle un trabajador. Editar, desactivar y filtrar por área, nombre e identificación. Intentar duplicar la identificación y eliminar el área ocupada. Eliminar un área vacía de prueba y verificar auditoría. Abrir los selectores existentes en Movimientos y Préstamos. |
| Bajas | Buscar por nombre y código, incluido Enter en modo Escanear. Verificar categoría, disponibilidad, saldo y modalidad en la revisión previa. Cancelar una baja, registrar una lógica y abrir su detalle en historial. Probar una baja física sintética dentro del plazo, otra fuera del plazo y otra con relaciones. Probar el bloqueo de la baja incompatible con un préstamo de varios activos. |
| Importación | Crear un libro .xlsx de prueba con la hoja configurada y datos desde la fila 4. En columnas A–F usar consecutivo, cantidad, descripción, área, prefijo y código. Incluir una fila válida, una sin descripción, un código repetido y códigos reservados por un alias comercial y una baja. Comprobar la vista previa, cancelar, confirmar la importación parcial vigente y revisar resultado y auditoría. Reintentar el mismo libro y verificar que el inventario carece de duplicados. |
| Aprobaciones | Preparar solicitudes sintéticas de compra, movimiento, reposición, préstamo y baja cuando los servicios las admitan. Buscar y filtrar por tipo, solicitante y fechas. Abrir el detalle, aprobar una compra y una reposición por talla en sus diálogos específicos, y rechazar otra solicitud con motivo. Reabrir la lista y verificar aplicación única y auditoría. El asistente consulta sus operaciones desde los módulos permitidos. |
| Inventario | Dar de baja definitivamente un consumible con dos tallas. Verificar saldo general cero, ausencia de saldos positivos por talla, estado de baja y detalle anterior en auditoría. Repetir con una salida ordinaria y comprobar que sigue las reglas anteriores de agotamiento. Probar doble decisión de una solicitud desde dos sesiones de prueba y comprobar stock e historial. |

La baja física conserva `BAJA_FISICA_HORAS`, con 48 horas por defecto y 0 para desactivarla. El alcance histórico citaba siete días. La decisión administrativa de 48 horas consta en la guía de arquitectura. Continúa aplicándose el cierre por pérdida para un préstamo de un solo activo cuando procede. La variante de varios activos conserva su bloqueo.

En una baja lógica definitiva se retiran las relaciones de talla con saldo positivo y se registra el desglose previo en auditoría dentro de la misma transacción. El producto sigue en estado de baja. Para un producto activo que agota todas sus tallas, sigue pendiente acordar si se conserva la modalidad con un mecanismo operativo aprobado o se exige reclasificación explícita al reponer. Se conserva el bloqueo vigente.

El libro admitido representa activos individuales. La importación conserva el flujo vigente de filas válidas y vuelve a validar al confirmar bajo los bloqueos existentes. La gestión de consumibles por talla o medida corresponde a los flujos de inventario habituales. El listado global conserva la política de administrador con escritura de `/aprobaciones/pendientes`. Los historiales resueltos se consultan en los módulos específicos.

La baja definitiva usa el `DELETE` existente en `talla_producto` y el `INSERT` de auditoría. La importación consulta los códigos alternos e históricos con los permisos de lectura existentes. El servidor rechaza la designación presidencial desde la creación o edición ordinaria. La transferencia específica modifica `administracion.es_presidente`; el rol operativo necesita UPDATE únicamente de esa columna. La concesión está preparada en los scripts de pruebas y de aceptación manual, sin ejecutarlos sobre una base instalada. La aplicación requiere aprobación separada antes de aplicar la matriz a `rerum_pruebas_manual`.

La aceptación real sigue pendiente. Quedaron preparadas las pruebas PostgreSQL de baja por talla, creación de área con directorio vacío, rechazo de eliminación con trabajadores asociados y rollback de importación con un libro sintético y un fallo de auditoría. Sigue pendiente ejecutarlas con las cuentas autorizadas. También quedan pendientes las regresiones cruzadas aún sin prueba, el rollback documental integral, la reconciliación de EF Core y la ratificación de la autoautorización. El dashboard y las alertas quedan para su bloque posterior, una vez estabilizados los datos de las operaciones y los criterios de consumo.

### Correcciones F.2 en curso

- El registro manual disponible para `0HNQL6M4L043K:00000006` confirma un `DbUpdateException`/`42501` en un POST y estado 500, sin tabla, columna ni restricción. No identifica la acción del formulario, por lo que no se afirma una causa exacta. Edición de nombres, teléfono, cargo, estado y solo lectura usa columnas UPDATE permitidas; desactivación y restablecimiento también actualizan sesiones en columnas permitidas. La asignación o transferencia presidencial podía actualizar `administracion.es_presidente`, excluida intencionalmente de UPDATE. Mientras esa decisión siga pendiente, WPF oculta o deshabilita esa asignación y la API rechaza creación, transferencia o desactivación presidencial; tampoco asigna automáticamente el cargo a otra cuenta. No se amplió el permiso. El diagnóstico de logs ahora registra los metadatos técnicos sanitizados del objeto denegado si PostgreSQL los presenta. El desarrollador debe repetir por separado crear, editar, activar/desactivar y restablecer contraseña para identificar la acción original.
- El servidor ya detecta el área con trabajadores y lanza una regla específica. El endpoint sustituía ese texto por un conflicto genérico; ahora devuelve el mensaje funcional: «No se puede eliminar esta área porque tiene trabajadores asociados. Reasigne los trabajadores a otra área antes de eliminarla.» La eliminación en cascada y las reasignaciones automáticas siguen prohibidas.
- `area_trabajo` y `categoria_area` son tablas distintas: la primera alimenta trabajadores; la segunda organiza categorías de inventario. No existe sincronización entre ellas. No copiar registros ni unificarlas sin una decisión de arquitectura.
- La eliminación física valida plazo y reporta la relación bloqueante identificada: compra, préstamo, movimiento, baja histórica, código comercial, fecha, medida o talla. Un activo registrado mediante compra tiene detalle histórico y, por tanto, no es elegible para borrado físico con el flujo actual; ese historial se conserva. La eliminación física sigue siendo alcanzable solo para un producto sintético reciente, sin relaciones, dentro de `BAJA_FISICA_HORAS` (48 por defecto). No se ejecutó contra ninguna base.
- La selección Excel almacena una instantánea de bytes limitada a 10 MiB y envía esa misma instantánea para previsualizar y confirmar; repetir la vista previa no reabre el archivo. Seleccionar un archivo nuevo invalida la vista anterior. Los errores locales ahora distinguen archivo inexistente, carpeta ausente, permisos, bloqueo exclusivo, lectura general y desconexión del servidor. El servidor vuelve a validar al confirmar. La aceptación con archivo abierto, corrupto y la confirmación real siguen pendientes.
- Movimientos ya no ofrece reposiciones nuevas y la API las rechaza con respuesta de negocio. Las consultas históricas se conservan. Las reposiciones pendientes preexistentes requieren una decisión explícita de transición; no se ha inspeccionado ni cambiado su estado. Compras conserva su flujo de reposición. La salida pendiente por talla permanece bloqueada porque `sal_d_prod` solo persiste el total.
- Aceptación PostgreSQL posterior a los cambios aún no ejecutada. Los resultados anteriores (477 descubiertas, 444 aprobadas sin PostgreSQL, 33 omitidas) no validan estas modificaciones.
- El manejador de errores ahora añade a logs 42501 el nombre de columna reportado por PostgreSQL y, solo si el mensaje cumple un patrón estricto de permiso denegado, el objeto técnico. No registra texto SQL, parámetros ni valores. La repetición manual sigue siendo necesaria para identificar la operación y columna que falló.
- El bloqueo reportado en `0HNQL8N67A18A:00000001` sí tiene causa confirmada en el código: `AsegurarPresidenteActivo` se ejecutaba después de altas y ediciones ordinarias y lanzaba una excepción si ninguna cuenta era presidente activa. Se eliminaron esas llamadas y el método; los usuarios nuevos nacen con `es_presidente=false`, las ediciones no cambian esa columna y la falta de presidencia ya no impide administrar usuarios. Siguen rechazados los cambios explícitos de presidencia y la desactivación de un presidente; no se añadió ningún permiso SQL.
- El alta WPF ahora puede enviar el formulario manteniéndolo abierto ante un rechazo recuperable del servidor. Conserva cédula, nombres, rol, teléfono, cargo y usuario para corregir y reintentar; limpia el campo y descarta el objeto de solicitud que contiene la contraseña. La vista-modelo distingue un alta confirmada de un fallo posterior al recargar el listado.
- Se añadieron pruebas unitarias de altas ordinarias como administrador/asistente, edición, activación/desactivación, solo lectura y restablecimiento/revocación sin presidente activo; se cambió el caso de último administrador para que compruebe la política sin presidente. Se preparó una prueba PostgreSQL con el rol granular que crea un administrador ordinario y comprueba que la cuenta preexistente y la nueva mantienen `es_presidente=false`.
- Verificación de esta corrección: formato verificado; compilación con 0 advertencias y 0 errores; 312 pruebas unitarias y 60 WPF aprobadas; 77 pruebas de integración HTTP/HTTPS aprobadas y 34 omitidas. La omisión adicional corresponde a la nueva prueba PostgreSQL de rol granular. No se configuraron conexiones a PostgreSQL, no se ejecutaron scripts de privilegios y no se consultaron ni alteraron las bases manuales.
- Validación en directorio temporal: `dotnet restore` y `dotnet build` completados; compilación con 0 advertencias y 0 errores. `dotnet format --verify-no-changes --no-restore` pasó. Pruebas: 308 unitarias aprobadas; 59 WPF aprobadas al ejecutar el proyecto por separado; 77 de integración aprobadas; 33 omitidas por PostgreSQL, restauración opcional y libro institucional. Una ejecución conjunta tuvo un timeout WPF aislado, no reproducido en la suite WPF separada. No se ejecutaron pruebas PostgreSQL ni aceptación manual.

## Correcciones de la aceptación manual

El desarrollador obtuvo 469 aprobadas, 0 fallidas y 3 omitidas de 472 pruebas con PostgreSQL aislado en 54,9 segundos, con compilación satisfactoria, antes de estas correcciones. Una ejecución anterior tuvo 30 fallos y pasó tras volver a introducir las credenciales sin cambiar código. Su causa exacta no está confirmada.

| Caso y correlación | Evidencia local y corrección |
| --- | --- |
| E01 · `0HNQL564BQTRA:00000002` | `DbUpdateException`, 42501. La operación requiere INSERT en `administracion` y auditoría. El desarrollador confirmó que el operador carecía de INSERT en todas las columnas de la cuenta. La matriz concede las columnas de alta y retira UPDATE de identidades y designación. |
| E02 · `0HNQL564BQTRC:0000000C` | `InvalidOperationException`, sin SQLSTATE. El mapeo EF Core convertía `area_trabajo.area_trab_nombre` en clave alternativa no editable. Se mapea la unicidad sin tratar el nombre como clave de identidad. La restricción SQL sigue vigente. |
| E03 · `0HNQL564BQTRD:00000004` | `DbUpdateException`, 42501. El flujo requiere DELETE en `area_trabajo` e INSERT de auditoría. El registro omite la sentencia exacta. Se incluyeron ambos permisos, con verificación de área vacía en la aplicación. |
| E04 · `0HNQL564BQTRD:0000000C` | `InvalidOperationException`, sin SQLSTATE. La identificación editable se mapeaba como clave alternativa. Se conserva unicidad y la relación por `id_trabajador`. La matriz concede UPDATE de `trabajadores.identificacion`. |
| E05 | Bloqueo funcional de la salida por talla pendiente. `sal_d_prod` solo guarda producto y total. El mensaje indica la razón y la opción de autorización directa cuando la cuenta puede usarla. |
| E06 · `0HNQL564BQTRS:00000007` | `DbUpdateException`, 42501. La baja lógica requiere INSERT en `baja` y auditoría, UPDATE de `producto.cantidad_actual` y `estado`, y DELETE en `talla_producto` cuando corresponde. El registro omite la sentencia exacta. |
| E07 · `0HNQL564BQTRS:0000000A` | `DbUpdateException`, 42501. La baja física permitida requiere INSERT en `baja` y auditoría y DELETE en `producto`. El registro omite la sentencia exacta. Los rechazos legítimos por plazo, configuración o relaciones devuelven un conflicto explicativo con la opción de revisar Deshabilitar. |

Los cuatro eventos 42501 tienen tabla y restricción nulas en el registro. Para E03, E06 y E07, las tablas enumeradas provienen del flujo del código. La sentencia denegada exacta se confirma al repetir la aceptación con el perfil resultante. El script también contempla `producto.id_categoria` porque el editor cambia esa columna legítimamente.

### Permisos de la base manual

El desarrollador verificó INSERT denegado en todas las columnas de `administracion`, UPDATE permitido en todas y USAGE permitido en las 19 secuencias consultadas. El script prepara un perfil por columna, limita el DELETE a las operaciones existentes, preserva auditoría de solo lectura e inserción y protege identidad y designación presidencial. Comprueba los permisos efectivos al final y revierte ante discrepancias. Los permisos incompatibles de PUBLIC provocan un error. Por aislamiento, el script también se detiene ante membresías globales. El propietario debe revisarlas por separado antes de aplicar la matriz. El script no cambia membresías, concesiones a otros roles ni datos.

Después de autorizar el cambio, desde la raíz del repositorio, ejecute en PowerShell con la cuenta propietaria y la API manual detenida.

```powershell
$propietarioF2 = Read-Host 'Rol propietario autorizado de rerum_pruebas_manual'
psql -X -W --host=127.0.0.1 --port=5432 --dbname=rerum_pruebas_manual --username=$propietarioF2 --file=scripts/f2-manual/Privilegios.sql
if ($LASTEXITCODE -ne 0) { throw 'La matriz de permisos no se aplicó. Revise el error de psql.' }
```

### Recorrido breve

1. Tras aplicar la matriz autorizada, abra la API manual y use `manual_admin` para crear un asistente sintético. Compruebe que la cuenta presidencial y su designación se conservan.
2. Cree dos áreas sintéticas. Renombre una, elimine la que esté vacía y confirme que la eliminación de un área con trabajadores devuelve un mensaje. Cambie la identificación de un trabajador y compruebe que su historial sigue vinculado y que se rechaza una identificación duplicada.
3. Deshabilite un consumible sintético por talla. Verifique saldo cero, retiro de saldos individuales y desglose anterior en auditoría. Pruebe la eliminación definitiva solo con un producto sintético, reciente y sin relaciones. Pruebe el rechazo con un producto sintético con relaciones y compruebe que seleccionar Deshabilitar requiere una nueva confirmación.
4. Verifique el bloqueo de solicitud de salida por talla y el flujo de autorización directa ya aceptado. Haga una comprobación de regresión de préstamo, movimiento por medida y bandeja general.
5. Descargue la plantilla desde Importación y guárdela en la ubicación elegida. Abra el [libro sintético](fixtures/Inventario_F2_Sintetico.xlsx) y previsualice antes de confirmar. En un inventario sin esos códigos, las filas 4 y 8 son válidas. Las filas 5, 6 y 7 contienen una descripción ausente, un código duplicado y un prefijo incompatible respectivamente.

La plantilla usa el nombre de hoja configurado en el servidor, `Inventario Fisico (2)` por defecto. Las filas 1 y 2 contienen el título y una indicación, la fila 3 lleva encabezados y los datos empiezan en la fila 4. Las columnas A–F contienen consecutivo, cantidad, descripción, área, prefijo y código. El libro es .xlsx y representa un activo individual por fila. La hoja de instrucciones contiene ejemplos sintéticos que el importador no lee.

Para tramitar salidas por talla en el futuro, se necesita un detalle persistente que identifique solicitud, producto, talla y cantidad, con aplicación transaccional y revalidación. Un cambio estructural requeriría autorización posterior. El formato actual permite seguir usando autorización inmediata o flujos por medida según sus reglas. La solicitud por talla queda bloqueada mientras no exista un origen persistente apto.

## F.2 — Presidencia y conciliación por tallas

La base nueva se prepara con cuentas administradoras autorizadas y la designación inicial se realiza mediante `scripts/f2-manual/Designar-PresidenteInicial.sql`. El SQL requiere base, actor y destinatario explícitos, valida un único presidente, roles y estados, toma el bloqueo común de cuentas e inserta auditoría en la misma transacción. No se ejecuta automáticamente. Para transferencias, WPF solo presenta la acción al presidente de la sesión; solicita administrador activo y contraseña actual, confirma la consecuencia y llama el endpoint específico. El servidor revalida sesión, designaciones, estado, destino y contraseña bajo transacción. La sesión presidencial anterior se revoca; el nuevo presidente adquiere permisos cuando la API valida su siguiente solicitud.

La transferencia registra `PRESIDENCIA_TRANSFERIDA`; un reingreso de contraseña fallido registra únicamente el resultado y aplica los cinco intentos/quince minutos por defecto de `AuthOptions`. No se audita la contraseña ni el hash. El rollback cubre ambas designaciones, revocación de sesión y auditoría. La prueba API verifica rechazo de administrador ordinario/asistente, rechazo de la facultad presidencial previa para el destinatario, revocación efectiva del presidente anterior y adquisición por el nuevo. La prueba PostgreSQL con operador granular confirma el permiso por columna y persistencia; su ejecución queda anotada abajo con los resultados de esta intervención.

### Resultado TRX PostgreSQL recibido el 2026-12-08

El archivo `Rerum.IntegrationTests-Completa.trx` registra 118 casos: 113 aprobados, 2 fallidos y 3 omitidos. Las omisiones son el libro Excel institucional y las dos pruebas de restauración temporal que requieren autorización separada. Las fallas son:

| Prueba | Excepción y causa | Corrección |
| --- | --- | --- |
| `MovimientosPostgresTests.RechazaMovimientoDeDosProductosSiElPrimeroTieneDesfaseDeTallaSinCambiarNingunSaldo` | `DbUpdateException`, SQLSTATE `23505`, índice `uq_administracion_cedula`; `SaveChangesAsync` falló al insertar `0102030405` (línea 56). La prueba usaba cédula e identificadores de producto fijos y las clases PostgreSQL corren sobre bases paralelas que comparten la semilla de identificaciones únicas, por lo que colisionó con otra prueba de administración. Es aislamiento de fixture, no defecto del control de existencias. | La prueba genera sufijo aleatorio por ejecución para cuenta y códigos de producto. No se debilitaron aserciones ni se cambiaron reglas de inventario. |
| `UsuariosPostgresTests.TransferenciaPresidencialUsaPermisoPorColumnaYPersisteCambiosAuditoriaYSesion` | `Assert.False()` esperaba falso y obtuvo verdadero en la línea 45: el operador tenía UPDATE efectivo de toda la tabla `administracion`. La matriz de `PrivilegiosPruebas.sql` estaba concediendo UPDATE de `cedula`, `rol_db` y `username`, además de las columnas editables; cubría todas las columnas salvo la clave primaria. Por eso `has_table_privilege(..., 'UPDATE')` devolvió verdadero. Era una concesión excesiva en el perfil de pruebas, no un defecto de transferencia. | Se quitó UPDATE de `cedula`, `rol_db` y `username` de la matriz de prueba; la lista coincide ahora con `scripts/f2-manual/Privilegios.sql` y `database/03_roles.sql`. La prueba conserva los chequeos de UPDATE presidencial permitido, UPDATE de `rol_db`/`password_hash` denegado y UPDATE de tabla denegado. No concede permisos desde la prueba. |

La base temporal del TRX se retiró al acabar el fixture, así que no se puede inspeccionar su ACL retrospectivamente. La fuente versionada que se usó en el diagnóstico sí permite reproducir la causa: UPDATE sobre las columnas de identidad daba acceso efectivo a UPDATE de tabla. Se corrigió la fuente, pero la prueba PostgreSQL de privilegios debe repetirse para verificar la nueva matriz aplicada a la base temporal.

La prueba de conciliación corregida requiere repetición PostgreSQL; esta sesión no tuvo acceso a `5433`/credenciales. No se modificaron `rerum`, `rerum_pruebas_manual`, el esquema ni migraciones. Tampoco se aplicaron los scripts de privilegios. El validador ahora escribe cada ejecución en una subcarpeta única, conserva TRX, continúa con las demás suites cuando una prueba devuelve fallo y produce `Resumen.txt` y `Resumen.csv` con aprobadas/fallidas/omitidas. Si fallan restore o build, no lanza pruebas con binarios parciales: las reporta omitidas y conserva el fallo de fase. El validador y sus mensajes se guardan en UTF-8 con BOM para compatibilidad con Windows PowerShell 5.1.

Para una base manual autorizada, los procedimientos siguen siendo deliberados y separados. No ejecutar con cuentas de aplicación ni redirigir a bases distintas:

```powershell
# Abrir sesión psql protegida (solicita contraseña sin incluirla en el comando):
psql -X -W -h 127.0.0.1 -p 5432 -U USUARIO_PROPIETARIO_AUTORIZADO -d rerum_pruebas_manual
```

Dentro de `psql`, comprobar primero `SELECT current_database(), current_user, inet_server_port();`. Solo tras verificar destino y obtener aprobación de la matriz, ejecutar `\i 'C:/Users/israe/Documents/puce/7mo/Diseño y evaluacion/RERUM/scripts/f2-manual/Privilegios.sql'`. El script usa transacción y aborta si el operador no cumple sus precondiciones; no ejecutarlo desde esta intervención.

Para designación inicial (solo cuando se acordó previamente cuenta actor y destinataria; requiere presidente ausente), conectar con un mantenedor autorizado y ejecutar:

```powershell
psql -X -W -h 127.0.0.1 -p 5432 -U USUARIO_MANTENEDOR_AUTORIZADO -d BASE_OBJETIVO_AUTORIZADA
```

Luego, en `psql`, verificar destino con `SELECT current_database(), current_user, inet_server_port();` y correr `\i 'C:/Users/israe/Documents/puce/7mo/Diseño y evaluacion/RERUM/scripts/f2-manual/Designar-PresidenteInicial.sql'`. El propio script pide el nombre exacto de base y los IDs; elige un administrador activo habilitado como actor y otro administrador activo habilitado como destinatario. No se ejecutó en esta intervención.

Para inventario por talla, el log `0HNQL96RMOIKV:00000004` contiene únicamente POST 409 y no permite identificar el producto del payload. La evidencia proporcionada reporta una discrepancia histórica para `CAD-ADM-9001` (75 general frente a 50 por talla, diferencia 25); el producto `CAD-ADM-4C0BFF4371BE` reporta 93 y 93. La primera es consistente con el rechazo de conciliación, pero no prueba que fuera la línea del POST. La API ahora comunica código, nombre, saldo general, suma de tallas y diferencia. Ningún saldo existente se corrige automáticamente. `scripts/f2-manual/Diagnostico-ExistenciasTalla.sql` contiene consultas de solo lectura para discrepancias, modalidades, productos sin modalidad, saldos de baja y relaciones incompatibles.

El esquema exige `talla_producto.cantidad_talla > 0`, por lo que al agotar una talla la relación se elimina. El agotamiento de una talla mientras quedan otras es compatible; el agotamiento total continúa bloqueado porque el esquema pierde la modalidad de control. Se mantiene bloqueada la solicitud pendiente por talla porque `sal_d_prod` no guarda el desglose. Las reposiciones de talla siguen en Compras.

### Segunda lectura del TRX: causas persistentes y preparación focalizada

El nuevo TRX `20261208-133840-862` volvió a registrar las mismas dos pruebas fallidas, pero con cambios en el punto exacto de fallo respecto al TRX anterior. La prueba de conciliación ya no colisionó en `uq_administracion_cedula`: avanzó hasta `uq_talla_nombre`, pues los nombres de talla S/M/L seguían fijos dentro de la base compartida por los casos de la clase. Ahora también son únicos por ejecución la talla, el área, el trabajador, la categoría y los códigos del producto.

La prueba de transferencia llegó a las aserciones de privilegios; `es_presidente` permitido, `rol_db` denegado y `cedula`/`username` denegados pasaron. Falló en la expectativa de que `password_hash` estuviera denegado. Esa expectativa era incorrecta: se requiere UPDATE de esa columna para restablecer contraseñas y la lista de permisos de operación ya lo concede. La prueba ahora exige explícitamente ese permiso limitado, mantiene identidad (`cedula`, `username`, `rol_db`) protegida y exige que no exista UPDATE efectivo de tabla.

El ejecutor admite ahora `-Modo F2Focalizado`, que selecciona solo estos dos métodos; restore, build y formato siguen verificándose antes de probar. Cada ejecución usa una carpeta `artifacts` nueva, y antes de ejecutar pruebas copia al directorio de salida los SQL actuales de esquema, auditoría y pruebas y compara SHA-256. Así `--no-build` y `--no-restore` se usan únicamente después de compilar en esa misma carpeta. La ejecución focalizada de preparación sin PostgreSQL descubrió los dos casos y ambos quedaron omitidos por falta de conexión; confirmó restore/build/formato y hashes coincidentes, no el comportamiento PostgreSQL.

Comando para el desarrollador, solicitando las credenciales de manera local y probando únicamente estos dos casos:

```powershell
powershell -NoLogo -NoProfile -ExecutionPolicy Bypass -File scripts/validacion/Validar-Rerum.ps1 -Modo F2Focalizado
```

Ejecutar la suite completa solo después de que las dos focalizadas pasen. El esquema y las migraciones no cambiaron; no se aplicó ningún script de permisos.

La prueba PostgreSQL de transferencia también inspecciona el origen de ACL: verifica la concesión directa al login para `es_presidente` y `password_hash`, rechaza permisos UPDATE de `PUBLIC` sobre `administracion` y comprueba que la cuenta operativa no sea miembro de roles heredados. Las comprobaciones efectivas conservan denegaciones de cédula, username y rol, además de UPDATE a nivel de tabla.

### Cierre del fallo restante — TRX 20261208-135356-035

El TRX informa que la prueba de transferencia pasó; quedó una sola falla en `MovimientosPostgresTests.RechazaMovimientoDeDosProductosSiElPrimeroTieneDesfaseDeTallaSinCambiarNingunSaldo`. La excepción fue `Assert.Empty()` en la línea 101, porque consultaba todos los movimientos de la base compartida por la clase. Había cuatro movimientos de otros casos del fixture. La transacción de conciliación había rechazado correctamente el movimiento y las aserciones previas confirmaron que ambos saldos generales y por talla no cambiaron. La verificación ahora limita la ausencia de movimiento al `IdTrabajador` sintético de este escenario. No se debilita el control de rollback: se verifica que no exista movimiento para el actor/trabajador de la operación rechazada y se conservan las comprobaciones de los dos productos, suma por talla y auditoría.

El procedimiento `F2Focalizado` vuelve a compilar y seleccionar solo los dos casos, pero en esta sesión ambos quedan omitidos al no existir listener PostgreSQL en `5433`. Restore/build/formato pasan. No se hizo una corrida PostgreSQL focalizada ni una nueva regresión completa. El desarrollador debe ejecutar el modo focalizado con sus credenciales locales y, si pasa, la suite completa.

### Designación inicial de `manual_admin` en `rerum_pruebas_manual` (procedimiento preparado, no ejecutado)

La designación se realiza con el script existente como propietario autorizado, no necesita aplicar primero la matriz de privilegios de la aplicación. Conéctese localmente y pida la contraseña a `psql` (no la escriba en argumentos):

```powershell
psql -X -W -h 127.0.0.1 -p 5432 -U USUARIO_PROPIETARIO_AUTORIZADO -d rerum_pruebas_manual
```

Dentro de `psql`, valide la conexión y revise las condiciones y los identificadores. Debe no existir presidente; `manual_admin` debe ser un administrador activo, habilitado, no bloqueado ni de solo lectura. Identifique también el administrador autorizado que quedará registrado como actor:

```sql
SELECT current_database(), current_user, inet_server_port();
SELECT id_admin, username, rol_db, estado_admin, solo_lectura, debe_cambiar_password,
       bloqueado_hasta, es_presidente
FROM administracion
WHERE username = 'manual_admin';
SELECT id_admin, username, rol_db, estado_admin, solo_lectura, debe_cambiar_password,
       bloqueado_hasta, es_presidente
FROM administracion
WHERE rol_db = 'r_admin' AND estado_admin
ORDER BY id_admin;
SELECT id_admin, username
FROM administracion
WHERE es_presidente;
```

Solo si la primera consulta confirma `rerum_pruebas_manual` y puerto `5432`, `manual_admin` es elegible y la última consulta no devuelve filas, ejecute:

```text
\\i 'C:/Users/israe/Documents/puce/7mo/Diseño y evaluacion/RERUM/scripts/f2-manual/Designar-PresidenteInicial.sql'
```

Cuando el script pregunte, introduzca exactamente `rerum_pruebas_manual`, el `id_admin` del administrador autorizado que aprueba la designación como actor y el `id_admin` de `manual_admin` como destinatario. El script vuelve a comprobar elegibilidad, ausencia de presidente y base activa, bloquea la operación y escribe la auditoría dentro de una transacción. Si no existe un actor distinto, no asumir una auto-designación: resuelva esa decisión de autorización antes de ejecutar.

`Privilegios.sql` no es requisito para esa designación manual ejecutada por el propietario. Es un cambio separado de permisos para `rerum_manual_app`; no lo ejecute salvo que también se autorice aplicar esa matriz. Ninguno de estos comandos se ejecutó.

### Jerarquía efectiva de cuentas presidenciales

La autorización de cuentas se aplica en el servicio/API, bajo el mismo bloqueo transaccional usado por la transferencia. El presidente activo puede crear administradores, editar/activar/desactivar/restablecer contraseñas de otros administradores y cambiar roles. Administradores ordinarios pueden crear/editar/activar/desactivar/restablecer asistentes y editar su perfil personal permitido; no pueden modificar otras cuentas administrativas. Asistentes no gestionan cuentas. La presidencia y el modo solo lectura no son roles PostgreSQL adicionales.

`POST /usuarios/{id}/cambiar-rol` es el único camino de cambio de `rol_db`. Requiere al presidente vigente y su contraseña actual, no permite cambios propios ni sobre presidente, requiere destino activo y habilitado, valida que el nuevo rol difiera, actualiza la bandera de solo lectura y revoca sesiones activas del objetivo dentro de una transacción. La promoción limpia solo lectura; la degradación permite escogerla. `ROL_USUARIO_CAMBIADO` registra rol previo, rol nuevo y sesiones revocadas. El error de reautenticación actualiza intentos/bloqueo y deja un evento de resultado sin incluir contraseña. La transferencia y el cambio de rol comparten bloqueo para serializar las operaciones concurrentes.

| Capacidad sobre cuentas | Presidente activo | Administrador ordinario | Asistente |
|---|---:|---:|---:|
| Crear asistente | Sí | Sí | No |
| Crear administrador | Sí | No | No |
| Editar/activar/desactivar asistente | Sí | Sí | No |
| Restablecer contraseña de asistente | Sí | Sí | No |
| Editar/activar/desactivar/restablecer otro administrador | Sí | No | No |
| Cambiar rol de otra cuenta | Sí, con reautenticación | No | No |
| Gestionar cuenta presidencial o cambiar rol propio | No | No | No |
| Editar campos permitidos del perfil propio | Sí | Sí | No por este módulo |
| Cambiar hora límite o transferir presidencia | Sí | No | No |

La revocación indirecta de sesiones sigue la misma jerarquía: un administrador puede revocar sesiones de asistentes; solo presidente puede revocar sesiones de otro administrador. No permite revocar mediante ese endpoint las sesiones presidenciales ni propias. Los cambios de estado y de contraseña aplican sus revocaciones dentro de la transacción de administración.

El permiso nuevo propuesto para aprobación es exactamente `GRANT UPDATE (rol_db) ON TABLE public.administracion TO r_admin;`. La concesión queda en scripts versionados de despliegue/pruebas/manuales, no se aplicó a ninguna base. Se mantiene `REVOKE UPDATE ON TABLE administracion FROM r_admin` y siguen protegidos `id_admin`, `cedula` y `username`. Para la matriz manual, el rol destinatario sería `rerum_manual_app`; no ejecutar sin aprobación específica.

### Validación focalizada de jerarquía

Se amplió `-Modo F2Focalizado` para cubrir `UsuariosAdministracionServiceTests`, pruebas WPF de usuarios/transferencia, `AutenticacionFlujoApiTests` y `UsuariosPostgresTests`. Resultados locales después de las correcciones: 20 pruebas unitarias de usuarios aprobadas; 11 pruebas WPF relacionadas aprobadas; 23 pruebas API aprobadas y 8 PostgreSQL omitidas por no poder introducir las credenciales en esta sesión. Una ejecución anterior mostró que el servicio y la UI compilan con 0 advertencias y 0 errores. No se afirma persistencia PostgreSQL para la jerarquía hasta ejecutar el modo con el login local.

Comando focalizado para que el validador solicite los dos logins mediante `Get-Credential` en la sesión local:

```powershell
powershell -NoLogo -NoProfile -ExecutionPolicy Bypass -File scripts/validacion/Validar-Rerum.ps1 -Modo F2Focalizado
```

El detector del puerto de ese ejecutor comprueba TCP en `127.0.0.1:5433`. Para aceptar F.2 y confirmar el cambio de ACL, es necesario que las pruebas PostgreSQL focalizadas pasen con el operador limitado antes de ejecutar la regresión completa. No se ejecutó la regresión completa en esta intervención.


### Resultados finales de la jerarquía F.2 — 2026-12-08

Se amplió `-Modo F2Focalizado` para cubrir `UsuariosAdministracionServiceTests`, las pruebas WPF de usuarios y transferencia, `AutenticacionFlujoApiTests`, `UsuariosPostgresTests` y `HealthCheckApiTests`. La ejecución focalizada con PostgreSQL aislado aprobó 20 unitarias, 11 WPF y 34 API/integración: 65 aprobadas, 0 fallidas, 0 omitidas. Se comprobaron promoción con persistencia, privilegio columnar `rol_db`, auditoría, revocación de sesión, denegaciones por actor y health checks.

Una primera regresión encontró dos semillas de revocación que eran administradores cuando el test esperaba asistentes, y un 503 de health check bajo carga. Se corrigieron las semillas sin reducir aserciones. El health check ahora crea y libera un scope para `RerumDbContext` en cada ejecución, evitando resolver un servicio scoped desde el proveedor raíz. La focalizada posterior pasó.

La regresión completa ejecutada después de las correcciones: 317 unitarias, 60 WPF y 117 integración aprobadas; total 494 aprobadas, 0 fallidas y 3 omitidas. Las omisiones son `BajasImportacionApiTests.LectorExcelLeeElLibroRealCuandoSeConfiguraSuRuta`, `RespaldosPostgresTests.GeneraVerificaYRestauraEnUnaBaseTemporalQueLuegoElimina` y `RespaldosPostgresTests.ArchivoInvalidoNoDejaLaBaseTemporalDeRestauracion`. Restore, build (0 advertencias/errores) y formato pasaron. Informes: `%TEMP%\rerum-validacion-resultados\20261208-151931-653`.

El permiso preparado para revisión sigue siendo exactamente `GRANT UPDATE (rol_db) ON TABLE public.administracion TO r_admin;`. No se aplicó a ninguna base existente. La aceptación visual interactiva WPF queda pendiente solo si la institución la requiere; las pruebas WPF/API automatizadas pasaron. F.3 no iniciado.

### Reanudación y repetición de validación — 2026-12-08

La ejecución completa `20261208-155307-237` reportó 317 unitarias, 60 WPF y 117 integración aprobadas, y las tres omisiones opcionales justificadas. VSTest devolvió código 1 por una excepción de limpieza de clase en `RespaldosPostgresTests`: `BaseDatosFixture.DisposeAsync` agotó el timeout Npgsql de 30 segundos al eliminar la base temporal marcada. No fue un fallo de aserción. Se amplió a 120 segundos el timeout del helper SQL privado del fixture, usado tanto al aprovisionar como al limpiar bases temporales de prueba. No afecta operaciones de la aplicación.

La repetición focalizada sin PostgreSQL, con restore, build y formato correctos, aprobó 20 unitarias, 11 WPF y 25 API/integración; 0 fallidas. Nueve casos de integración quedaron omitidos porque esta ejecución no pudo introducir credenciales PostgreSQL mediante un diálogo local desde el host de herramientas. Informe: `%TEMP%\rerum-validacion-resultados\20261208-160146-564`. Estos resultados no validan la limpieza PostgreSQL ni reemplazan las 34 pruebas focalizadas que anteriormente pasaron con PostgreSQL aislado. La repetición completa contra PostgreSQL queda pendiente de una ejecución local segura con credenciales.

El permiso de despliegue preparado es `GRANT UPDATE (rol_db) ON TABLE public.administracion TO r_admin;`. Para la matriz manual, el rol operativo es el login directo `rerum_manual_app`, por lo que el comando equivalente es `GRANT UPDATE (rol_db) ON TABLE public.administracion TO rerum_manual_app;`, ejecutado solo en `rerum_pruebas_manual` por una cuenta autorizada; no se ejecutó. La aceptación interactiva WPF para promover y degradar, escoger solo lectura y volver a iniciar sesión sigue siendo la única aceptación manual de usuario. F.3 no iniciado.
