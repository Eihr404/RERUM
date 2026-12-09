# Aceptación de F.3 — Dashboard, alertas, indicadores y reportes

**Estado:** Aceptado funcionalmente por el desarrollador el 2026-12-08.
**Fecha de intervención:** 2026-12-08
**Rama:** `feature/finalizacion-rerum`

## Comportamiento implementado

- Inicio sigue la distribución de la referencia privada: menú y barra del shell, accesos verdes, disponibilidad de activos, actividad diaria, stock bajo y actividad reciente. Se conserva el shell y los recursos existentes de temas claro y oscuro. Los archivos de referencia y prototipo no se incorporan al producto ni a Git.
- Nueva compra navega a Compras; Devolución a Devoluciones; Préstamo/Salida presenta elección entre Préstamos y Movimientos. Se reutilizan las pantallas y autorizaciones existentes. Compra solo se muestra a administración y las acciones de escritura se ocultan en modo solo lectura.
- La dona clasifica productos de tipo activo y no dados de baja: préstamos aprobados sin devolución cuentan una sola vez como prestados; disponibles siguen `Producto.PuedePrestarse`; los demás se incluyen en no disponibles. Los productos en estado `BAJA` se excluyen; los `FueraDeServicio` permanecen en el total como no disponibles; eliminados físicamente ya no existen en la población. Los conteos se calculan en PostgreSQL.
- El gráfico muestra préstamos autorizados y devoluciones registradas por día durante los últimos siete días locales de `America/Guayaquil`, incluidos intervalos sin actividad con cero. No se sintetizan operaciones.
- Alertas de stock representan existencias actuales de consumibles activos con saldo `<=` mínimo; cero se etiqueta agotado y saldo positivo bajo. Se muestran nombre/código, actual, mínimo, medida, categoría/área, estado e imagen si existe. `Ver` abre el detalle de producto existente; las miniaturas se descargan por API. No hay filtro histórico de stock.
- Otras alertas: préstamos aprobados vencidos sin devolución, productos caducados, caducidad dentro de 30 días, solicitudes pendientes y diferencias entre saldo general y tallas. La cifra de pendientes de asistentes se limita a solicitudes propias; diferencias de talla y solicitudes globales se muestran solo a administración. Las alertas no modifican datos.
- Actividad reciente toma hasta cinco préstamos, devoluciones, salidas aprobadas, compras aprobadas y bajas autorizadas, ordenadas por fecha efectiva. Para asistentes, restringe préstamos/salidas a la cuenta solicitante y excluye compras, bajas e importes. No consulta auditoría general.
- Reportes administrativos requieren `r_admin` tanto en API como WPF. Se ofrecen resumen, inventario actual, categorías, consumo por producto/trabajador/área actual, compras por proveedor/período, préstamos, devoluciones y bajas. Cantidades, importes y conteos en Excel se exportan como valores numéricos. La descarga usa ClienteApi/HTTPS y tiene límite de 25 MiB.

## Origen y límites

Las consultas consumen tablas existentes de productos, préstamos y detalles, movimientos y detalles, compras, bajas, fechas, medidas y relaciones actuales. No se agregan tablas, vistas persistentes, columnas, índices, funciones ni migraciones. Inventario/categorías describen el estado actual, no snapshots históricos. Compras efectivas suman aprobadas con fecha de autorización. Salidas se desglosan por código de producto para no sumar unidades incompatibles. El área es la actual del trabajador y está etiquetada como tal. Diferencias de talla no reconcilian inventario. La actividad no reemplaza auditoría.

Los filtros son inclusivos por fecha local, convertidos a intervalos diarios con límite superior exclusivo. Rangos invertidos o mayores a diez años se rechazan. La caducidad próxima usa 30 días, sin persistir configuración nueva.

## Permisos

| Capacidad | `r_admin` | `r_asistente` | Solo lectura |
| --- | --- | --- | --- |
| Inicio, actividad y stock vigente | Sí | Sí, según permisos operativos actuales | Consulta únicamente |
| Comprar desde acceso rápido | Sí | No | No |
| Préstamo, salida y devolución | Según autorización existente | Según autorización existente | No |
| Solicitudes pendientes en Inicio | Globales | Solo propias | Sin escritura |
| Diferencias de talla | Sí | No | Consulta únicamente |
| Reportes, importes y XLSX | Sí | No | Consulta administrativa permitida |
| Imágenes y detalle de producto | Según API existente | Según API existente | Consulta únicamente |

