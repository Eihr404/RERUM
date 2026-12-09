# RERUM — Seguridad, codificación y estandarización

**Proyecto:** RERUM — Sistema de inventario del Conjunto Habitacional Dos Hemisferios  
**Documento:** Seguridad, codificación y estandarización  
**Versión:** 1.0 — borrador para revisión  
**Fecha:** 2026-12-04  
**Alcance:** reglas de seguridad, agente de seguridad, codificaciones y convenciones documentales.

> Este documento es obligatorio para quien desarrolla y revisa RERUM. Ningún módulo se considera terminado si no cumple la lista de verificación de la sección 15. Las decisiones marcadas **POR CONFIRMAR** no deben implementarse por suposición.

---

## 1. Principios

1. **Mínimo privilegio:** cada usuario, rol de base de datos y proceso tiene solo los permisos necesarios.
2. **Defensa en profundidad:** la API valida permisos; la base de datos también limita operaciones.
3. **El servidor manda:** el cliente WPF nunca es la única barrera de seguridad.
4. **Trazabilidad:** toda operación sensible queda en auditoría.
5. **Sin secretos en el repositorio:** contraseñas, tokens y cadenas de conexión van fuera del código.
6. **Entrada no confiable:** todo dato del usuario, archivo o escáner se valida.
7. **Fallo seguro:** ante un error, se deniega la operación; no se concede acceso.
8. **Sin datos de demostración en producción:** ni usuarios, ni contraseñas, ni textos de ejemplo.

---

## 2. Roles y control de acceso

### 2.1 Roles de aplicación

| Rol | Descripción | Restricciones |
|---|---|---|
| `r_admin` | Administrador. | Todo, incluidas aprobaciones, usuarios, respaldos e importación. Una sola cuenta puede marcarse `ES_PRESIDENTE` para cambiar la hora límite de préstamo. |
| `r_asistente` | Operación habitual. | Sin usuarios, sin bajas, sin creación de productos, sin categorías/áreas, sin proveedores, **sin compras**, sin respaldos, sin importación, sin auditoría. Puede reponer stock de productos existentes y registrar préstamos/movimientos, siempre pendientes de aprobación. Puede tener `SOLO_LECTURA=TRUE`. |

Además de los dos roles, existen dos banderas de **aplicación** (no son roles de base de datos):

- `ES_PRESIDENTE`: solo esta cuenta de Administrador cambia `HORA_LIMITE_PRESTAMO`. Debe existir exactamente una.
- `SOLO_LECTURA`: cuando está activa, la API rechaza toda escritura de esa cuenta y la interfaz oculta los botones de acción. Se usa para el “solo ver” del Alcance sin crear un tercer rol.

### 2.2 Roles de PostgreSQL

La base define roles de grupo **sin permiso de login**:

```sql
CREATE ROLE r_admin;
CREATE ROLE r_asistente;

GRANT ALL PRIVILEGES ON TABLE
    usuario, producto, categoria_area, proveedor,
    compra, detalle_compra, movimiento, prestamo, baja
TO r_admin;

GRANT ALL PRIVILEGES ON ALL SEQUENCES IN SCHEMA public TO r_admin;

GRANT SELECT, INSERT, UPDATE ON TABLE
    producto, categoria_area, proveedor,
    compra, detalle_compra, movimiento, prestamo, baja
TO r_asistente;
```

Reglas adicionales:

- `r_asistente` **no** recibe `DELETE` ni acceso de escritura a `ADMINISTRACION`.
- La API se conecta con un rol de login dedicado (`rerum_app`), no con un superusuario.
- Los roles de grupo se asignan según la operación; no se comparten contraseñas.
- El script de roles no contiene contraseñas reales.
- No se crea un tercer rol de base de datos. El “solo ver” se implementa con la bandera de aplicación `SOLO_LECTURA`, validada en la API.

La autoridad sobre cuentas distingue al presidente del administrador ordinario aunque ambos usan `r_admin`. El presidente activo es el único que crea/edita otras cuentas administrativas, cambia roles, cambia su estado o restablece sus contraseñas. Un administrador ordinario administra asistentes y solo edita su propio nombre, teléfono y cargo. Se bloquea la edición de una cuenta presidencial por cualquier CRUD, el cambio de rol propio y cualquier cambio de estado/permisos de la cuenta propia. La falta de presidente no bloquea la administración de asistentes.

