# Instrucciones de trabajo para RERUM

RERUM centraliza el inventario del Conjunto Habitacional Dos Hemisferios. Persona A y Persona B desarrollan en paralelo el sistema para Windows y la red local según el plan vigente. Consulta los documentos 01 a 05 de `docs/` para alcance, secuencia, progreso, desarrollo y seguridad. Conserva las decisiones aprobadas. Registra como pendiente cualquier regla por confirmar y solicita decisión antes de implementarla.

## Arquitectura y convenciones

- Usa C# y .NET 10, ASP.NET Core Web API, WPF con MVVM, EF Core con Npgsql y PostgreSQL 17. Conserva nulabilidad, advertencias como errores, convenciones de `.editorconfig` e identificadores del dominio en español.
- `Domain` contiene reglas y entidades. `Application` depende de `Domain` y orquesta casos de uso. `Infrastructure` implementa las abstracciones de `Application` y mapea `Domain`. `Server` compone `Application`, `Infrastructure` y `Contracts`. `Desktop` referencia solo `Contracts` y accede a datos mediante la API.
- Reutiliza las entidades, contratos, repositorios, unidad de trabajo y componentes existentes. Coloca estado y comandos de pantalla en ViewModels y conserva los filtros, la paginación y la accesibilidad previstos. Sigue la guía para fechas ISO 8601, persistencia UTC y cálculo local en `America/Guayaquil`.

## Reglas y seguridad

- El Administrador gestiona usuarios, compras, altas y bajas. El Asistente solicita movimientos de consumibles, reposiciones de existentes y operaciones de préstamo según la matriz vigente. Sus solicitudes requieren aprobación. Una reposición conserva el producto existente y se registra como ajuste de stock. El producto nuevo ingresa mediante compra.
- La presidencia es una facultad adicional de `r_admin`, no un tercer rol. Solo el presidente activo crea o modifica otras cuentas `r_admin`, cambia roles, gestiona su estado o restablece su contraseña; los administradores ordinarios gestionan asistentes y solo editan los campos permitidos de su perfil. El cambio de rol usa un endpoint separado, reautentica al presidente, revoca las sesiones del objetivo y audita roles anterior/nuevo en la misma transacción.
- Aplica las políticas en la API. El modo solo lectura bloquea toda escritura y únicamente la cuenta presidencial habilitada puede cambiar la hora límite. Implementa sesión única, bloqueo, expiración y revocación según la guía de seguridad. Audita las acciones sensibles con identidad de la sesión y conserva el resultado de las decisiones.
- Mantén stock no negativo y activos unitarios. Presta únicamente activos disponibles, con límite por defecto de 17:30 según la regla vigente. Aplica baja física solo dentro del límite configurable de 48 horas y sin relaciones que la impidan. Conserva la trazabilidad de las bajas.
- Revalida saldo y disponibilidad dentro de la transacción con control de concurrencia. Protege la aprobación contra aplicación repetida y verifica la atomicidad entre el cambio y su auditoría. Mantén el índice de una sesión activa por usuario.
- Valida rutas de documentos dentro de la raíz configurada conforme a las extensiones y reglas vigentes. Usa parámetros en consultas. Prohíbe almacenar contraseñas, cadenas de conexión reales, tokens o hashes sensibles en archivos versionados o exponerlos en logs, auditoría e informes.

## PostgreSQL y compatibilidad obligatoria

- Conserva el esquema instalado en PostgreSQL durante todo el proyecto. Queda prohibido crear tablas o secuencias, añadir o eliminar columnas, modificar tipos, claves, restricciones o relaciones y generar o aplicar migraciones estructurales. Conserva también las migraciones existentes como referencia histórica.
- Adapta las operaciones al esquema vigente y documenta las limitaciones que impidan una funcionalidad. Los privilegios mínimos para usos autorizados pueden prepararse en scripts separados de permisos, sin aplicar cambios sobre bases existentes sin autorización.
- La cuenta operativa necesita únicamente `UPDATE (rol_db)` adicional en `administracion` para el cambio autorizado de rol; nunca concedas `UPDATE` de tabla ni permisos sobre `cedula`, `username` o `id_admin`. La autorización presidencial sigue aplicándose en la API porque la cuenta operativa es compartida.
- Limita la verificación de equivalencia del esquema y del historial EF Core a consultas de solo lectura. Para pruebas PostgreSQL usa únicamente un entorno aislado autorizado y provisionado con el esquema vigente. El fixture histórico que crea y migra una base queda pendiente de adaptación.

## Instalación, conectividad y recuperación

- Permite instalar y configurar servidor y clientes sin modificar código fuente y operar sin Internet ni IP fija. Prevé descubrimiento automático en la LAN, configuración manual alternativa y recuperación al cambiar la IP. El descubrimiento sigue pendiente de implementación.
- Verifica la identidad del servidor antes de enviar credenciales. Aplica la misma comprobación al configurar una dirección manual, redescubrir el servidor o recuperar el servicio en otro equipo.
- Conserva los datos en el servidor al reinstalar clientes. Documenta instalación, migración a otro equipo y recuperación. Verifica la restauración de la base y de los archivos necesarios, incluidas las rutas compartidas y la configuración aplicable.

## Coordinación entre Persona A y Persona B