## Validación registrada

El desarrollador confirmó la navegación, los gráficos, las alertas, el detalle de diferencias de inventario y los accesos. La regresión completa `20261208-203445-713` pasó restore, compilación y formato. Registró 317 unitarias, 63 Desktop WPF y 120 de integración aprobadas, para un total de 500 aprobadas, 0 fallidas y 3 omitidas justificadamente.

### Evidencia de intervenciones anteriores

- Build `dotnet build Rerum.sln --no-restore`: 0 advertencias y 0 errores.
- `dotnet format Rerum.sln --verify-no-changes --no-restore` en los archivos de F.3: código de salida 0.
- Pruebas focalizadas sin PostgreSQL: 4 aprobadas, 0 fallidas, 0 omitidas. Incluyen permisos de Inicio/Alertas/Reportes, denegación de reportes y Excel a asistentes y números Excel tipados.
- Prueba PostgreSQL añadida para siete intervalos diarios, ceros y traducción de consultas de reportes: pendiente de ejecución en 5433.
- Regresión completa: una ejecución de `Validar-Rerum.ps1 -Modo Completa` se detuvo mientras `Get-Credential` esperaba entrada local. No llegó a restore/build/test y no generó TRX ni base temporal; el directorio `20261208-181604-762` quedó vacío.
- Aceptación WPF pendiente: revisar Inicio y accesos rápidos; abrir producto desde alerta; consultar/exportar reportes; comprobar temas claro/oscuro con administrador y asistente.

## Evidencia estructural y cierre

El ajuste final se limita a la presentación. Cada alerta muestra su nombre junto al contador. Los ceros usan colores neutros. Cuando hay alertas, los vencimientos, caducados y diferencias de inventario usan rojo, las próximas caducidades usan amarillo y las solicitudes pendientes usan azul. La tarjeta inferior derecha se titula «Actividad reciente». Los estilos se adaptan a los temas claro y oscuro.

Siguen pendientes la conciliación de diferencias de existencias por talla, el agotamiento completo de tallas, las solicitudes pendientes por talla, la unificación de áreas y la generación automática de prefijos. [Deuda técnica](Deuda_Tecnica_Y_Validacion_Final.md).

## Corrección puntual de integración — 2026-12-08

El TRX `20261208-183051-246` identificó el fallo `IndicadoresTests.InicioCompletaSieteDiasConCerosYReportesConsultanElEsquemaVigente`. EF Core no podía traducir a SQL el agrupamiento de categorías que construía `ValorIndicador` dentro de la proyección de grupo. La corrección conserva los agregados en PostgreSQL usando proyecciones anónimas traducibles y convierte los resultados al contrato en memoria. Se revisaron del mismo modo los demás agregados de `ObtenerReportesAsync` para que una nueva proyección del mismo tipo no falle después.

El build dirigido de `Rerum.IntegrationTests` pasó con 0 advertencias y 0 errores. `dotnet format ... --verify-no-changes` detectó inicialmente finales LF donde el repositorio exige CRLF; se normalizó el archivo de servicio. La prueba PostgreSQL focalizada queda pendiente: este proceso no tiene `Get-Credential` interactivo ni variables de conexión configuradas. No se ejecutó la suite completa ni se tocó el fixture, una base existente, el esquema, migraciones o privilegios.

Comando focalizado para la validación local (solicita ambos secretos con diálogos seguros y los limpia al terminar):

```powershell
$m = Get-Credential -Message 'Rol rerum_test_mantenedor en PostgreSQL aislado :5433'
$o = Get-Credential -Message 'Rol rerum_test_operador en PostgreSQL aislado :5433'
if ($m.UserName -ne 'rerum_test_mantenedor' -or $o.UserName -ne 'rerum_test_operador') { throw 'Los roles no coinciden.' }
function New-TestConnection([pscredential]$c) {
    $b = [System.Data.Common.DbConnectionStringBuilder]::new()
    $b['Host']='127.0.0.1'; $b['Port']=5433; $b['Database']='rerum_test_control'
    $b['Username']=$c.UserName; $b['Password']=$c.GetNetworkCredential().Password
    $b.ConnectionString
}
$env:RERUM_TEST_CONNECTION = New-TestConnection $m
$env:RERUM_TEST_OPERATIVA = New-TestConnection $o
$env:RERUM_TEST_AUTORIZAR_TEMPORALES = 'SI'
try {
    dotnet test tests/Rerum.IntegrationTests/Rerum.IntegrationTests.csproj --filter 'FullyQualifiedName=Rerum.IntegrationTests.IndicadoresTests.InicioCompletaSieteDiasConCerosYReportesConsultanElEsquemaVigente'
    if ($LASTEXITCODE -ne 0) { throw "Prueba focalizada fallida: $LASTEXITCODE" }
} finally {
    Remove-Item Env:RERUM_TEST_CONNECTION,Env:RERUM_TEST_OPERATIVA,Env:RERUM_TEST_AUTORIZAR_TEMPORALES -ErrorAction SilentlyContinue
    $m=$null; $o=$null
}
```

