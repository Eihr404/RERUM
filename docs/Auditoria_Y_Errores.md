# Auditoría y manejo uniforme de errores

**Paso 1.5 · Bloque A.3**

## Escritura y protección

`InterceptorAuditoria` reutiliza `ContextoAuditoria` y `IContextoAuditoria`. La API obtiene el actor de la sesión validada mediante `IContextoUsuario`. Las operaciones legítimas sin sesión autenticada llevan actor nulo. Un login fallido registra la cuenta afectada cuando se conoce y conserva actor nulo. Los eventos explícitos de autenticación y sesiones siguen su flujo existente, incluida la persistencia deliberada de intentos fallidos. Cuando ya existe un evento explícito de acceso para esa cuenta, se omite la auditoría automática de cambios meramente técnicos de autenticación. Los cambios administrativos de cuenta y las decisiones de aprobación se siguen auditando mediante el interceptor.

El interceptor conserva los valores permitidos antes y después. Para altas inserta el registro con la clave definitiva de EF Core. Ambos guardados se ejecutan en la misma transacción y, si la unidad de trabajo ya abrió una, se utiliza un punto de guardado para el conjunto. Un contexto que sufrió un fallo debe descartarse antes de reintentar toda la operación. `AUDITORIA` no se audita a sí misma y EF rechaza cambios y bajas de registros auditados.

La lista permitida de `ProteccionAuditoria` restringe campos y tipos al guardar cambios automáticos y al consultar el detalle, incluido el histórico. Se omiten credenciales, hashes, cabeceras, texto libre e información personal ajena a la consulta. El navegador o equipo no se obtiene copiando la cabecera `User-Agent`. El detalle público excluye IP y equipo. Para identificar cuentas se proyectan solamente ID y nombre de usuario, consultados en el directorio vigente. Los intentos sin sesión muestran la cuenta afectada por separado cuando consta en el registro, incluso para filas históricas que la guardaron en el campo de actor. Las filas originales se conservan.

Las reposiciones aprobadas registran `COMPRA_REPOSICION_TALLA` por talla incrementada y añaden el ID numérico del detalle de compra (`idDetalle`) a los datos permitidos. Las altas de compra por talla escriben un evento `ALTA_COMPRA_TALLA` por talla, con la identidad revalidada del actor y el código del producto como ID de entidad. Las cantidades anteriores, adquiridas y posteriores y el ID de talla se conservan en los datos minimizados como enteros no negativos. Los eventos usan la misma transacción que la compra. Se consultan como evidencia de operaciones aplicadas, mientras la gestión de compras pendientes permanece en sus tablas propias.

### Privilegios PostgreSQL de auditoría

El desarrollador comprobó que en la base principal el propietario de auditoría es `postgres`, `r_admin` y `rerum_app` tienen SELECT, INSERT, UPDATE y DELETE, y `r_asistente` carece de permisos. En la base aislada, `rerum_manual_app` solo tiene SELECT e INSERT sobre auditoría. El cambio está preparado en el repositorio y pendiente de aplicación en entornos autorizados.

En instalaciones nuevas, un mantenedor separado debe ser propietario de la base, el esquema y las tablas. El login de la API hereda los permisos ordinarios de `r_admin` sin `SET ROLE` ni administración de esa membresía. `03_roles.sql` aplica la excepción de auditoría después de las concesiones generales. Si un mantenedor recrea esas tablas o reaplica permisos generales, debe ejecutar de nuevo la excepción. Los privilegios predeterminados de otras tablas se conservan.

Para una instalación existente, identifica los propietarios y las membresías y guarda las ACL antes de aplicar cambios. Usa una base expresamente autorizada y el login exacto de ejecución:

```powershell
$baseRerumObjetivo = 'NOMBRE_AUTORIZADO'
$rolRerumEjecucion = 'ROL_DE_EJECUCION'
$rolRerumMantenimiento = 'ROL_DE_MANTENIMIENTO'
psql -X -U $rolRerumMantenimiento -d $baseRerumObjetivo -c '\dp public.auditoria*' -c '\dp public.administracion' -c '\du+'
pg_dump -U $rolRerumMantenimiento -d $baseRerumObjetivo --schema-only --table=public.auditoria --table=public.administracion --file=rerum-acl-previas.sql
psql -X -U $rolRerumMantenimiento -d $baseRerumObjetivo -v ON_ERROR_STOP=1 -v base_objetivo=$baseRerumObjetivo -v rol_ejecucion=$rolRerumEjecucion -f database/06_actualizar_privilegios_auditoria.sql
```