### 2.3 Verificación obligatoria en el servidor

Cada endpoint debe validar:

1. Sesión activa y vigente.
2. Rol permitido para la acción.
3. Propiedad o alcance del recurso (evitar acceso a registros de otro usuario por cambio de identificador).
4. Estado del registro (activo, disponible, no dado de baja).
5. Regla de negocio (stock, préstamo, aprobación, plazo).

Ocultar un botón en WPF **no** es control de acceso.

---

## 3. Autenticación y sesión

### 3.1 Inicio de sesión

- Usuario y contraseña.
- Comparación de hash en el servidor.
- Mensaje de error genérico: no revelar si el usuario existe.
- Límite de intentos fallidos y bloqueo temporal.
- Registro de login exitoso y fallido en auditoría.
- Cambio obligatorio de contraseña temporal en el primer ingreso.

### 3.2 Sesión única

- Una sola sesión activa por usuario (RF-01.1).
- Token aleatorio de al menos 256 bits.
- Se guarda **solo el hash** del token en `SESION_USUARIO`.
- El token viaja en la cabecera `Authorization`.
- Expiración absoluta y por inactividad. El sondeo de `GET /auth/me` valida la sesión sin renovar la última actividad. Las operaciones autenticadas que registran actividad solo actualizan sesiones aún vigentes.
- Logout invalida el token.
- El Administrador puede revocar una sesión.
- Si se intenta un segundo inicio, se rechaza y se informa; no se cierra la sesión existente sin intervención.

### 3.3 Contraseñas

- Nunca en texto plano, ni en logs, ni en el repositorio.
- Hash con **Argon2id** (preferido): memoria 19 MiB, iteraciones 2, paralelismo 1, sal aleatoria por usuario.
- Alternativa aceptable si Argon2id no está disponible: **PBKDF2-HMAC-SHA256** con 600.000 iteraciones y sal de 128 bits.
- Rehash automático al iniciar sesión si cambian los parámetros.
- Longitud mínima: 12 caracteres.
- No exigir composición artificial; sí bloquear contraseñas comunes y reutilizadas.
- No enviar la contraseña por correo ni mostrarla en pantalla después de crearla.

### 3.4 Token de sesión

- No se guarda en `localStorage` ni en archivos de texto.
- En WPF se mantiene en memoria durante la sesión.
- Se elimina al cerrar sesión o al cerrar la aplicación.
- El nombre del último usuario puede recordarse localmente; la contraseña **no**.

---

## 4. Aprobaciones

- Toda operación creada por `r_asistente` nace en estado `PENDIENTE`.
- Solo un `r_admin` puede aprobar o rechazar.
- Una operación rechazada no modifica stock ni disponibilidad.
- Una operación aprobada se aplica en una transacción.
- Se guardan: solicitante, aprobador, fechas, estado y motivo de rechazo.
- El asistente no puede aprobar sus propias operaciones ni cambiar el aprobador.
- La aprobación se audita.

---

## 5. Auditoría