## Correcciones de aceptacion visual — 2026-12-08

El desarrollador informa una regresion completa previa a esta correccion en `20261208-185208-453`: 317 unitarias, 62 Desktop y 120 de integracion aprobadas; 3 omitidas justificadamente, 0 fallidas. No se repitio la regresion completa despues de los cambios de esta intervencion.

Causa de superposicion: `DashboardView` fija `DataContext=Dashboard` y su binding de visibilidad buscaba `EnInicio` en ese ViewModel, que no expone esa propiedad. El binding ahora referencia el `ShellViewModel` de la ventana; al navegar, la vista queda `Collapsed` y deja de recibir foco o interacciones.

Causa de la dona invisible: el grosor del trazo dependia de `Width` y `Height`, que no estan definidos en el elemento y valen `NaN`; se usa el tamano renderizado. Se conserva el dibujo de circulo completo para un segmento del 100 por ciento.

Ajustes: escala entera y valores en barras; tabla de stock compacta cuando esta vacia, boton `Ver todas` con ancho natural y encabezado `Imagen` legible; marcadores de color para actividad reciente; resumen de alertas importantes junto a los accesos y severidad visual para vencidos/inconsistencias. Los accesos rapidos conservan `BotonPrimario`, cuyos colores de primer plano y fondo son recursos comunes a ambos temas.

Las pruebas WPF focalizadas posteriores a estos cambios pasaron: 2 aprobadas, 0 fallidas, 0 omitidas. Cubren la navegacion entre Inicio y ocho modulos con una sola vista visible, y la dona para total cero, un segmento completo, dos y tres segmentos y valores cero. Build de Desktop.Tests y verificacion de formato focalizada correctos.

El indicador `PrestamosAtrasados` cuenta prestamos aprobados no devueltos cuyo limite vencio; `ActivosPrestados` cuenta productos de tipo activo no dados de baja con al menos un prestamo aprobado no devuelto. Son unidades diferentes (prestamos frente a productos). El codigo no permite concluir que el registro manual observado sea consistente: sin lectura autorizada de esa base no se puede saber si el prestamo tiene un activo asociado, si ese producto sigue activo o si hay una inconsistencia historica. No se cambio la consulta ni se tocaron datos. Pendiente reaceptacion visual del desarrollador en ambos temas y revisar ese caso de datos sin corregirlo automaticamente.

No se modificaron esquema, migraciones, bases, privilegios ni fixture PostgreSQL. F.4 no iniciado.

## F.3 - correccion final de alertas y codificacion (2026-12-08)

La discrepancia del contador de prestamos vencidos se debia al filtro de indicadores: seleccionaba prestamos aprobados sin devolucion y con fecha limite pasada, pero no excluia el estado terminal FINALIZADO. Las consultas de Inicio y resumen ahora excluyen FINALIZADO; los conteos de activos prestados y disponibles usan el mismo filtro. La causa funcional queda corregida en codigo. No se consultaron ni modificaron los registros historicos del entorno manual, por lo que no se afirma que sus once prestamos esten reconciliados con la consulta actual.

El conteo de solicitudes mantiene conjuntos disjuntos por tabla y estado pendiente: administracion recibe compras, movimientos, prestamos y bajas pendientes; asistentes solo sus movimientos y prestamos pendientes. El acceso de administracion abre Aprobaciones; el asistente conserva un contador de sus solicitudes; administracion en solo lectura ve el contador sin acceso de escritura.

La alerta visible pasa a llamarse Diferencias de inventario y precisa existencias por talla en el detalle. El detalle se calcula con datos actuales, incluye consumibles vigentes con filas de talla y sin relaciones de unidad de medida, muestra codigo, nombre, saldo general, suma por talla y diferencia, y se mantiene de solo lectura. El boton abre el producto existente conforme a permisos. No hay conciliacion ni escritura automatica. Las caducidades tienen detalle consultable y estado vacio.

