# Deuda técnica y validación final

Antecedente de la integración provisional. El candidato temporal parte de `origin/develop` en `4f68976` y conserva el merge pendiente de `98d5aa7`. La prioridad es habilitar el desarrollo de Persona A. Las incidencias de Persona B se reservan para la depuración final, salvo que se reproduzcan en un flujo compartido o bloqueen un módulo de A.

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

## Antecedente del orden de implementación de Persona A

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

## Consolidación en ea3cce9

| Hallazgo | Estado actual | Cierre verificable |
| --- | --- | --- |
| DT-01/04 y errores A.6 de permisos | Vigentes para alta administrativa, trabajadores y módulos finales de B hasta medir ACL. Persona A confirmó cierre manual del 500 de movimientos. En préstamos se corrigió la actualización completa y se aceptó manualmente. | Validar usuarios, trabajadores, bajas, sesiones, importación, respaldos, reportes y operaciones de A.6 con perfil granular. Un solo inventario de permisos y regresiones. |
| DT-02/03 | Recursos de diálogos corregidos; falta repetir alta de trabajador con error controlado y medir expiración/recuperación tras cierre abrupto. | Evidencia aislada por rol y conformidad temporal de sesión. |
| DT-05/10 Préstamos y Devoluciones | Registro, navegación, selector, aprobación posterior, rechazo y devolución aceptados manualmente en A.6. Siguen regla de vencimiento tras la hora y prueba PostgreSQL de concurrencia. | Ratificación del límite y regresión granular, revisión de préstamos cerrados por baja en indicadores. |
| DT-06/07/10 | Bajas e Importación tienen API e historial WPF. Bajas por talla, préstamos múltiples, reimportación y política parcial siguen abiertos. | Completar acciones WPF, confirmar reglas y reproducir con datos/roles reales aislados. |
| DT-08/09/10 | Dump y comprobación de catálogo, restauración temporal implementada; la vigente permanece bloqueada. Historial WPF sin acciones completas. | Verificar herramientas PostgreSQL en entorno autorizado, flujo WPF y recuperación integral separada. |
| DT-11/12 | Configuración HTTPS manual y despliegue script del servidor presentes. Descubrimiento LAN, instalador cliente, catálogo vivo, fixture seguro y prueba entre equipos pendientes. | Matriz LAN, revisión SQL de solo lectura y prueba preaprovisionada sin migraciones. |
| DT-13 Indicadores y presentación | Resumen administrativo y XLSX reales en API; dashboard vacío fijo y opciones Alertas, Aprobaciones y Reportes sin vista conectada. | Conectar reportes, aclarar estado de bajas/préstamos, separar unidades y probar datos reales y temas. |
| DT-14 Autoautorización | Aceptación funcional de Persona A. Ratificación administrativa pendiente por contradicción con la política original. | Decisión formal y pruebas de permisos por rol y solicitud. |
| DT-15 Tallas e histórico | Agotamiento completo y salida pendiente con talla específica bloqueados. Bajas pueden desalinear talla y total. Productos históricos sin control no deben mutarse automáticamente. | Resolver criterios compatibles con esquema vigente, mantener bloqueos hasta resolución, validar sumas y trazabilidad. |
| DT-16 Respaldo integral | Documentos e imágenes quedan fuera del dump. Hay ventana de commit incierto y reconciliación de huérfanos. | Paquete consistente con manifiesto verificable, restauración en otro destino y pruebas de archivos/referencias. |
| DT-17 Operación del servidor | Tarea LocalSystem y producción protegida por ACL, con configuración y PFX que deben preservarse al actualizar. Validación local no acredita puesta en marcha en sitio. | Ensayar cuenta de privilegio mínimo, arranque y actualización, firewall, certificados, acceso UNC y recuperación fuera del equipo. |

El [plan unificado](Plan_Finalizacion_RERUM.md) concentra los pendientes. Los responsables A/B de la tabla original se conservan como antecedente. La ejecución restante es conjunta sobre una sola línea de trabajo.

