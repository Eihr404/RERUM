# Plan de finalización de RERUM

Base de partida **ea3cce9**, con las entregas de ambas personas integradas. Un solo flujo de desarrollo sobre feature/finalizacion-rerum y posterior revisión hacia develop. El esquema PostgreSQL y las migraciones son inmutables para estos bloques. La matriz de evidencia está en [Diagnóstico integral](Diagnostico_Integral_RERUM.md). Cada bloque es una intervención completa, con validación y documentación propias. Las decisiones sin ratificar se mantienen explícitas.

## 1. Base reproducible, seguridad e integridad

- **Objetivo y dependencia.** Habilitar una aceptación segura antes de añadir escrituras WPF o usar los resultados para indicadores. Obtener la decisión de administración sobre autoautorización, vencimiento e importación parcial. Mantener las variantes bloqueadas y validarlas como tales hasta disponer de una decisión.
- **Actividades.** Usar una instancia aislada y una base de control preaprovisionada. El fixture crea y retira únicamente sus bases temporales marcadas bajo autorización explícita y aplica el SQL vigente con la cuenta de mantenimiento. Ejecutar las pruebas de negocio con la cuenta operativa y datos sintéticos. Separar los casos que requieren conexiones múltiples y commits de los que pueden revertirse por transacción. Comparar el esquema SQL con EF en la base temporal y reservar para una inspección de solo lectura el contraste con instalaciones existentes, incluidos índices, secuencias, historial y concesiones.
- **Actividades.** Preparar un aprovisionamiento granular consolidado con comprobación de destino y auditoría. Partir de los scripts manuales y extender únicamente lo demostrado por operaciones EF. Corregir DbSet.Update de entidades rastreadas si exige columnas ajenas. Revisar autorizaciones de documentos, permisos de almacenamiento, sesiones y cierres abruptos. Ensayar stock, doble aprobación, traspasos compra/movimiento, préstamos/devoluciones, bajas y códigos concurrentes.
- **Reutilización.** IUnidadDeTrabajo, EfectosInventario, repositorios EF, InterceptorAuditoria, ErrorApi, fixture granular de préstamos y ACL manual de A.5/A.6.
- **Aceptación y pruebas.** Suite base repetible bajo rol operativo, auditoría inmutable, rollback real y casos de 403/409; revisión de columnas SQL y pruebas HTTPS, de bloqueo y de sesión. Ningún DDL o escritura sobre bases reales. Riesgo principal: permisos efectivos diferentes del script y resultados inciertos al perder la conexión.

## 2. Flujos obligatorios WPF y depuración conjunta

- **Objetivo y dependencia.** Cerrar los flujos incompletos después de identificar permisos y decisiones del bloque 1.
- **Actividades.** Conectar bandeja de aprobaciones global a endpoints existentes, con detalle y acciones por tipo y rol. Completar Bajas con selector, motivo, prevalidación, confirmación, revisión y consulta; definir las variantes con relaciones y consolidar la baja lógica por talla sin reabrir stock. Completar Importación mediante selector Excel, previsualización por fila, confirmación, historial y resultado parcial confirmado. Cerrar Usuarios y Trabajadores con alta real bajo ACL granular y estados de error. Completar el flujo de carga de imágenes de producto usando la raíz y las validaciones de archivos vigentes. Integrar controles de respaldo básico en WPF del bloque 4. Mantener flujos A.6 y consolidar los reportes de incidentes.
- **Reutilización.** ClienteApi, ContextoModulo, contratos de Persona B, SelectorProductos, presentadores WPF, gestión documental y auditoría. Mantener la lógica autorizada de préstamo y devolución. Resolver con administración el trabajador de un ajuste sin destinatario, las tallas pendientes, el agotamiento completo y la reactivación de modalidad. Evitar una nueva forma de guardar tallas en campos ajenos.
- **Aceptación y pruebas.** Casos por rol con altas y escrituras reales, archivo inválido, duplicados, rechazo, rollback, auditoría, navegación y recursos de ambos temas. Vigilar que toda pantalla de sólo lectura permanezca protegida en servidor.

## 3. A.7 — Alertas, dashboard, indicadores y reportes

