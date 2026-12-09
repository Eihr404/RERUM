# Instalación y recuperación del servidor RERUM

Guía técnica para la persona desarrolladora. La instalación usa Windows, PostgreSQL y la API ASP.NET Core. El cliente WPF se publica por separado y conserva la URL HTTPS configurada; consulte la guía de instalación que entregue Persona A.

## Qué llevar al conjunto residencial

Prepare una USB con una publicación autocontenida de servidor, los scripts SQL versionados, el instalador de PostgreSQL 17 x64 aprobado para la institución, herramientas cliente PostgreSQL de la misma versión mayor, el certificado TLS emitido para el nombre DNS del servidor y su cadena de confianza para los equipos cliente, y el paquete del cliente que entregue Persona A. No copie `appsettings.Development.json`, User Secrets, contraseñas, hashes ni volcados de datos a GitHub.

GitHub sirve como origen del código y del paquete de publicación, pero la instalación del sitio no debe depender de que haya Internet. La USB permite instalar servidor y cliente sin conexión y conservar los instaladores aprobados. Mantenga una segunda copia cifrada del respaldo fuera del servidor.

## Preparar el paquete en desarrollo

Desde la raíz del repositorio, con .NET SDK 10.0.400:

```powershell
.\scripts\Publicar-Servidor.ps1
```

La publicación autocontenida queda en `artifacts/servidor`. Copie esa carpeta a la USB. La publicación no lleva PostgreSQL, datos, certificado ni credenciales.

## Preparar PostgreSQL en el servidor

1. Instale PostgreSQL 17 x64 y conserve usuario/clave de administración en el almacén seguro de la institución. Abra el puerto de PostgreSQL solo para localhost si la API comparte equipo; los clientes WPF se conectan a la API y nunca directamente a PostgreSQL.
2. Cree una base vacía llamada `Rerum`. Verifique antes el nombre y que no contenga datos que se deban conservar.
3. Conéctese como administrador a `Rerum` y ejecute `database/01_schema.sql` y `database/02_seed.sql`. `01_schema.sql` elimina las tablas que ya existan; úselo únicamente sobre una base nueva desechable o vacía.
4. Cree el rol operativo exclusivo antes de aplicar permisos: en `psql` ejecute `CREATE ROLE rerum_app LOGIN;` y luego `\password rerum_app` para fijar su clave interactivamente. Sin salir de `psql`, aplique `database/03_roles.sql` con `-v rol_ejecucion=rerum_app` o, si ejecuta el archivo desde PowerShell, use `psql ... -v rol_ejecucion=rerum_app -f database/03_roles.sql`. No dé `CREATEDB` a la cuenta normal de la API.
5. Ejecute `database/04_productos.sql`. No ejecute `05_usuarios.sql` con cuentas reales: esas cuentas son temporales de desarrollo.
6. Para restauración temporal de comprobación, configure otra cadena `RerumMantenimiento` en el instalador, conectada a una base de mantenimiento y con `CREATEDB`. No use esa cuenta como cuenta de operación.
7. Confirme que hay 369 productos y 21 combinaciones de área/prefijo. La base instalada por SQL no se modifica ni se migra durante la instalación.

### Designación presidencial inicial

El script histórico `database/05_usuarios.sql` crea cuentas genéricas de desarrollo y no se ejecuta con cuentas institucionales. Después de aprovisionar de forma autorizada las cuentas administradoras reales, designe una única cuenta activa mediante `scripts/f2-manual/Designar-PresidenteInicial.sql`, ejecutado manualmente por el responsable autorizado contra la base identificada. El script solicita el nombre exacto de la base, el ID del actor y el ID destinatario; valida ambas cuentas, serializa inicializaciones concurrentes y audita el cambio dentro de la transacción. No lo ejecute desde el instalador ni desde la API. Si no hay presidente activo en una base existente, el mismo procedimiento sirve como recuperación. Sin presidente, las operaciones ordinarias de usuarios siguen disponibles, pero no la hora límite ni otras facultades presidenciales.

Ejemplo de consulta de comprobación, conectado a `Rerum`:

```sql
SELECT count(*) AS productos FROM producto;
SELECT count(*) AS areas_prefijos FROM categoria_area;
SELECT clave, valor FROM configuracion WHERE clave = 'HORA_LIMITE_PRESTAMO';
```

El resultado esperado es 369 productos, 21 áreas/prefijos y hora límite `17:30`.

El presidente activo es quien administra cuentas `r_admin` y cambios de rol. Los administradores ordinarios administran cuentas asistentes. Si no hay presidente activo, un administrador puede continuar el aprovisionamiento de asistentes; no puede crear administradores, cambiar roles, restablecer cuentas administrativas ni cambiar la hora límite. La designación inicial o recuperación se ejecuta únicamente con el script manual anterior. El cambio de rol desde la API requiere agregar `UPDATE (rol_db)` a la lista columnar de `administracion` en el script de privilegios y mantener revocado `UPDATE` de tabla. No aplicar esta modificación sobre una instalación existente sin aprobación explícita.

## Certificado y conexión de clientes

Antes de instalar, resuelva con A o con quien administra la red el nombre DNS fijo del servidor, la emisión del certificado TLS y la instalación de la CA raíz confiable en cada cliente. El certificado debe incluir ese nombre DNS en SAN y su clave privada debe estar protegida. No use certificado de localhost, no desactive la validación TLS y no distribuya contraseñas por chat o correo. El descubrimiento LAN y la recuperación automática por cambio de IP aún están pendientes.

El puerto HTTPS predeterminado es `7250`. Configure el nombre DNS en los clientes y permita TCP 7250 en el perfil privado/dominio de Windows. No exponga PostgreSQL a la LAN.

## Instalar la API

