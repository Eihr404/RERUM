# RERUM — Cliente HTTP y conexión del escritorio

## Configurar y comprobar la API

1. Abre RERUM y pulsa **Configurar servidor** desde la pantalla de acceso. En la previsualización del shell, usa **Configuración** y luego **Configurar servidor**.
2. Introduce un nombre que resuelva en la LAN o una dirección IP, un puerto entre 1 y 65535 y el protocolo **HTTPS**. Indica solo el nombre o la IP en el primer campo. Elige un destino incluido en el certificado confiable del servidor.
3. Pulsa **Probar conexión**. El diálogo comprueba el destino introducido sin cambiar el destino guardado. **Guardar configuración** activa la dirección, la conserva localmente y vuelve a comprobarla. **Cancelar operación** interrumpe una prueba o un guardado todavía en curso.
4. Reinicia el cliente para confirmar que recuerda el destino. Usa **Volver a comprobar** después de recuperar la red o el servicio. Si cambia la IP y el nombre sigue resolviendo al equipo correcto, conserva el nombre. Si usabas la IP, edita el destino y verifica su identidad.

La configuración queda en `%LOCALAPPDATA%\Rerum\conexion.json`. El archivo contiene solo `servidor`, `puerto` y `protocolo`. El guardado sustituye el archivo después de escribir una copia temporal en el mismo directorio. Un archivo inválido se muestra como error de configuración y puede sustituirse desde el diálogo.

Para una comprobación de desarrollo, inicia la API local según la guía de desarrollo y selecciona **HTTP (solo salud en Debug)** con el puerto correspondiente. Release solo admite HTTPS. Los estados de salud obtenidos por HTTP se identifican como resultados de desarrollo.

## Interpretar el estado

| Resultado | Significado |
|---|---|
| Servidor no configurado | Falta un destino guardado. |
| Comprobando conexión | Hay una verificación activa. |
| API y PostgreSQL disponibles | `/health` confirmó el proceso y `/health/ready` confirmó PostgreSQL. |
| API disponible, PostgreSQL no disponible | La API respondió y `/health/ready` devolvió HTTP 503 con la comprobación de PostgreSQL explícitamente no saludable. |
| Servidor inaccesible o tiempo agotado | No se pudo obtener una respuesta de salud válida dentro del plazo. Revisar LAN, DNS, puerto y servicio. |
| Error de configuración | El destino local es inválido o el archivo no se pudo leer. |
| Identidad del servidor no confiable | Falló el establecimiento seguro de HTTPS. Revisar certificado, nombre, confianza de Windows y configuración TLS. |
| Respuesta de salud inválida | La forma del contenido no coincide con lo que devuelve RERUM. |

El indicador corresponde a la última comprobación del destino guardado. La API sigue siendo la fuente de verdad para cada operación.

## Reutilización por Persona B

La composición de `App` crea un `ClienteApi` para toda la aplicación. `ClienteAutenticacionApi` lo adapta a los contratos existentes y vincula cada operación al destino configurado. Al cambiar el destino se cancelan las operaciones anteriores, se vacía la sesión en memoria y el shell devuelve al login. Una llamada usa un `ConfiguracionServidor` validado, un método HTTP, una ruta del mismo servidor, un DTO opcional y un `CancellationToken`. El cliente devuelve `ResultadoApi<T>` con el estado de transporte, el código HTTP cuando se recibió y el DTO de respuesta. Los mensajes de error son locales y no incluyen cuerpos de error, credenciales o excepciones remotas.

| Flujo futuro | Punto de integración |
|---|---|
| Login | Enviar el DTO de login existente con `EnviarAsync<LoginResponse>` por HTTPS, en la ruta que publique Persona B. |
| Validar sesión | Enviar la autorización de esa sesión por petición y manejar el código HTTP. |
| Cambiar contraseña | Enviar el DTO existente por HTTPS. La API decide si es obligatorio y valida la sesión. |
| Logout | Enviar la solicitud autorizada. El cliente HTTP acepta HTTP 204 sin requerir un DTO. |
| Solicitudes autenticadas | Pasar la autorización por petición desde el proveedor de sesión de Persona B. Vincularla al destino que la emitió y finalizar la sesión si se cambia ese destino. |

La API implementa `POST /auth/login`, `GET /auth/me`, `POST /auth/change-password` y `POST /auth/logout`. El sondeo de `/auth/me` comprueba la sesión sin renovar la actividad. El adaptador presenta mensajes y códigos conocidos de autenticación. La unificación transversal de errores sigue en A.3. Acordar con ambas personas la emisión, distribución, renovación y recuperación de certificados de la LAN. El transporte usa la validación TLS predeterminada de Windows, incluida la identidad del nombre o IP, y desactiva redirecciones automáticas, cookies y proxy. El plazo máximo general es 10 segundos por solicitud y el establecimiento de conexión tiene un plazo de 4 segundos. Las operaciones de escritura se envían una vez. El descubrimiento del servidor sigue pendiente.

## Estado de validación

A.2 está implementado y validado localmente. El desarrollador verificó WPF, API y PostgreSQL por HTTP en Debug, incluida la persistencia, ambos órdenes de arranque, el tiempo de espera, la recuperación y la conservación del destino al cerrar sin guardar. La suite completa reportada fue de 118 pruebas correctas. La [guía de progreso](03_Guia_Progreso.md) distingue las pruebas del desarrollador de las verificaciones directas de Codex.

Quedan pendientes HTTPS con certificados confiables y no confiables, su distribución y renovación, la invalidación de sesión al cambiar de servidor, el descubrimiento LAN, las pruebas entre computadores, la reconciliación del historial de EF Core y la autenticación real.

## Verificación manual

- Probar HTTPS con un certificado y un nombre autorizados. Repetir con un certificado no confiable y comprobar el estado de identidad. Mantener intacta la validación de Windows.
- Verificar los dos endpoints con PostgreSQL disponible, después con una API iniciada sin conexión de base configurada y finalmente con el puerto inaccesible.
- Guardar y reabrir con un nombre LAN. Cambiar al destino de prueba permitido y comprobar que la barra superior muestra el resultado nuevo. Restablecer el destino habitual desde el diálogo.
- En Release comprobar que el selector solo ofrece HTTPS y que la previsualización del shell sigue deshabilitada.
