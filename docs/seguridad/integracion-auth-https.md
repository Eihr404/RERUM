# Integración de autenticación y autorización

La rama `fix/integracion-seguridad` une el shell y el transporte de A.1/A.2 con los pasos 1.3.3–1.3.10 y 1.4 de Persona B. El perfil PBKDF2 endurecido de 1.3.2 se conserva. La integración mantiene los commits originales y las 118 pruebas históricas de A.1/A.2.

## Contratos de integración

- El login usa las vistas y ViewModels de autenticación. El shell de A se abre tras completar el login y un cambio obligatorio si corresponde. La previsualización explícita de Debug carece de sesión. La navegación visual refleja el rol y las políticas de la API determinan el acceso efectivo.
- El transporte de aplicación es `ClienteApi`. `ClienteAutenticacionApi` adapta los DTO y sus rutas. Windows valida el certificado de cada conexión HTTPS. La versión Debug admite HTTP solo para los dos controles de salud sin autorización. El servidor rechaza otras solicitudes HTTP y no redirige credenciales.
- El destino se conserva en la configuración de A.2. El token solo vive en memoria y queda vinculado al origen que lo emitió. Un cambio confirmado intenta cerrar la sesión en ese origen antes de cancelar sus solicitudes restantes y persistir el nuevo destino.
- El login serializa por nombre de usuario con un bloqueo transaccional y traduce únicamente el conflicto del índice de sesión activa. Se limita el login a 30 solicitudes por minuto por IP. Una contraseña incorrecta produce una respuesta genérica incluso si la cuenta está bloqueada.
- El sondeo `GET /auth/me` no renueva actividad. Las actualizaciones de actividad comprueban vigencia y estado en PostgreSQL. Logout y revocación actualizan una sesión activa de forma condicional y guardan la auditoría en la misma transacción.
- El actor de auditoría proviene de la sesión autenticada. El origen de red y el agente acotado se conservan como metadatos. La redacción transversal, consulta de auditoría y unificación de errores quedan para A.3. La resolución de solicitudes pendiente de aprobación conserva su bloqueo transaccional. Los efectos de inventario pertenecen a cada módulo.

## Login real por HTTPS en desarrollo local

Configura una conexión expresamente autorizada hacia una base de pruebas aislada siguiendo la [guía de desarrollo](../04_Guia_Desarrollo.md). Estos comandos usan un certificado de desarrollo para `localhost`, en el mismo equipo. La confianza para el despliegue LAN se administra mediante certificados de la organización y sigue pendiente.

```powershell
dotnet dev-certs https --check --trust
# Si falta el certificado de desarrollo, créalo y autoriza la confianza de Windows.
dotnet dev-certs https --trust
dotnet run --project src/Rerum.Server --no-launch-profile -- --urls https://localhost:7246
```

En otra consola ejecuta `dotnet run --project src/Rerum.Desktop`, abre **Configurar servidor**, guarda `localhost`, puerto `7246`, protocolo **HTTPS**, y prueba con una cuenta de la base aislada. Verifica cambio obligatorio, logout y regreso al login. Repite con un nombre que no esté cubierto por el certificado y comprueba que se rechaza. Para desplegar fuera del equipo de desarrollo, limita la escucha de la API a HTTPS y usa el nombre de LAN cubierto por su certificado.

## Evidencia local y regresiones del cliente

El desarrollador informó 233 pruebas aprobadas (196 unitarias y 37 de integración) antes de la corrección final de WPF. Con PostgreSQL aislado validó credenciales correctas e incorrectas, roles, solo lectura, cambio obligatorio, sesión única y regreso al login al guardar un servidor distinto. El logout voluntario cerraba WPF por completo, aunque se podía volver a entrar tras reiniciar la aplicación.

El logout esperaba la API sin conservar el contexto de WPF. La notificación podía alcanzar las suscripciones de comandos del shell desde un hilo de trabajo antes de que se encolara la transición. Guardar otro servidor ya notificaba desde la interfaz. Ambos flujos utilizan la señal de finalización que cierra el shell y permite que el ciclo existente en `App` abra un único login. Al cerrar la ventana con los controles de Windows, el ciclo sale. El logout cancela el sondeo, intenta cerrar la sesión remota, limpia token e identidad y, si falla la comunicación, muestra que el servidor no confirmó el cierre. Probar otro destino sin guardar deja intacta la sesión.

Codex confirmó por huella `952EE5E5BCA68A7696465F517CDD96A413DAFEEF` el sujeto `CN=localhost`, con vigencia del 20 de abril de 2026 al 20 de abril de 2027. Los SAN incluyen DNS `localhost`, `*.dev.localhost`, `*.dev.internal`, `host.docker.internal` y `host.containers.internal`, e IP `127.0.0.1` y `::1`. Esto explica por qué funcionaron ambos destinos probados por el desarrollador mediante HTTPS. Se consultaron únicamente los metadatos públicos.