Abra PowerShell como administrador en el servidor. La tarea programada ejecuta la API al iniciar Windows como `LocalSystem`; no es un servicio Windows nativo. El instalador guarda `appsettings.Production.json` y la clave privada del certificado en `C:\Rerum\Servidor` y restringe archivos del servidor, imágenes y respaldos a SYSTEM y Administradores mediante ACL. La contraseña de la base se solicita durante la instalación y no se muestra en la terminal.

```powershell
Set-ExecutionPolicy -Scope Process Bypass
.\scripts\Instalar-Servidor.ps1 -Paquete 'E:\RERUM\servidor' `
  -RaizDocumentos '\\RERUM-SRV\RERUM\Documentos' `
  -NombreDnsServidor 'RERUM-SRV'
```

Use la ruta donde copió realmente `scripts/Instalar-Servidor.ps1`; el paquete indicado es la carpeta publicada. El script pide las cadenas de conexión, la ruta PFX y la contraseña de ese PFX; comprueba vigencia, clave privada, cadena confiable y que el DNS indicado aparezca en SAN. Valida `pg_dump`/`pg_restore`, crea las carpetas de almacenamiento, abre el firewall para HTTPS y registra la tarea de inicio. Revise que el servicio PostgreSQL esté iniciado antes de la API. La cuenta `LocalSystem` accede a una carpeta UNC como la cuenta de equipo del servidor; otorgue a `DOMINIO\RERUM-SRV$` el permiso necesario o use un recurso local compartido con permisos explícitos.

Verifique en el servidor y desde un cliente:

```powershell
Invoke-WebRequest 'https://NOMBRE-DNS-DEL-SERVIDOR:7250/health'
Invoke-WebRequest 'https://NOMBRE-DNS-DEL-SERVIDOR:7250/health/ready'
```

Ambas respuestas deben ser HTTP 200 y la segunda debe mostrar `postgresql: Healthy`. Luego valide el inicio de sesión y cambie la contraseña temporal. Si la confianza TLS no está configurada correctamente, detenga la puesta en marcha y corrija el certificado/CA; no acepte la excepción en el cliente.

## Actualizar o retirar

No reemplace la configuración de producción con archivos de desarrollo. Para una actualización, respalde primero, pare la tarea `RERUM API`, archive la carpeta de instalación y copie la nueva publicación conservando fuera de ella el archivo de configuración y el certificado. Vuelva a iniciar la tarea y compruebe salud y login. Antes de automatizar actualizaciones con conservación de configuración, falta validar el procedimiento en una copia del servidor.

Para retirar temporalmente la API:

```powershell
Unregister-ScheduledTask -TaskName 'RERUM API' -Confirm:$false
Remove-NetFirewallRule -DisplayName 'RERUM API HTTPS'
```

Esto no elimina PostgreSQL ni `C:\Rerum`; preserve configuración, certificado, datos, documentos y respaldos hasta verificar otra copia.

## Recuperación

1. Detenga la API antes de recuperar archivos. Conserve los discos originales y copie los respaldos disponibles a un medio separado.
2. Si la base original responde, use la función de respaldo de la API para generar y verificar un dump. El endpoint de restauración vigente sigue bloqueado; no lo sustituya por comandos de restauración sobre producción.
3. Pruebe el dump mediante `POST /respaldos/{id}/restaurar-prueba` con una cuenta Administradora y la cuenta separada `RerumMantenimiento`. El servidor crea y elimina una base temporal. Compruebe las tablas restauradas y los conteos clave. Esa prueba no cambia la base vigente.
4. Para falla de disco o traslado a otro servidor, instale PostgreSQL y RERUM en una base nueva aislada, restaure allí el dump con el DBA y verifique conteos y funciones antes de cambiar DNS/configuración de clientes. La sustitución/cambio de nombre de la base vigente y la restauración directa requieren procedimiento de mantenimiento y aprobación compartida, ventana sin usuarios, respaldo previo y validación de A/B; aún no se automatizan.
5. Restaure también las imágenes, la carpeta UNC de documentos, los respaldos, la configuración privada y el certificado/cadena confiable. Confirme permisos de la cuenta de ejecución y pruebe HTTPS desde un cliente antes de reabrir el sistema.
6. Después del cambio de equipo o IP, actualice DNS y la conexión guardada del cliente. Antes de enviar credenciales, cada equipo debe comprobar la identidad TLS del servidor.

## Pendiente de cierre de despliegue

La instalación local de desarrollo del instalador no sustituye una prueba LAN del conjunto. Faltan comprobar en sitio: certificado/CA y DNS, permisos de la carpeta UNC desde LocalSystem, reglas reales del firewall, reinicio automático de API y PostgreSQL, conexión simultánea de dos clientes, respaldo externo, recuperación a otro equipo y publicación del cliente WPF de A. El descubrimiento y la recuperación sin IP fija siguen pendientes del proyecto.

### F.4 — Procedimiento para pérdida del servidor

Preservar la copia original en un medio protegido y elegir un ZIP con manifiesto e integridad verificados. Preparar el destino nuevo, recuperar PostgreSQL, imágenes y documentos en raíces separadas, reprovisionar permisos granulares, credenciales y TLS y verificar inventario, operaciones y archivos desde un cliente autenticado. Cambiar DNS o la conexión guardada solo tras autorización y comprobación de identidad del servidor. Los paneles de recuperación y las pruebas auditan un ensayo aislado y no habilitan sustitución operativa. Para configurar el ensayo, consultar la [guía F.4](Aceptacion_F4_Respaldos_Y_Recuperacion.md#ensayo-aislado-y-recuperación), que precisa el control aislado y deja sin efecto el uso de una conexión de mantenimiento genérica para esta prueba.