- **Objetivo y dependencia.** Dar visibilidad sobre operaciones consolidadas del bloque 2. Acordar rol de lectura, definición de bajo mínimo, agotado, reposición y notificaciones, y qué estados cuentan como operación ejecutada.
- **Actividades.** Conectar resumen administrativo, fechas locales y XLSX existentes a WPF. Agregar alertas por producto y vistas operativas de inventario, compras/gasto por proveedor, consumo por producto/categoría/trabajador/área, entradas y salidas, préstamos activos/vencidos, pendientes y actividad. Ajustar filtros de bajas y estado finalizado de préstamos. Reutilizar IExportadorExcel, con columnas legibles, filtros idénticos a la pantalla y autorización. Antes de combinar magnitudes, separar unidad y modalidad. Separar compras aprobadas de reposiciones independientes y fechar movimientos por efecto autorizado. Documentar que área del trabajador es la vigente si se decide usarla.
- **Aceptación y pruebas.** Datos sintéticos PostgreSQL contrastables con consultas de referencia y períodos que cruzan límites locales, tipos homogéneos, pendientes y rechazos no imputados al consumo, cero/umbral, roles, XLSX, estado vacío y cancelación. Riesgos de interpretación: contar cabeceras pendientes como consumo, restar dos veces compras y ajustes, o incluir préstamos cerrados por pérdida como atrasados.

## 4. Respaldo integral y recuperación segura

- **Objetivo y dependencia.** Recuperar una instalación completa, bajo políticas de archivos, privilegios y raíces verificadas.
- **Actividades.** Reutilizar generación y verificación de dump y restauración de prueba con cuenta separada. Definir consistencia mediante ventana coordinada de escrituras o mecanismo equivalente validado. Empaquetar dump, adjuntos, imágenes y configuración recuperable; proteger secretos por canal separado. Incorporar manifiesto versionado con rutas relativas, tamaños, SHA-256, metadatos y verificación de integridad referencial. Excluir temporales, huérfanos confirmados y directorio de respaldos del propio paquete. Documentar reconciliación de archivos y espacio/retención. Probar el equipo de recuperación con un destino nuevo, validar y promover mediante decisión operativa explícita. Mantener bloqueada la restauración sobre base activa.
- **Aceptación y pruebas.** Restaurar en destino aislado, detectar archivo ausente/manifiesto dañado, validar conteos, roles, documentos e imágenes y arranque HTTPS. Simular fallo a mitad y recuperación de tarea/carpeta. Riesgo: copia de base y archivos de instantes incompatibles.

## 5. A.8 — LAN e identidad del servidor

- **Objetivo y dependencia.** Descubrir, identificar y recuperar conexión sin IP fija ni acceso a Internet. Decidir técnica compatible con red real, DNS y certificados, con política de varios servidores.
- **Actividades.** Añadir descubrimiento y redetección con validación HTTPS previa a credenciales. Preservar entrada manual y configuración del cliente. Distinguir anuncio LAN de identidad confiable, manejar varios anuncios, suplantación, caída y cambio de IP. Establecer CA/SAN y rotación, con revocación de sesión al cambiar de destino. Usar ClienteApi y las pruebas TLS, sin omitir validación de cadena.
- **Aceptación y pruebas.** Dos equipos en LAN sin Internet, servidor antes/después del cliente, Wi-Fi/Ethernet aplicables, certificado correcto, vencido o ajeno, descubrimiento bloqueado con alternativa manual, cambio IP y recuperación, conexión concurrente. Riesgo: multicast o DNS no disponible, confianza instalada incorrectamente o credenciales enviadas a otro origen.

## 6. Instalación de servidor y cliente

- **Objetivo y dependencia.** Instalar, actualizar, reiniciar y retirar con artefactos reproducibles. Depende de bloques 1, 4 y 5.
- **Actividades.** Ensayar Publicar-Servidor, Instalar-Servidor y Desinstalar-Servidor en VM/equipo aislado. Separar aprovisionamiento PostgreSQL del rol operativo, señalar SQL histórico destructivo y documentar reutilización del catálogo instalado. Revisar cuenta de Windows, PFX/ACL, almacenamiento persistente fuera de binarios, salud, firewall, arranque automático y comportamiento tras caída. Resolver si la tarea basta o se requiere servicio nativo según la entrega. Preparar instalador WPF offline con paquetes/CA/configuración documentados, actualización y desinstalación que conserven datos del servidor. Añadir instrucciones de reparación/reinstalación y vuelta a la versión anterior.
- **Aceptación y pruebas.** Instalación en limpio sin editar fuente, instalación sobre entorno de pruebas existente sin perder datos, retiro sin destrucción y arranque automático con comprobaciones de salud. Verificar permisos mínimos, acceso UNC/local y conexión desde dos equipos. Riesgo: LocalSystem más privilegiado de lo requerido o configuración/certificado expuesto al reemplazar binarios.