Codex ejecutó dos regresiones TLS con Kestrel en loopback y el certificado sintético existente, cuyo SAN contiene solo `127.0.0.1`. El transporte estándar rechazó la cadena no confiable con la IP y detectó además el error de nombre con `localhost`. Las pruebas se ejecutaron con acceso al proveedor criptográfico de Windows, sin cambios de confianza. Las pruebas HTTP/HTTPS del servicio cubrieron expiración absoluta, por inactividad y revocación. Las unitarias del shell cubrieron la notificación en el contexto de UI, la eliminación de identidad y token, la cancelación del sondeo, la finalización única y la conservación de una sesión nueva frente a una respuesta anterior.

Para aceptar el PR, repite en WPF el logout con la API disponible y detenida. Comprueba que el proceso sigue activo con un solo login y que puedes volver a entrar cuando el servidor permita una nueva sesión. Tras un cierre sin confirmación puede persistir la sesión remota hasta que expire o se revoque. Verifica también el cierre con **X**, probar otro servidor sin guardar, guardar un cambio real, recibir un `401` por expiración o revocación y la separación de la previsualización Debug de la ruta de acceso real. Quedan pendientes los certificados de despliegue, su distribución y renovación, el descubrimiento LAN y las pruebas HTTPS entre equipos.

## Cierre remoto al cambiar de servidor

El desarrollador confirmó por HTTPS que el logout voluntario regresa al login y permite entrar de nuevo, que cerrar con **X** conserva el cierre normal y que guardar otro destino invalida la sesión local. En `rerum_pruebas_manual`, al guardar un puerto sin API y restaurar `localhost:7246`, el login devolvía un conflicto de sesión única. La consulta del desarrollador mostró una sesión `ACTIVA` sin fecha de finalización. Reiniciar la API o WPF no cambió ese estado.

Con el flujo anterior, guardar sustituía el destino y cancelaba su contexto antes del evento que limpiaba la sesión local. El evento no pedía el logout remoto. Ahora el diálogo reutiliza la confirmación de A.1 y avisa si la última prueba de ese destino falló. Al confirmar un cambio efectivo, el diálogo mantiene bloqueado el shell y detiene su sondeo. WPF envía `POST /auth/logout` exclusivamente al origen HTTPS anterior con el plazo del cliente común. Después limpia token e identidad, cancela las operaciones del origen anterior, guarda el destino y vuelve al login. Probar sin guardar, cancelar la confirmación y volver a guardar el mismo destino conservan la sesión.

Si el origen previo no confirma el logout, el cambio confirmado limpia la sesión local y el login informa que el cierre remoto quedó sin confirmar. Una sesión todavía vigente sigue sujeta a sesión única hasta su expiración o revocación autorizada. Si falla la escritura de la configuración después del logout, se conserva el destino anterior y se pide iniciar sesión allí. El token anterior se elimina de memoria.

Para aceptar el cambio en WPF, reproduce el caso con el nuevo destino indisponible, primero cancelando y luego guardando, y comprueba que al restaurar `localhost:7246` puedes entrar con la API anterior disponible. Repite con el servidor anterior detenido para comprobar el aviso y la conservación de sesión única. Estas verificaciones deben usar la base aislada.

## Publicación y regularización

Persona A aprobó la integración en la rama temporal. La suite completa del desarrollador, con PostgreSQL aislado, registró **243 aprobadas, 0 fallidas y 0 omitidas** en 14,4 s. La compilación terminó correctamente en 16,2 s. Las 225 comprobaciones anteriores de Codex se ejecutaron sin PostgreSQL e incluyeron los dos rechazos TLS documentados arriba.

La aceptación manual del desarrollador cubrió autenticación HTTPS, credenciales incorrectas, roles y permisos, solo lectura, cambio obligatorio, sesión única, logout y nuevo login sin reinicio, cierre con **X**, cancelación del cambio, guardado del mismo destino y logout en el origen al cambiar, seguido de un nuevo login al restaurarlo. Si la API anterior estaba apagada, el cambio local fue correcto y la recuperación inmediata exigió revocar la sesión en el entorno aislado. En operación, la expiración y la revocación administrativa siguen siendo las vías de recuperación.

Los pasos 1.3.3–1.3.10 quedaron implementados e integrados en `fix/integracion-seguridad`. Quedó validada la infraestructura de 1.4. Continúan pendientes A.3, el uso de la política presidencial en el cambio real de hora límite, los efectos de aprobaciones en inventario y préstamos y la revocación administrativa desde gestión de usuarios. También quedan pendientes HTTPS entre equipos, distribución y renovación de certificados LAN, descubrimiento LAN, reconciliación de EF Core y las validaciones manuales sin evidencia directa.

Tras validar PostgreSQL, WPF y HTTPS, publica la rama temporal mediante PR a `develop`. `main` conserva el verificador anterior en el PR #3. Preparar luego un PR autorizado que incorpore la corrección y la base validada desde `develop`, comprobando la ascendencia y los archivos del perfil criptográfico. Evitar distribuir la rama estable anterior para autenticar cuentas reales mientras persista esa diferencia. La reconciliación del historial de EF Core requiere aprobación independiente.