## F.1 — Persistencia y validación PostgreSQL

El desarrollador validó el fixture y los permisos por columna para los escenarios de la suite en PostgreSQL 17 aislado en `localhost:5433`, con cuentas separadas. Reportó compilación satisfactoria, 464 pruebas, 461 aprobadas, 0 fallidas y 3 omitidas, 77,5 segundos de pruebas y 79 segundos en total. La aceptación cubre el rollback de base de datos verificado por los casos existentes. Quedan pendientes el rollback documental integral, las carreras cruzadas todavía sin prueba, la restauración opcional, el cotejo de permisos con las instalaciones existentes, la reconciliación del historial EF Core, el agotamiento completo por talla y la ratificación formal de la autoautorización. [Infraestructura de pruebas PostgreSQL](Infraestructura_Pruebas_PostgreSQL.md).

## F.2 — Actualización de deuda operativa

- Aplazadas la generación automática de prefijos y la unificación conceptual de áreas de categorías y áreas de trabajo. Propuesta recibida: primera parte por ítem o ubicación, por ejemplo CDM para Cuarto de Bombas, y segunda parte por área de trabajo, con ADM, JAR y SEG. La revisión debe definir colisiones, conservación de VTE y otros prefijos históricos, y compatibilidad con lectores e importación. Los datos, códigos y relaciones actuales se conservan.

La baja lógica definitiva elimina los saldos por talla y registra el desglose anterior en auditoría. Quedan pendientes verificar esa regresión con PostgreSQL y confirmar el caso distinto de agotamiento temporal. Se mantiene el bloqueo de baja incompatible con préstamos de varios activos, la discrepancia histórica de plazos de baja física y la ratificación de la autoautorización. Se conservan las deudas de rollback documental y concurrencia cruzada. [Guía de aceptación de F.2](Aceptacion_F2_Modulos_Operativos.md).

El 42501 de administración de usuarios continúa sin acción exacta: el registro carece de objeto denegado. Revisar si la operación intentó modificar `administracion.es_presidente`; no otorgar UPDATE a esa columna hasta una decisión sobre transferencia presidencial. La baja física de activos comprados resulta incompatible con conservar `detalle_compra`; confirmar si se desea mantener esa limitación o definir una regla de negocio posterior. Las reposiciones nuevas de Movimientos se retiraron por decisión autorizada; queda decidir la transición de solicitudes históricas pendientes. Áreas de inventario y áreas de trabajo permanecen en tablas distintas. La solución de salidas pendientes por talla requiere decisión de arquitectura porque el detalle existente no persiste el desglose.

La corrección posterior eliminó la exigencia de un presidente activo para administrar cuentas ordinarias. Se mantienen bloqueadas la asignación, transferencia y desactivación presidencial hasta una decisión formal; no se añadió permiso de base de datos. El 42501 original conserva su causa sin confirmar, distinta del nuevo error de validación causado por la precondición de presidente.

### Actualización F.2 — 2026-12-08

La decisión de negocio autorizó transferencia presidencial. Se implementó el flujo y se preparó UPDATE solo para `administracion.es_presidente` en pruebas, script de aceptación manual y aprovisionamiento nuevo; no se ejecutó ningún script de privilegios. La aplicación en `rerum_pruebas_manual` requiere autorización explícita. El error de conciliación se relaciona con un rechazo de validación de existencias por talla, pero el log no contiene el payload. La discrepancia histórica 75 frente a 50 del producto `CAD-ADM-9001` es evidencia compatible, no identificación concluyente de la línea que causó la correlación. La conciliación correctiva de saldos reales requiere evidencia operativa y autorización.