## 7. Presentación, aceptación y entrega

- **Objetivo y dependencia.** Cerrar las deudas de presentación después de estabilizar flujos y despliegue.
- **Actividades.** Unificar fechas locales, etiquetas, formatos y accesibilidad; eliminar placeholders de las opciones obligatorias y validar navegación, temas, acciones por estado y errores recuperables. Completar matriz de evidencia, ejecutar pruebas integrales por rol y documentar operación, instalación, recuperación, limitaciones aprobadas y entrega. Revisar ascendencia y preparar promoción validada hacia main mediante el flujo Git. No mezclar esa regularización con cambios funcionales.
- **Aceptación y pruebas.** Recorrido conjunto con datos y equipo de prueba, pruebas unitarias, WPF, HTTPS, PostgreSQL granular, lector físico, LAN offline y recuperación en equipo alterno. Registrar por separado resultados manuales y automatizados, omisiones justificadas y decisión formal de cada excepción. Riesgo: presentar una opción de menú, un dump legible o una revisión estática como aceptación integral.

## F.1 — Persistencia y validación PostgreSQL

F.1 quedó aceptado por el desarrollador con PostgreSQL 17 aislado en `localhost:5433` y cuentas separadas. Compilación satisfactoria, 464 pruebas, 461 aprobadas, 0 fallidas y 3 omitidas, 77,5 segundos de pruebas y 79 segundos en total. Continúan pendientes las carreras cruzadas sin prueba, el rollback documental integral, la restauración opcional, la reconciliación de EF Core, el agotamiento completo por talla y la ratificación formal de la autoautorización. [Infraestructura de pruebas PostgreSQL](Infraestructura_Pruebas_PostgreSQL.md).

## F.2 — Módulos operativos

Las pantallas operativas de Bajas, Importación y Aprobaciones están conectadas. La siguiente validación del bloque es ejecutar las regresiones PostgreSQL con la matriz de F.1 y realizar el recorrido HTTPS con datos sintéticos. F.3 depende de confirmar la consistencia del inventario y los estados de operaciones que alimentarán los indicadores. [Guía de aceptación de F.2](Aceptacion_F2_Modulos_Operativos.md).

La decisión de F.2 separa las operaciones futuras: Compras gestiona adquisiciones y reposiciones; Movimientos solo registra salidas. Se conservan consultas y registros históricos de reposiciones. Definir cómo resolver solicitudes de reposición pendientes anteriores antes de cerrarlas. La aprobación por talla sigue limitada por el esquema actual. La aceptación de correcciones aún requiere reproducir el error de Usuarios y ejecutar PostgreSQL aislado después de los cambios.

**Actualización de validación F.2 (2026-12-08):** transferencia presidencial y diagnóstico específico de conciliación por talla implementados; 315 unitarias, 60 WPF y 80 HTTP/HTTPS pasaron con build sin advertencias y formato verificado. Las 38 omisiones incluyen integración PostgreSQL. Las pruebas PostgreSQL nuevas y regresiones generales en `127.0.0.1:5433` requieren ejecutar `scripts/validacion/Validar-Rerum.ps1` con las credenciales seguras del mantenedor/operador. Los scripts de privilegios están preparados, no ejecutados. F.3 permanece bloqueada hasta aceptación F.2.

## F.4 — Aceptación del alcance probado (2026-12-09)

F.4 quedó aceptado con dos ensayos PostgreSQL, un ensayo integral ZIP por HTTPS real, el recorrido WPF manual acreditado y una regresión completa de 518 aprobadas, 0 fallidas y 4 omitidas. La recuperación física, las decisiones operativas y las mejoras visuales siguen registradas como pendientes. [Aceptación de F.4](Aceptacion_F4_Respaldos_Y_Recuperacion.md#cierre-aceptado--2026-12-09).