Registra aparte la ACL de la secuencia si el volcado no la incluye. Consulta su nombre con `pg_get_serial_sequence('public.auditoria', 'id_auditoria')`. La actualización es idempotente y transaccional. Retira mutaciones de auditoría a nivel de tabla y columna, y borrado físico y truncado de cuentas para evitar cambios por la FK `ON DELETE SET NULL`. Conserva lectura e inserción en auditoría y el uso de la secuencia de identidad. Las altas auditadas solo insertan el registro con su identificador definitivo.

El núcleo verifica las ACL efectivas del login y de los roles alcanzables por `SET ROLE`, incluidas las concesiones heredadas y de `PUBLIC`. Si encuentra propiedad, capacidad de administrar roles, mutaciones residuales o rutinas `SECURITY DEFINER` accesibles, aborta. El esquema versionado carece de estas rutinas. Revisa aparte cualquier vista actualizable o disparador privilegiado añadido localmente. Una instalación cuyo login sea propietario requiere transferir la propiedad con la autorización correspondiente antes de reintentar.

Un error revierte la transacción completa. Para revertir una actualización ya confirmada, un mantenedor debe preparar una transacción que restaure únicamente los `GRANT` y `REVOKE` afectados, con los otorgantes y opciones registrados. Usa la captura como referencia y vuelve a comprobar las ACL. El volcado de estructura completo no es un script de reversión.

Con el login de ejecución, comprueba lectura, inserción e identidad y verifica que las columnas de mutación devuelvan falso. Repite la comprobación con los roles que pueda asumir:

```sql
SELECT current_user,
       has_table_privilege(current_user, 'public.auditoria', 'SELECT') AS lee,
       has_table_privilege(current_user, 'public.auditoria', 'INSERT') AS inserta,
       has_any_column_privilege(current_user, 'public.auditoria', 'UPDATE') AS actualiza,
       has_table_privilege(current_user, 'public.auditoria', 'DELETE') AS elimina,
       has_table_privilege(current_user, 'public.auditoria', 'TRUNCATE') AS trunca,
       has_table_privilege(current_user, 'public.administracion', 'DELETE') AS borra_cuentas,
       has_sequence_privilege(current_user, pg_get_serial_sequence('public.auditoria', 'id_auditoria'), 'USAGE') AS usa_identidad;
```


## API y cliente

| Método | Ruta | Respuesta |
| --- | --- | --- |
| GET | `/auditoria` | `RespuestaPaginada<AuditoriaDto>` sin instantáneas |
| GET | `/auditoria/{id}` | Detalle con valores anteriores y posteriores minimizados |

El listado admite `desde` y `hasta` inclusivos con fecha y hora ISO 8601, `actor` numérico y el filtro opcional `usuarioActor`. Acción y entidad coinciden exactamente tras quitar espacios de los extremos, sin distinguir mayúsculas. PostgreSQL trata los guiones bajos como literales. La búsqueda por actor excluye intentos sin sesión. Ordena por fecha descendente e ID descendente. La página empieza en 1, devuelve 20 registros por defecto y admite hasta 100 por página. La política exige una sesión de administrador activo. Una cuenta Asistente con la bandera de solo lectura conserva su rol y recibe 403.

Los errores usan JSON `RespuestaError` con `codigo`, `mensaje`, `estado`, `errores` por campo, `traza` y el campo histórico `detalles`. `traza` contiene el identificador de solicitud de ASP.NET Core, compartido con `X-Correlation-ID` y el ámbito `Correlacion` del log JSON. No se reutiliza el valor enviado por el cliente. La tabla existente de auditoría carece de una columna de correlación. Los endpoints de salud conservan su formato, incluso cuando disponibilidad responde 503.

400 indica datos inválidos, 401 sesión ausente o inválida, 403 permiso denegado, 404 recurso ausente, 409 conflicto, 429 límite de solicitudes, 500 fallo interno y 503 dependencia no disponible. Se conservan códigos existentes de autenticación, sesión, solo lectura y aprobaciones. El manejador de excepciones integrado con `UseExceptionHandler` devuelve mensajes seguros. El evento estructurado de fin de solicitud registra método normalizado, estado y correlación, sin cuerpo, cabeceras ni consultas SQL.