El login de la API dispone de lectura e inserción en auditoría y uso de su secuencia de identidad. El propietario y el rol de mantenimiento se mantienen separados. La instalación aplica las restricciones mediante `database/03_roles.sql`. Para bases existentes, consulta el [procedimiento transaccional de actualización y reversión](Auditoria_Y_Errores.md#privilegios-postgresql-de-auditoría).

Se registra como mínimo:

| Campo | Contenido |
|---|---|
| Usuario | Quién ejecuta o solicita. |
| Acción | Crear, editar, aprobar, rechazar, eliminar, login, logout, restaurar. |
| Entidad | Tabla o módulo. |
| Identificador | Clave del registro afectado. |
| Datos antes | JSON con el estado anterior. |
| Datos después | JSON con el estado nuevo. |
| Fecha y hora | `TIMESTAMPTZ`. |
| Equipo / IP | Origen de la solicitud. |

Reglas:

- La auditoría es de solo inserción para la aplicación.
- No se registran contraseñas, tokens ni datos sensibles completos.
- No se permite borrar auditoría desde la aplicación.
- El Asistente no puede consultar la auditoría.
- La consulta de auditoría tiene filtros por usuario, acción, entidad y fecha.

---

## 6. Validación de entrada e inyección

- Usar EF Core con parámetros; **no** concatenar SQL.
- Si se usa SQL manual, usar parámetros y nunca interpolar entrada.
- Validar tipos, longitudes, rangos y formatos en el servidor.
- Validar códigos de barras con expresión `^[A-Z0-9-]{3,50}$`.
- Normalizar espacios y mayúsculas según la regla del código.
- Rechazar campos obligatorios vacíos.
- Limitar el tamaño de los textos largos.
- No confiar en validaciones del cliente.
- Escapar o serializar correctamente al generar Excel/CSV.
- Evitar mass assignment: DTOs explícitos, no entidades directas del cliente.

---

## 7. Archivos, imágenes y documentos por ruta

### 7.1 Imágenes de producto

Son el único archivo que se **sube** al servidor:

- Guardar fuera de la carpeta pública del servidor.
- Nombre generado por el servidor (UUID), no el nombre original.
- Guardar el nombre original solo como metadato.
- Validar extensión **y** contenido real (magic bytes).
- Permitidos: PNG, JPG/JPEG, WEBP.
- Tamaño máximo configurable; rechazar archivos mayores.
- No ejecutar ni interpretar el archivo subido.
- Servir con autenticación y autorización, no por URL pública.
- Redimensionado opcional para no guardar fotos gigantes.

### 7.2 Documentos de movimientos y préstamos (solo ruta)

La administración decidió **no subir ni copiar** estos archivos: solo se guarda una ruta a una carpeta compartida.

- La raíz se configura con una ruta **UNC** (por ejemplo `\\SERVIDOR\RERUM\Documentos`), nunca una letra de unidad (`Z:`).
- En la base se guarda una **ruta relativa**; la app la resuelve contra la raíz configurada.
- Antes de abrir, verificar que el archivo exista. Si no existe, mostrar “Archivo no encontrado”, marcar `ESTADO_ARCHIVO='NO_ENCONTRADO'` y ofrecer actualizar la ruta.
- Si el archivo se mueve o se elimina, **no se borra el registro**; se conserva el historial de la operación.
- Validar que la ruta resuelta esté dentro de la raíz configurada. Rechazar `..`, rutas absolutas arbitrarias, URLs y rutas de red distintas.
- Solo abrir extensiones seguras: PDF, PNG, JPG/JPEG, WEBP, DOC/DOCX, XLS/XLSX. No abrir ejecutables, scripts, accesos directos (`.lnk`) ni archivos comprimidos.
- Las acciones “Abrir archivo” y “Mostrar en carpeta” usan APIs del sistema con la ruta validada; no se ejecuta el archivo como programa.
- Si la carpeta compartida no está disponible, informar y no bloquear el resto del sistema.
- Registrar quién registra o cambia la ruta y cuándo.

---

## 8. Red y transporte

Persona A y Persona B comparten el diseño y la validación de HTTPS. A integra el cliente HTTP y el descubrimiento pendiente. B integra la autenticación y el despliegue del servidor. Antes de integrar estos cambios, acuerdan el establecimiento de confianza, la comprobación de identidad antes de enviar credenciales y su recuperación tras cambiar la IP o el equipo. Ambos verifican los escenarios LAN y la configuración manual alternativa.

- La API escucha solo en la interfaz de la red local, no en Internet.
- Firewall del servidor: abrir únicamente el puerto de la API y PostgreSQL solo para administración.
- Preferir **HTTPS** con certificado local emitido por la organización.
- Si se usa HTTP en la LAN, documentar el riesgo y restringir la red.
- No exponer PostgreSQL a Internet.
- No usar servicios en la nube, CDN ni autenticación externa.
- Deshabilitar directorios y listados innecesarios.
- Configurar límites de tamaño de solicitud y tiempo de espera.

---

## 9. Secretos y configuración

- La cadena de conexión y las claves van en variables de entorno o user secrets.
- `appsettings.json` no contiene contraseñas reales.
- No subir archivos `.env`, `.pfx`, `.pem` ni respaldos al repositorio.
- Rotar las contraseñas de demostración que aparecen en documentos antiguos.
- No reutilizar la contraseña de PostgreSQL en la aplicación.
- El usuario de la base de la aplicación no es superusuario.
- Los respaldos y archivos tienen permisos restringidos a la cuenta del servicio.
- Revisar el historial de Git antes de publicar por si hubo secretos.

---

## 10. Respaldos y restauración

- Respaldo con `pg_dump` en formato custom.
- Nombre con fecha y hora al final: `respaldo<NNN>-DD-MM-YYYY-HH-MM.dump` (por ejemplo `respaldo001-04-12-2026-22-15.dump`).
- En Windows no se puede usar `:` en el nombre; la hora se escribe con guion (`22-15`). “Aumentar hora” es solo el nombre, no la programación.
- Carpeta separada del disco de datos si es posible.
- Verificar el respaldo con `pg_restore --list`.
- Probar la restauración en una base de prueba.
- Documentar el procedimiento manual.
- Restringir el acceso a los archivos de respaldo.
- Definir retención y limpieza; no borrar el último respaldo válido.
- Cifrar el respaldo si se almacena fuera del servidor.
- Registrar cada respaldo y su verificación.

---

## 11. Registro y manejo de errores

- Logging estructurado con identificador de correlación.
- No devolver stack traces al cliente.
- Mensaje uniforme: `{ codigo, mensaje, detalles }`.
- No registrar contraseñas, tokens, cuerpos completos sensibles ni datos personales innecesarios.
- Registrar intentos de acceso denegado.
- Nivel de detalle distinto en desarrollo y producción.

---

## 12. Dependencias y cadena de suministro

- Usar paquetes NuGet mantenidos y con licencia compatible.
- Fijar versiones y revisar actualizaciones.
- Ejecutar `dotnet list package --vulnerable` antes de cada entrega.
- No agregar paquetes sin justificar su necesidad.
- Revisar licencias (por ejemplo, Nasalization no se empaqueta sin permiso).
- Generar compilaciones reproducibles cuando sea posible.

---

## 13. Agente de seguridad

### 13.1 Definición

El **Agente de Seguridad** es un rol de revisión obligatorio antes de integrar cada módulo. Puede ser desempeñado por el desarrollador mediante una revisión explícita o un agente automatizado de revisión, pero siempre debe producir evidencia escrita. No reemplaza las pruebas funcionales ni la aprobación de la administración.

### 13.2 Responsabilidades

1. Revisar cada historia o módulo contra la lista de la sección 15.
2. Verificar que cada endpoint tenga autenticación, autorización y validación.
3. Buscar accesos directos por identificador (IDOR), inyección, mass assignment y fuga de datos.
4. Revisar el manejo de archivos y rutas.
5. Revisar secretos y configuración.
6. Revisar que las operaciones sensibles generen auditoría.
7. Revisar que el Asistente no pueda aprobar, borrar ni crear productos.
8. Revisar dependencias vulnerables.
9. Registrar hallazgos con severidad: **Crítica**, **Alta**, **Media**, **Baja**.
10. Bloquear el merge si hay hallazgos críticos o altos sin resolver.

### 13.3 Evidencia

Cada revisión genera `docs/seguridad/revision-<modulo>.md` con:

```text
Módulo:
Fecha:
Revisor:
Commit revisado:
Alcance de la revisión:
Hallazgos (severidad, descripción, evidencia, recomendación):
Pruebas ejecutadas:
Resultado: APROBADO / APROBADO CON OBSERVACIONES / BLOQUEADO
```

### 13.4 Comandos mínimos

```powershell
dotnet build Rerum.sln
dotnet test Rerum.sln
dotnet list package --vulnerable --include-transitive
dotnet format Rerum.sln --verify-no-changes
```

Si el equipo incorpora análisis adicional (por ejemplo, escaneo de secretos), se documenta el comando y se ejecuta en la misma revisión.

### 13.5 Regla de bloqueo

- **Crítica o Alta:** no se integra.
- **Media:** se corrige antes de la entrega del módulo o se acepta con justificación escrita.
- **Baja:** se registra y se atiende en el siguiente ciclo.

---

## 14. Codificación

### 14.1 Texto y archivos fuente

| Tipo | Codificación | Nota |
|---|---|---|
| `.cs`, `.xaml`, `.csproj`, `.sln` | UTF-8 sin BOM | Compatible con .NET y Visual Studio. |
| `.json`, `.md`, `.txt` | UTF-8 sin BOM | Documentación y configuración. |
| `.sql` | UTF-8 sin BOM | Ejecutar con `client_encoding = 'UTF8'`. |
| `.ps1` | UTF-8 con BOM | Compatibilidad con Windows PowerShell 5.1. |
| `.csv` para Excel | UTF-8 con BOM | Evita que Excel dañe acentos. |
| `.xlsx` | Formato Open XML | No convertir a CSV para la importación. |

Reglas:

- No usar ANSI/Windows-1252 en archivos nuevos.
- No mezclar codificaciones en un mismo archivo.
- Verificar acentos y `ñ` después de cada importación o exportación.
- En PostgreSQL: `ENCODING 'UTF8'` y `client_encoding = 'UTF8'`.
- En la API: respuestas JSON en UTF-8.

### 14.2 Saltos de línea

`.gitattributes` debe normalizar:

```gitattributes
* text=auto
*.cs text eol=crlf
*.xaml text eol=crlf
*.sln text eol=crlf
*.csproj text eol=crlf
*.ps1 text eol=crlf
*.sql text eol=lf
*.sh text eol=lf
```

- El repositorio guarda una forma normalizada.
- Windows obtiene CRLF en los archivos de Visual Studio.
- Los scripts de shell usan LF.

### 14.3 Identificadores

- Tablas y columnas: `MAYUSCULAS_CON_GUION_BAJO`.
- Clases y propiedades C#: `PascalCase`.
- Variables y parámetros: `camelCase`.
- Sin acentos, `ñ`, espacios ni caracteres especiales en identificadores.
- Los textos visibles sí llevan acentos y `ñ`.

### 14.4 Fechas y horas

- Fechas con hora: `TIMESTAMPTZ` en base y `DateTimeOffset` en C#.
- Fechas sin hora: `DATE` y `DateOnly`.
- Zona de presentación: `America/Guayaquil`.
- Formato de intercambio: ISO 8601 (`2026-12-04T17:30:00-05:00`).
- No usar formatos ambiguos como `04/12/2026` en la API.
- La hora límite de préstamo es **17:30** por defecto, salvo que se registre otra fecha/hora. Se lee de `CONFIGURACION.HORA_LIMITE_PRESTAMO`; solo `ES_PRESIDENTE` la cambia.

### 14.5 JSON y enums

- JSON en UTF-8.
- Enums como texto, no como números.
- Nombres de propiedades en `camelCase`.
- Fechas en ISO 8601.
- Errores con el envoltorio uniforme.

### 14.6 Códigos de barras

| Tema | Regla |
|---|---|
| Código canónico | Columna F del Excel; se conserva sin cambios. |
| Nuevas etiquetas | Code 128. |
| Etiquetas históricas | Code 39 aceptado como referencia. |
| Contenido | El código interno, sin `*` ni espacios. |
| Caracteres | `A-Z`, `0-9` y `-`; validar antes de imprimir. |
| Dígito verificador | Code 128 lo incluye; no se agrega a mano. |
| Segundo código | Código de proveedor en `PRODU_COD_PROV`. |
| Escáner | USB HID con sufijo Enter; validar en el servidor. |
| Impresión | Tamaño y resolución definidos con la administración; probar legibilidad. |

### 14.7 Importación de Excel

- Leer con una librería Open XML (por ejemplo, ClosedXML, licencia MIT).
- No depender de la fórmula de la columna H.
- Leer valores, no fórmulas calculadas.
- Validar encabezados y filas.
- Conservar acentos y caracteres especiales.
- Rechazar filas con código vacío, duplicado o con formato inválido.
- No modificar el archivo original.

### 14.8 Nombres de archivo

- ASCII, sin acentos ni `ñ`.
- Sin espacios; usar guion bajo o guion.
- Patrón: `modulo_descripcion_version.ext`.
- Ejemplos: `prestamos_acta_2026-12-04.pdf`, `respaldo001-04-12-2026-22-15.dump`.
- En documentos por ruta, el archivo conserva su nombre real en la carpeta compartida; la base guarda el nombre visible y la ruta relativa.

---

## 15. Lista de verificación de seguridad

### 15.1 Por endpoint

- [ ] Requiere sesión válida.
- [ ] Valida el rol.
- [ ] Valida la propiedad o alcance del recurso.
- [ ] Valida la entrada y los rangos.
- [ ] No filtra datos de otros usuarios.
- [ ] No permite mass assignment.
- [ ] Devuelve errores sin stack trace.
- [ ] Registra auditoría si la operación es sensible.
- [ ] Respeta la aprobación cuando corresponde.
- [ ] No permite saltarse reglas de stock, préstamo o baja.

### 15.2 Por módulo

- [ ] Pruebas de permisos con Administrador y Asistente.
- [ ] Pruebas de segunda sesión.
- [ ] Pruebas de concurrencia.
- [ ] Pruebas de importación/archivos si aplica.
- [ ] Revisión del Agente de Seguridad.
- [ ] Sin secretos en el código.
- [ ] Dependencias sin vulnerabilidades críticas.
- [ ] Documentación actualizada.

### 15.3 Antes de la entrega

- [ ] Contraseñas de demostración eliminadas o rotadas.
- [ ] Usuarios reales cargados y probados.
- [ ] Respaldos generados y restauración verificada.
- [ ] Roles de base revisados.
- [ ] Firewall y red revisados.
- [ ] Manual de respaldo y restauración entregado.
- [ ] Acta de aceptación firmada.

---

## 16. Estandarización de documentos

### 16.1 Nombres y estructura

- Formato Markdown.
- Nombre: `NN_Titulo_Con_Guiones.md`.
- Encabezado obligatorio: proyecto, documento, versión, fecha y alcance.
- Idioma: español.
- Secciones numeradas.
- Tablas para decisiones, riesgos y criterios.
- Referencias a las fuentes al final.

### 16.2 Reglas de contenido

- No inventar datos, credenciales ni cifras.
- Lo no confirmado se marca **POR CONFIRMAR**.
- Las decisiones deben indicar su fuente.
- No incluir contraseñas reales ni datos personales innecesarios.
- No incluir textos de demostración en capturas o ejemplos.
- Mantener coherencia entre documentos: si cambia una regla, se actualizan todos.
- Cada documento tiene historial de cambios.

### 16.3 Historial de cambios

| Versión | Fecha | Cambio |
|---|---|---|
| 1.0 | 2026-12-04 | Borrador inicial de seguridad, codificación y estandarización. |

### 16.4 Documentos del proyecto

| Documento | Contenido |
|---|---|
| `01_Contexto_Y_Arquitectura.md` | Contexto, alcance, arquitectura, modelo de datos y división de trabajo. |
| `02_Plan_Implementacion.md` | Fases, pasos, pruebas y commits. |
| `03_Guia_Progreso.md` | Bitácora y estado real del avance. |
| `04_Guia_Desarrollo.md` | Instalación, ejecución y convenciones. |
| `05_Seguridad_Y_Codificacion.md` | Este documento. |

---

## 17. Respuesta ante incidentes

1. Contener: revocar sesiones y detener el servicio si es necesario.
2. Preservar evidencia: no borrar logs ni auditoría.
3. Evaluar alcance: qué datos o equipos fueron afectados.
4. Restaurar desde un respaldo verificado si corresponde.
5. Rotar contraseñas y tokens comprometidos.
6. Documentar el incidente y las acciones.
7. Informar a la administración.
8. Corregir la causa y agregar una prueba.

---

## 18. Decisiones pendientes de seguridad

Confirmar el transporte de la LAN antes del despliegue con cuentas reales. El control de vida HTTP local acredita que el proceso responde. Registrar en la guía de progreso la decisión y las comprobaciones de certificado y cliente.

| Tema | Estado | Qué falta |
|---|---|---|
| Documentos en movimientos y préstamos | Resuelto: solo rutas | Usar ruta UNC, verificar existencia y permitir actualizar la ruta. |
| Cifrado de respaldos | POR CONFIRMAR | Si se almacenan fuera del servidor. |
| HTTPS en la LAN | POR CONFIRMAR | Certificado local y configuración. |
| Rol Auditor de solo lectura | Resuelto: sin tercer rol | Bandera de aplicación `SOLO_LECTURA`, validada en la API. |
| Plazo de baja física | Resuelto: 48 horas | Configurable con `BAJA_FISICA_HORAS`; actualizar el Alcance y CA-05. |
| Hora de préstamo | Resuelto: 17:30 | Configurable solo por `ES_PRESIDENTE`; actualizar RF-22. |
| Retención de respaldos | POR CONFIRMAR | Días o número de copias. |
| Análisis de malware en documentos compartidos | POR CONFIRMAR | Solo se abren extensiones seguras; no se ejecutan. |

### Transferencia y recuperación presidencial (F.2)

La presidencia no es un rol independiente. La API revalida que el actor de la sesión sea el presidente activo bajo el bloqueo transaccional compartido de administración de cuentas; verifica la contraseña actual con el servicio PBKDF2 existente y aplica el umbral y la duración de bloqueo de `AuthOptions` ante fallos repetidos. Nunca incluye la contraseña en auditoría. Una transferencia retira el cargo anterior, lo asigna a otro administrador activo elegible, revoca las sesiones del anterior y persiste el evento de auditoría en la misma transacción. La identidad de autorización se obtiene de la sesión, no del cuerpo de WPF.

El rol operativo PostgreSQL necesita `UPDATE` únicamente en `administracion.es_presidente` para que la API pueda persistir la transferencia. Como la cuenta de servicio técnicamente puede escribir esa columna, la política presidencial se impone en la API y la edición CRUD ordinaria sigue rechazando cualquier cambio de designación. Los scripts que contienen esa concesión se preparan para pruebas y revisión, pero no se ejecutan sobre bases instaladas sin aprobación.

La designación inicial o recuperación cuando no existe presidente se hace fuera de la aplicación mediante el script manual, después de identificar base, actor autorizante y administrador destinatario. El script bloquea concurrentes, valida estados, actualiza la columna e inserta auditoría en una transacción. No se asigna automáticamente a la primera cuenta ni a `manual_admin`.

El cambio de rol usa `POST /usuarios/{id}/cambiar-rol`; requiere actor presidencial vigente y contraseña actual, valida que el objetivo esté activo y habilitado, bloquea junto con la transferencia presidencial y persiste rol, modo solo lectura, revocación de sesiones y auditoría en una transacción. La auditoría registra `ROL_USUARIO_CAMBIADO`, roles anterior/nuevo y sesiones revocadas, nunca la contraseña. La promoción a administrador limpia solo lectura; la degradación permite elegir el modo de solo lectura. El objetivo debe iniciar sesión de nuevo para obtener permisos del nuevo rol.

Para persistir el rol, la cuenta de aplicación necesita únicamente `UPDATE (rol_db)` en `administracion`. Se mantiene revocado `UPDATE` de tabla y no se concede `UPDATE` sobre `id_admin`, `cedula` ni `username`. Como la cuenta operativa es compartida, la separación presidencial es obligatoria en la API. El permiso se preparó en `database/03_roles.sql`, `scripts/pruebas-postgresql/PrivilegiosPruebas.sql` y `scripts/f2-manual/Privilegios.sql`; ninguno se aplicó sobre bases instaladas. Cambio propuesto para el rol de despliegue: `GRANT UPDATE (rol_db) ON TABLE public.administracion TO r_admin;`. El script manual configura una matriz completa para el login directo `rerum_manual_app`; el permiso columnar equivalente, si se aprueba y después de revisar privilegios efectivos, es `GRANT UPDATE (rol_db) ON TABLE public.administracion TO rerum_manual_app;`. Ninguna de esas concesiones se aplicó. El cambio preserva `DebeCambiarPassword` del usuario objetivo, revoca sus sesiones y no habilita rutas protegidas mientras deba cambiar la contraseña.

### F.4 — Protección del paquete y ensayo aislado

El paquete excluye cadenas de conexión y secretos de despliegue mediante una lista permitida de configuración. Custodiar los certificados privados, sus contraseñas, las credenciales PostgreSQL y las credenciales UNC por separado. El ZIP local contiene datos sensibles de aplicación y requiere ACL. Las huellas verifican integridad respecto de un manifiesto confiable. La exportación sigue bloqueada hasta aprobar cifrado autenticado y custodia de claves. El ensayo requiere presidencia reautenticada y autorización técnica para el entorno local aislado. La conexión de control debe corresponder al host, puerto, rol y marca esperados. No usar renombrado o restauración sobre la base vigente. [Procedimiento F.4](Aceptacion_F4_Respaldos_Y_Recuperacion.md).
