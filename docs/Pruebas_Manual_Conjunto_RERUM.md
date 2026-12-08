# Lista de pruebas manuales para el conjunto residencial

Use esta lista después de integrar los cambios de A y B en `develop` y antes de cargar datos operativos. Anote fecha, equipo, versión, persona, resultado y evidencia sin incluir contraseñas, tokens ni datos personales completos. No use la base productiva para ensayos destructivos.

## Antes de empezar

- [ ] Confirmar respaldo inicial y una copia fuera del servidor.
- [ ] Confirmar PostgreSQL y API en el servidor; `GET /health` y `/health/ready` responden 200 y PostgreSQL está `Healthy`.
- [ ] Abrir el cliente desde otro equipo de la LAN mediante HTTPS y verificar el certificado y el nombre DNS; probar una identidad de servidor no confiable y confirmar que el cliente la rechaza.
- [ ] Confirmar ruta UNC de documentos, acceso con la identidad del servidor, permiso de escritura para respaldos y regla de firewall limitada a la red local.
- [ ] Confirmar versión de base y conteo de productos (369) y áreas/prefijos (21); no volver a ejecutar `01_schema.sql` sobre una base con datos.
- [ ] Tener disponibles cuentas de prueba por rol y productos/trabajadores descartables o una copia aislada.

## Autenticación, usuarios y trabajadores

- [ ] Login con credenciales correctas e incorrectas; forzar cambio de contraseña inicial.
- [ ] Intentos fallidos, bloqueo temporal, logout voluntario y nuevo login.
- [ ] Abrir una segunda sesión para la misma cuenta y comprobar la regla de sesión única; cerrar la primera y comprobar la recuperación.
- [ ] Intentar escritura con cuenta `SOLO_LECTURA`; la API debe impedirla.
- [ ] Crear, editar, desactivar y buscar trabajador; validar campos requeridos, identificación duplicada y selección de área. Abrir y cerrar el formulario en temas claro/oscuro para detectar errores XAML.
- [ ] Verificar rol Asistente y Administrador en cada pantalla y endpoint.

## Aprobaciones, préstamos, bajas e importación

- [ ] Asistente crea una solicitud y no puede aprobarla; Administrador la aprueba y la rechaza con motivo. Repetir la decisión debe ser bloqueado y la auditoría debe registrar actor y resultado.
- [ ] Solicitar préstamo con trabajador activo y activo disponible; comprobar estado, responsable, salida y vencimiento a las 17:30 local.
- [ ] Devolver un préstamo y confirmar disponibilidad del activo. Confirmar el cálculo del día siguiente para un préstamo creado después de las 17:30 sin cambiar el reloj del servidor.
- [ ] Intentar préstamo con trabajador inactivo, producto prestado, producto en baja y consumible; cada caso debe rechazarse.
- [ ] Crear baja lógica y física en una copia de prueba; comprobar límite configurado de 48 horas, motivo, aprobación y conservación del historial.
- [ ] Importar una copia del Excel real en una base aislada; comprobar duplicados, errores de fila, resumen y rollback. No reimportar en producción hasta acordar la regla de actualización de productos existentes.

## Respaldos, indicadores y Excel

- [ ] Generar respaldo, comprobar nombre con fecha/hora, tamaño y verificación mediante `pg_restore --list`.
- [ ] Restaurar el respaldo en base temporal desde la API y comprobar tablas/conteos; confirmar que se eliminó la base temporal.
- [ ] Descargar `GET /indicadores/resumen` con administrador para un período conocido y comparar con consultas de lectura; probar fechas límite y rango invertido.
- [ ] Descargar `GET /indicadores/resumen/excel`, abrir el XLSX en Excel y revisar hoja, encabezados, acentos, período y valores. Confirmar que ningún texto comienza como fórmula ejecutable.
- [ ] Confirmar que una cuenta sin sesión o sin rol Administrador no consulta ni exporta indicadores.
- [ ] La vista gráfica del dashboard y consumo de esta exportación desde las pantallas de A siguen pendientes de integración visual.

## LAN, reinstalación y recuperación

- [ ] Reiniciar el servidor y comprobar que PostgreSQL y la API arrancan; revisar salud y login desde dos equipos.
- [ ] Reiniciar o reinstalar un cliente y confirmar que los datos del servidor permanecen intactos.
- [ ] Simular pérdida de servidor solo en equipo/copia aislada: levantar otra instalación, restaurar dump y archivos, verificar datos y TLS antes de cambiar el destino de los clientes.
- [ ] Probar cambio de DNS/IP y confianza del nuevo certificado con A; el descubrimiento automático aún no está implementado.
- [ ] Probar dos clientes simultáneos para dos préstamos del mismo activo, stock concurrente, sesión única y solicitud de aprobación repetida.

## Registro de ejecución

| Fecha/equipo | Prueba | Resultado | Evidencia o incidencia | Responsable |
|---|---|---|---|---|
|  |  | Pendiente |  |  |

Las pruebas de concurrencia, TLS LAN, permisos UNC, reinicio del servidor y recuperación en otro equipo requieren coordinación con Persona A/administración y al menos dos equipos para los casos simultáneos. Una sesión de trabajo de una sola persona puede completar el resto de forma secuencial con cuentas y datos de prueba.
