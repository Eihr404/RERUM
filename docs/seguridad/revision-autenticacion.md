# Revisión de seguridad: autenticación

- **Módulo:** autenticación y sesión única (Pasos 1.3.2–1.3.9).
- **Fecha:** 2026-12-06.
- **Revisor:** Persona B (revisión explícita como Agente de Seguridad).
- **Commit revisado:** `a895b8f` (`docs: registrar paso 1.3.9`).
- **Alcance de la revisión:** implementación de login, validación de sesiones, logout, expiración, revocación, cambio obligatorio de contraseña, auditoría asociada y cliente WPF; pruebas unitarias, HTTP e integración descritas en el Paso 1.3.9. Revisión estática de endpoints, política de contraseña, generación/verificación de tokens, middleware de cambio obligatorio y almacenamiento de sesión del cliente.

## Hallazgos

- **Crítica:** ninguno observado en el alcance revisado.
- **Alta:** ninguno observado en el alcance revisado.
- **Media:** no se ejecutó `FlujoAutenticacionCompletoContraPostgreSqlReal`; las ocho pruebas dependientes de PostgreSQL fueron omitidas al no estar definida `RERUM_TEST_CONNECTION`. Ejecutar esa prueba con una conexión de pruebas expresamente autorizada antes de la aceptación con PostgreSQL real.
- **Baja:** no se hizo una prueba interactiva de login, expiración y cierre en WPF contra una API y PostgreSQL locales. Completarla en la validación de aceptación del flujo de usuario.

## Evidencia estática

- Las operaciones `/auth/logout`, `/auth/change-password` y `/auth/me` requieren autorización; revocar sesiones exige el rol `r_admin`. Login no requiere sesión y normaliza el error de credenciales inválidas.
- Las contraseñas usan PBKDF2-HMAC-SHA256, 600.000 iteraciones, sal aleatoria de 128 bits, comparación de tiempo constante y límites al analizar hashes almacenados.
- El token de sesión es opaco; la persistencia utiliza su hash. El almacén WPF mantiene el token en memoria, sin persistirlo en preferencias locales.
- El cambio obligatorio de contraseña protege rutas autenticadas hasta completarse. Las pruebas HTTP cubren login, cuenta inactiva, bloqueo, sesión única, expiración, logout, revocación por rol, cambio obligatorio y respuestas de credenciales genéricas.
- La evidencia del Paso 1.3.9 registra pruebas de que auditoría no expone contraseñas ni tokens en claro.
- No se modificó ni ejecutó DDL; la base de datos real no se utilizó.

## Pruebas y comandos ejecutados

| Comando | Resultado |
|---|---|
| `dotnet build Rerum.sln` | Correcto: 8 proyectos, 0 advertencias y 0 errores. |
| `dotnet test Rerum.sln` | Correcto: 129 unitarias y 21 de integración; 8 de PostgreSQL omitidas al faltar `RERUM_TEST_CONNECTION`. |
| `dotnet list package --vulnerable --include-transitive` | Sin paquetes vulnerables reportados en los orígenes consultados. |
| `dotnet format Rerum.sln --verify-no-changes` | Correcto, sin cambios de formato. |

Los primeros intentos dentro del sandbox no pudieron completar restore/BuildHost por restricciones de acceso a named pipes. La compilación, las pruebas y el formato se repitieron fuera del sandbox y finalizaron correctamente.

## Resultado

**APROBADO CON OBSERVACIONES**. La prueba PostgreSQL real y la validación interactiva WPF quedan para la aceptación correspondiente. No se observaron hallazgos críticos o altos que bloqueen la integración en el alcance estático revisado.
