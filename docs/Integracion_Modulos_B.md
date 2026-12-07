# Integración de los módulos de Persona B

| Módulo | Backend en el candidato | WPF y validación funcional pendiente |
|---|---|---|
| Usuarios y permisos | Administración, revocación y auditoría dentro de la transacción de cada modificación sensible. | Pantalla integrada en el shell. Validar alta, edición, desactivación, restablecimiento y revocación con roles reales en un entorno aislado. |
| Trabajadores | CRUD, activación y catálogo de áreas de trabajo. | Pantalla y mantenimiento de áreas integrados. Validar duplicados, reasignación y borrado concurrente. |
| Préstamos y devoluciones | Servicios de Persona B integrados con el manejo de errores común. | Consulta de historial. Flujo de registro pendiente del selector de productos y de las reglas de vencimiento. |
| Bajas | Servicios y aprobaciones de Persona B. | Consulta de historial. La ejecución de bajas desde WPF queda pendiente de confirmación y validación del flujo. |
| Importación Excel | Lector ClosedXML con límites y validación previa. Se conserva la política vigente de filas válidas. | Consulta de historial. Validar importación, duplicados, reimportación y rollback con catálogos del entorno aislado. |
| Respaldos | Generación, consulta y comprobación del catálogo del dump. Restauración y prueba de restauración bloqueadas por la API. | Consulta de historial. Validar permisos, generación y lectura del catálogo en una instalación aislada. |

El cliente WPF usa el transporte compartido y cancela solicitudes al salir de la pantalla, cerrar sesión o cambiar de servidor. Los módulos mantienen correlación, errores y auditoría de A.3. Las áreas de trabajo siguen siendo el catálogo de trabajadores y las categorías de área siguen siendo el catálogo de inventario.

El bloqueo transaccional de gestión de usuarios serializa login, cambios de contraseña, revocación y administración de cuentas. Cada mutación administrativa vuelve a consultar al actor después de adquirirlo. Esta serialización limita la concurrencia entre operaciones de cuentas.

Los futuros módulos de productos, compras y movimientos deben adquirir el bloqueo transaccional `INVENTARIO_ACTIVOS` antes de consultar disponibilidad para modificarla. Préstamos y bajas comparten ese bloqueo. En operaciones que también requieren el bloqueo `TRABAJADORES`, se conserva el orden inventario y luego trabajadores.

## Recuperación

Las dos rutas de restauración responden con HTTP 403. `pg_restore --list` inspecciona el catálogo del dump. Para verificar la recuperación se requiere restaurar y comprobar el contenido en una base nueva aislada, con una cuenta de mantenimiento separada. El procedimiento debe verificar la instancia y el nombre del destino antes de cualquier escritura y rechazar destinos existentes. El rol de ejecución de la API debe seguir sin CREATEDB, propiedad de tablas ni DDL.

La carpeta de respaldos requiere permisos de escritura para la cuenta de servicio y acceso restringido a administradores de recuperación. La prueba de recuperación debe incluir restauración, comprobaciones de esquema y datos, imágenes, documentos, configuración y permisos. El dump cubre PostgreSQL. La aplicación de privilegios SQL de A.3 a instalaciones existentes y la reconciliación del historial EF Core siguen pendientes.

## Decisiones pendientes

- El plan fija las 17:30 locales del día de salida salvo fecha y hora alternativa, y reserva el cambio de la hora a la cuenta presidencial. El candidato de Persona B desplaza el vencimiento al día siguiente. Confirmar ese comportamiento antes de aceptar el flujo.
- El plan y la decisión de administración fijan 48 horas y restringen la baja física de activos con relaciones. Confirmar las excepciones. Acordar qué ocurre con activos de préstamos múltiples y cuándo cabe solicitar baja lógica después del rechazo de una baja física.
- Confirmar la política de importación parcial. El candidato conserva el procesamiento de filas válidas cuando el archivo también tiene filas inválidas.
- Aprobar el alcance y procedimiento de recuperación antes de habilitar restauración.

## Evidencia automatizada de la integración

Codex ejecutó 258 pruebas unitarias, 47 WPF, 31 HTTP/HTTPS y 2 del lector Excel. Las 338 pruebas pasaron, sin fallos ni omisiones en las selecciones ejecutadas. Las 256 pruebas de A.3 fueron reportadas previamente por el desarrollador. La suite con PostgreSQL y la aceptación manual quedan pendientes. La ejecución local carecía de una variable RERUM_TEST_CONNECTION autorizada.