El origen del texto Devolucion/Prestamo era el literal mal codificado en la fuente del servicio, no la serializacion JSON ni el contrato HTTP: ambos transportan el texto Unicode como UTF-8. Se reemplazaron los literales de actividad por escapes Unicode C# y se revisaron los textos generados en el mismo servicio y Dashboard. No se hicieron cambios masivos de datos.

Validacion de esta intervencion: build de `Rerum.sln` correcto, 0 advertencias y 0 errores; formato focalizado verificado; prueba WPF focalizada de navegacion/filtro ATRASADO aprobada (1/1). La prueba PostgreSQL `IndicadoresTests.ResumenCuentaOperacionesPorPeriodoYEstado` fue compilada y descubierta, pero omitida por falta de `RERUM_TEST_CONNECTION` y `RERUM_TEST_AUTORIZAR_TEMPORALES`; no se ejecuto contra PostgreSQL. No se ejecuto la regresion completa. La regresion completa previa informada por el desarrollador (499 aprobadas, 0 fallidas, 3 omitidas) es anterior a esta correccion y no valida este cambio. Pendiente la prueba focalizada PostgreSQL y la regresion final a cargo del desarrollador.

No se modificaron esquema, migraciones, bases existentes, datos, privilegios ni fixture. F.4 no iniciado.
## Recuperación de la validación de F.3 — 2026-12-08

El TRX de integración de `20261208-201616-665` registra 118 aprobadas, 2 fallidas y 3 omitidas. Las 317 unitarias y 63 de Desktop WPF pasaron. Restore, compilación y formato pasaron en esa ejecución anterior a las correcciones.

- `IndicadoresTests.ResumenCuentaOperacionesPorPeriodoYEstado`: `Assert.Equal` de `ProductosActivos` esperaba 3 y obtuvo 4. El contador comprende todos los productos vigentes y el escenario ya insertaba cuatro. La expectativa ahora incluye los cinco registros sintéticos del escenario ampliado, con un consumible por unidad adicional. Se mantienen las comprobaciones de estados de préstamo, devoluciones, disponibilidad y saldos persistidos.
- `HealthCheckApiTests.PostgreSqlDisponibleDevuelveOk`: `Assert.Equal` esperaba HTTP 200 y recibió 503 en `/health/ready`. El TRX registra `TaskCanceledException` en la apertura de Npgsql después de 5.435 ms, al vencer el límite de 5 segundos del health check mientras corrían otras pruebas. La colección de health check se ejecuta sin paralelismo con el resto de integración y conserva HTTPS, el plazo y las aserciones originales. El TRX confirma el timeout y el solapamiento, pero la causa de la latencia requiere confirmación si reaparece.
- Diferencias de inventario exige un consumible vigente con al menos una fila de talla y sin unidad de medida asociada. El escenario sintético comprueba que se reporta únicamente el consumible con desfase por tallas. El esquema no conserva una modalidad independiente cuando desaparecen todas las relaciones de talla. Una alerta para ese caso requiere una regla aprobada y evidencia adicional. `CAD-ADM-9001` conserva como referencia histórica 75 de stock general, 50 por tallas y diferencia 25. Los saldos permanecen intactos.

Ejecute la validación focalizada con las credenciales solicitadas localmente por `Get-Credential`. La regresión completa queda a cargo del desarrollador para el cierre de F.3.

```powershell
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File scripts/validacion/Validar-Rerum.ps1 -Modo F3Focalizado
```

Validación de esta recuperación: restore mediante caché local, compilación sin advertencias ni errores y formato correcto en `20261208-202913-611`. Los dos casos HTTPS sin PostgreSQL fallaron inicialmente al importar la clave sintética bajo el perfil aislado. Al repetir solo el filtro con el perfil Windows habilitado, ambos pasaron; los dos casos PostgreSQL se omitieron. Resultado final de la focalizada local: 2 aprobadas, 0 fallidas, 2 omitidas en `20261208-203203-310`. Falta la validación PostgreSQL del escenario sintético y de la respuesta HTTP 200.

### Validación focalizada posterior al ajuste visual

Compilación de `Rerum.sln` con 0 advertencias y 0 errores. Verificación de formato correcta. Las dos pruebas Desktop focalizadas que cubren el gráfico circular, el cambio de tema y la navegación pasaron, con 0 fallidas y 0 omitidas. La regresión completa de 500 aprobadas se ejecutó antes del ajuste.
