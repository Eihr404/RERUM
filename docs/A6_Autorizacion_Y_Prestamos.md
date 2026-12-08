# A.6 — Aclaración de autorización y flujos de préstamos

La Persona A autorizó la elección entre registro inmediato y solicitud pendiente para el Asistente con escritura. La decisión contradice expresamente la aprobación administrativa obligatoria en las secciones 4.1 a 4.3 de 01_Contexto_Y_Arquitectura.md y en la sección 2.1 de 05_Seguridad_Y_Codificacion.md. Se registra como aclaración de implementación y queda pendiente su ratificación formal por la administración antes del cierre de aceptación. Los documentos institucionales se conservan.

| Operación | Administrador con escritura | Asistente con escritura | Solo lectura |
| --- | --- | --- | --- |
| Registrar salida por medida | Inmediata | Inmediata o pendiente | Consulta autorizada |
| Registrar salida por talla | Inmediata con desglose | Inmediata con desglose | Consulta autorizada |
| Registrar reposición por medida | Inmediata | Inmediata o pendiente | Consulta autorizada |
| Registrar reposición por talla | Inmediata con desglose | Inmediata con desglose o pendiente con total | Consulta autorizada |
| Registrar préstamo propio | Inmediato | Inmediato o pendiente | Consulta autorizada |
| Resolver una solicitud pendiente | Sí | Bloqueado | Bloqueado |

La API recibe AutorizarAhora como opción explícita. El Administrador registra directamente y conserva la resolución de solicitudes pendientes históricas. Para el Asistente, omitir el campo conserva el registro pendiente. El actor y autorizador se obtienen de la sesión vigente bajo bloqueo. Las autorizaciones directas del Asistente generan MOVIMIENTO_AUTOAUTORIZADO o PRESTAMO_AUTOAUTORIZADO. La lógica de Compras, Bajas, Usuarios y Respaldos conserva sus políticas.

Las reposiciones son ajustes independientes sobre productos existentes. En una reposición pendiente por talla, sal_d_prod guarda la cantidad total. El administrador distribuye esa cantidad al aprobar y el servidor valida catálogo, duplicados, modalidad y total bajo el bloqueo de inventario. La auditoría conserva la distribución aplicada. Las salidas pendientes por talla siguen bloqueadas porque la talla solicitada por el trabajador debe conservarse. Una salida inmediata tampoco puede agotar toda la distribución y eliminar la modalidad de control.

El formulario de préstamo usa el selector de Productos para buscar activos por nombre, código, categoría y área e introducir un código mediante lector HID. Reutiliza el directorio de trabajadores y el selector documental. La configuración vigente calcula el límite predeterminado y el registro admite un límite alternativo por operación dentro de las reglas existentes. La cuenta presidencial conserva la facultad exclusiva de cambiar el valor predeterminado general. El PDF u otro archivo autorizado se registra junto con el préstamo mediante la misma transacción y compensación documental de A.6. Las solicitudes pendientes conservan el activo disponible hasta que una aprobación revalide y aplique el préstamo.

Préstamos y Devoluciones compartían un ContentControl cuyo DataTemplate seguía siendo el mismo al cambiar la ruta. La vista guardaba su primera ruta en un campo inicializado solo al construir el cliente, y cambiar el contenido entre rutas no obligaba a recrear la vista. Ahora cada ruta tiene su propio contenido y la salida cancela la consulta vigente. Préstamos muestra creación, solicitudes e historial. Devoluciones muestra préstamos aprobados que admiten devolución y su filtro de devueltos. La vista conserva las reglas de devolución de la API.

## Validación manual pendiente

1. Entrar como Asistente con escritura. Autorizar una salida por medida y otra por talla. Comprobar saldos, actor y auditoría. Registrar una reposición por talla con total, salir de la sesión y aprobar como administrador con la distribución exacta.
2. Confirmar que el asistente solo resuelve su operación al crearla y que el modo solo lectura bloquea el registro. Rechazar una solicitud pendiente y comprobar que el saldo queda intacto.
3. Buscar un activo disponible por nombre y por código, repetir con el lector HID y registrar un préstamo con evidencia. Hacer otro pendiente y comprobar la disponibilidad hasta la aprobación.
4. Cambiar directamente entre Préstamos y Devoluciones mientras carga el historial. Verificar encabezado, visibilidad de Nuevo préstamo, acciones y estado vacío. Probar el filtro de devueltos.
5. El desarrollador confirmó que el 500 anterior se debía a permisos PostgreSQL insuficientes y que al aplicar el script de A.6 funcionaron saldo, documentos y Préstamos HTTPS. Para esta revisión del script se añaden los permisos granulares de alta y resolución de préstamos, estado del activo e inserción por talla. El script no se ejecutó en esta intervención y la aceptación de la nueva modalidad requiere comprobar los permisos efectivos en la base aislada.