La solución está compilada y pasó restore/formato y las pruebas sin base (315 unitarias, 60 WPF, 80 HTTP/HTTPS, 0 fallos). Se añadieron casos PostgreSQL de rol granular, transferencia concurrente y movimiento de dos productos con desfase, aún sin ejecutar por falta de credenciales accesibles a este proceso. Las 38 omisiones de la suite local incluyen PostgreSQL y recursos opcionales. Quedan pendientes la aceptación PostgreSQL autorizada, la revisión/aplicación de permisos manuales, la resolución basada en evidencia del saldo histórico y la aceptación visual humana definitiva. No cambiar el esquema ni iniciar F.3.


### Estado posterior de jerarquía F.2 — 2026-12-08

La jerarquía presidencial quedó implementada y validada con unitarias, API y PostgreSQL aislado: 494 aprobadas, 0 fallidas y 3 omitidas en la regresión completa. El permiso preparado para persistir cambio de rol es únicamente `GRANT UPDATE (rol_db) ON TABLE public.administracion TO r_admin;`; requiere aprobación antes de aplicarse a bases existentes. No se ejecutó ningún script de permisos. La falla de health check encontrada en regresión se corrigió creando un scope por comprobación. Aceptación visual interactiva WPF pendiente solo si el protocolo institucional la requiere. F.3 no iniciado.

La reanudación detectó que esa completa posterior reportó código 1 pese a no tener aserciones fallidas: el fixture PostgreSQL agotó el timeout predeterminado al eliminar su base temporal marcada. Se amplió a 120 s el timeout del helper SQL privado del fixture, compartido por aprovisionamiento y limpieza. La focalizada sin PostgreSQL posterior, con restore/build/formato correctos: 56 aprobadas, 0 fallidas, 9 omitidas (TRX `%TEMP%\rerum-validacion-resultados\20261208-160750-460`). La regresión completa que confirme la limpieza corregida sigue pendiente, porque el diálogo Get-Credential no está disponible en el host de ejecución. Por ello, la validación PostgreSQL previa es evidencia histórica, no resultado posterior a este último cambio. No aplicar privilegios manuales ni iniciar F.3 antes de cerrar F.2.

### F.3 — Identificación de inventario por talla

El esquema vigente identifica el inventario por talla por sus relaciones actuales. Si se pierden todas, el Dashboard carece de evidencia suficiente para distinguir un consumible que antes usaba tallas de uno que nunca las usó. La alerta requiere al menos una relación actual de talla y excluye consumibles con unidad de medida. Los registros históricos sin modalidad o con relaciones simultáneas requieren revisión autorizada antes de una eventual conciliación.

### F.4 — Evidencia y decisiones pendientes

DT-08, DT-09, DT-10 y DT-16 cuentan con implementación local de paquete, diagnóstico, historial WPF y controles de destino. Quedan por ejecutar las pruebas PostgreSQL expresamente autorizadas y el recorrido integral con roles reales. Para UNC se requiere un mecanismo verificable de congelación o una captura coordinada con la autoridad del recurso compartido. Acordar exportación cifrada y autenticada, provisión de credencial automática, edición de política por el procedimiento presidencial y activación del programador y de retención. La recuperación en otro equipo y la promoción requieren aprobación separada. [Aceptación F.4](Aceptacion_F4_Respaldos_Y_Recuperacion.md).

### Pendientes tras la aceptación de F.4

- Autorizar y activar respaldos automáticos y retención efectiva.
- Aprobar exportación externa con cifrado autenticado y custodia de claves.
- Validar congelación de recursos UNC.
- Ensayar recuperación física, reprovisionar y comprobar permisos efectivos en el servidor recuperado.
- Cotejar documentación institucional firmada y autorizar la limpieza del residuo anterior de F.1.

### Pendientes para F.6

- Mostrar tamaños en KB, MB o GB, ajustar la distribución de columnas y mejorar la presentación del último respaldo.
- Usar estados visuales de integridad.
- Deshabilitar el botón de ensayo cuando el servidor no permite restauraciones y sustituir «No configurado» por un mensaje descriptivo.
- Diferenciar política propuesta y programación activa.
- Revisar la conectividad del indicador superior detectada durante F.3.