En WPF, **Historial y auditoría** usa el shell, el cliente HTTPS común, la configuración vigente y el token en memoria. Los filtros y el detalle son de solo lectura. El modelo cancela las consultas al finalizar la sesión. Solo el 401 invalida la sesión; los errores HTTP, de red, de tiempo de espera y de identidad TLS conservan su tratamiento correspondiente.

Los calendarios muestran fechas `es-EC` y abarcan días completos. La búsqueda transforma la medianoche local inicial y el último instante del día final a UTC. Cualquiera de los extremos puede quedar vacío. Los resultados muestran fecha y hora en la misma zona del cliente. `RERUM_ZONA_HORARIA` permite configurar un identificador reconocido por Windows/.NET. El valor predeterminado es Ecuador continental. El detalle presenta un campo por línea y distingue valores nulos, ausencia de datos e información protegida. Acción y entidad mantienen entrada libre para incluir entidades futuras.

### Recursos visuales para módulos nuevos

Usar `DynamicResource` para `Texto`, `TextoSecundario`, `Superficie`, `Error`, `Seleccion`, `TextoSeleccion` y `Foco`. Las ventanas deben declarar su superficie y texto del tema. `Label` toma el estilo común y los `TextBlock` ordinarios heredan el color del contenedor, incluidos botones y celdas seleccionadas. Utilizar `TextoAuxiliar` para información secundaria y los pinceles de marca únicamente sobre la superficie de marca correspondiente. Los controles de entrada deben partir de `CampoBase` o de sus estilos implícitos. Al agregar un estilo explícito con propiedades adicionales, conservar el estilo base. Los selectores de calendario mantienen la superficie nativa del calendario. Verificar en ambos temas texto, selección, foco, estados deshabilitados y contenido emergente.

## Contratos para Persona B

- Alta, edición y cambios de estado usan `IUnidadDeTrabajo`, actor de `IContextoUsuario` e interceptor de cambios. La lista permitida incluye el estado activo, el rol, solo lectura y la designación presidencial.
- Restablecer contraseña y revocar sesiones deben mantener la operación y la auditoría dentro de la misma transacción. El registro explícito debe describir el resultado mediante valores predefinidos, sin duplicar la instantánea ni incluir contraseñas, hashes o tokens. Coordinar con la revocación condicional de sesiones existente.
- Usar el contrato `RespuestaError` con nombres de campos estables. Conservar 409 para conflictos y 403 para permisos. En WPF usar `ClienteApi` y `ResultadoApi<T>` y remitir el 401 al flujo de sesión vigente.

## Aceptación manual con PostgreSQL aislado

1. Usa el procedimiento de [integración HTTPS](seguridad/integracion-auth-https.md) con `ConnectionStrings__Rerum` configurada exclusivamente hacia `rerum_pruebas_manual`. Inicia la API mediante `dotnet run --project src/Rerum.Server --no-launch-profile -- --urls https://localhost:7246`.
2. En otra consola ejecuta `dotnet run --project src/Rerum.Desktop`. Configura HTTPS hacia `localhost:7246` y entra con la cuenta administrativa sintética.
3. Abre **Historial y auditoría**. Comprueba el orden, busca por fecha, actor, acción y entidad y prueba una segunda página si el volumen lo permite. Selecciona un registro y abre su detalle. Comprueba un caso con valores anteriores y posteriores y un filtro inválido con referencia de correlación. Repite en ambos temas.
4. Verifica con el asistente sintético, incluido solo lectura, que el menú no ofrece auditoría y que la API rechaza la consulta. Invalida una sesión administrativa mediante los mecanismos existentes para comprobar el regreso al login.
5. Con `RERUM_TEST_CONNECTION` expresamente autorizada para el fixture temporal, ejecuta `dotnet test Rerum.sln`. La prueba de privilegios necesita que la conexión de mantenimiento pueda crear los roles efímeros y usar `SET SESSION AUTHORIZATION`. Las aserciones de acceso se ejecutan como el login restringido. Las verificaciones de aceptación visual usan la base manual aislada.