- A lidera auditoría y errores, WPF común y cliente HTTP, catálogos, áreas, productos, proveedores, compras, movimientos, alertas, dashboard operativo, descubrimiento LAN e instalador del cliente.
- B lidera autenticación desde 1.3.2 hasta 1.3.10, autorización y aprobaciones, usuarios, trabajadores, préstamos, bajas, importación, respaldos, indicadores administrativos, exportación Excel común e instalador y recuperación del servidor.
- Ambas personas acuerdan contratos transversales y HTTPS, coordinan compatibilidad del esquema y privilegios, y comparten concurrencia, integración, aceptación, pruebas LAN, documentación y entrega. Antes de tocar entidades, contratos, `Program.cs`, registro de dependencias o `AGENTS.md`, acuerden responsable, alcance y orden de incorporación. Eviten editar el mismo archivo compartido en paralelo sin coordinación.
- Cada persona usa su propia base local, configuración y entorno de pruebas. Consulta la matriz del plan y los contratos previos de la arquitectura antes de abrir una actividad.

## Flujo y cierre

1. Comprueba `git status --short --branch`, la rama esperada y el alcance antes de editar. Si la rama difiere, informa y detente. Respeta los cambios existentes. Usa `main` para versiones estables, `develop` para integración y `feature/*` para actividades individuales. Dirige los PR a `develop` y promueve `develop` a `main` únicamente después de la validación. Commit, push, merge y cambios de rama requieren autorización.
2. Ejecuta `dotnet build Rerum.sln` y `dotnet test tests/Rerum.UnitTests/Rerum.UnitTests.csproj`. Ejecuta la integración PostgreSQL solo con `RERUM_TEST_CONNECTION` autorizada y un mecanismo de pruebas que conserve el esquema. Valida en WPF contra la API cuando el paso incluya flujo de usuario y verifica permisos y auditoría cuando correspondan.
3. Un paso termina al cubrir sus criterios de aceptación, compilar sin advertencias, superar las pruebas aplicables y revisar alcance y formato con Git. Actualiza obligatoriamente la guía de progreso con evidencia, decisiones, limitaciones y siguiente paso. Registra el commit cuando se autorice y exista.
4. Informa los archivos cambiados, errores, decisiones, verificaciones y funcionalidades pendientes. Distingue resultados ejecutados de verificaciones históricas y pruebas omitidas. Detente al concluir el paso y espera aprobación antes de iniciar el siguiente.

## Metodología obligatoria de desarrollo, validación y autocorrección (F.2–F.6)

- Una funcionalidad no está validada solo porque compila o pasa pruebas con dobles. Automatiza los recorridos completos posibles con la API HTTPS, autenticación y autorización reales, PostgreSQL aislado, persistencia, auditoría, transacciones e invariantes. No afirmes aceptación visual WPF sin una prueba interactiva real; si el entorno no permite automatizarla, registra el límite y la aceptación humana pendiente.
- Ejecuta restauración, compilación, formato, pruebas unitarias, WPF e integración aplicables. Si una prueba encuentra un defecto reproducible, corrígelo y repite las pruebas afectadas y la regresión general. No abandones el trabajo en el primer fallo corregible. Informa conteos reales, omisiones y evidencia de persistencia.
- Para PostgreSQL usa únicamente la instancia aislada autorizada `127.0.0.1:5433`, la base de control `rerum_test_control` y los roles separados `rerum_test_mantenedor` y `rerum_test_operador`, mediante `scripts/validacion/Validar-Rerum.ps1` y el fixture F.1. Pide las credenciales con `Get-Credential`; no las imprimas ni las guardes en archivos. Nunca uses `rerum`, `rerum_pruebas_manual`, `postgres`, el dueño de tablas para tráfico normal, ni otro puerto como destino de escrituras.
- El fixture solo puede aprovisionar bases temporales con nombre aleatorio y marca `RERUM F.1:<id>`, verificando control, host y propietario. Elimina exclusivamente recursos creados por esa ejecución, después de verificar su marca y cerrar conexiones. Restauraciones/`pg_restore`, bases manuales, scripts de privilegios y conciliaciones de datos requieren autorización separada.
- Está prohibido alterar el esquema PostgreSQL o el historial de migraciones. No inventes reglas ni almacenes operativos alternativos; documenta el límite y solicita decisión cuando haya una decisión de negocio, arquitectura o seguridad pendiente.
- Conserva registros e informes sanitizados en una ubicación temporal; no incluyas contraseñas, hashes, tokens ni cadenas de conexión. Detén únicamente procesos iniciados por la propia validación.
- Sigue este método durante F.3, F.4, F.5 y F.6. Al cerrar cada paso actualiza `docs/03_Guia_Progreso.md`, aceptación y deuda técnica según corresponda. No inicies el paso siguiente hasta presentar resultados y recibir aceptación.

### Cierre acotado de F.3–F.6

- Limita cada intervención al alcance y criterios autorizados. Prepara las pruebas necesarias antes de la regresión final y ejecuta pruebas focalizadas durante las correcciones.
- Cuando el código esté estabilizado, ejecuta una única regresión completa. No amplíes opcionalmente la cobertura ni hagas refactorizaciones innecesarias después de aprobarla.
- No inicies validaciones simultáneas. Agrupa las solicitudes de credenciales en un único procedimiento seguro y no pidas contraseñas por chat.
- Registra mejoras opcionales como deuda técnica. No inicies ciclos adicionales de pruebas sin un defecto confirmado o autorización expresa.
- Entrega el informe y detente cuando se cumplan los criterios de aceptación; no comiences el siguiente paso en la misma intervención.
