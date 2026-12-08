# A.4.1 — Catálogos y áreas de inventario

La pantalla **Categorías y áreas** permite consultar, buscar, paginar, crear y editar combinaciones de área y prefijo, unidades de medida y tallas. Reutiliza el shell, los recursos de tema, el cliente HTTP y la gestión de sesión y destino existentes. El diálogo conserva los datos ingresados si la API rechaza el guardado. Cambiar un prefijo requiere confirmación, porque afecta la generación futura de códigos. Los códigos existentes y sus referencias se conservan.

- El área admite 100 caracteres y el prefijo 10. Se conserva la unicidad por el par exacto según PostgreSQL. Un nombre o prefijo puede aparecer por separado en más de una combinación.
- Una medida admite 50 caracteres y una talla 40. El nombre exacto es único dentro de cada catálogo. La entrada se recorta, se requieren valores y se excluyen caracteres de control.
- Los administradores pueden consultar. La escritura requiere permiso de mantenimiento y una sesión con escritura. Las políticas vigentes excluyen al asistente del mantenimiento y de esta pantalla. Los módulos que le permitan seleccionar productos pueden proyectar el catálogo necesario a través de sus propias consultas autorizadas.
- El esquema usa `producto.id_categoria`, `medi_d_prod.id_unidad` y `talla_producto.id_talla` como referencias restrictivas. La edición conserva todos esos identificadores y modifica únicamente los campos del catálogo. El módulo ofrece altas y ediciones. El alcance vigente no define baja o desactivación para estos catálogos.
- Alta y edición tienen auditoría en la misma transacción. El alta reutiliza el interceptor. La edición actualiza columnas mediante EF Core y registra un evento explícito con el contexto de A.3 porque esas columnas son claves alternas inmutables para el seguimiento de EF. La protección de auditoría oculta el texto libre. Las escrituras usan `CATALOGOS_INVENTARIO` en la transacción, compartido con la creación de categorías por importación. Las restricciones SQL siguen resolviendo colisiones externas.

## API y reutilización

Rutas base `/api/catalogos/categorias-area`, `/api/catalogos/medidas` y `/api/catalogos/tallas`.

| Operación | Contrato |
|---|---|
| GET | `buscar`, `pagina`, `tamanoPagina` hasta 100. Devuelve `RespuestaPaginada<T>`. Búsqueda por nombre o por prefijo en categorías. |
| POST | `GuardarCategoriaAreaRequest` o `GuardarCatalogoSimpleRequest`. HTTP 201 con el DTO creado. |
| PUT `/{id}` | Mismo contrato de entrada. HTTP 200 con el DTO editado. |

Las respuestas reutilizan `CategoriaAreaDto`, `MedidaDto`, `TallaDto` y `RespuestaError` con correlación. Datos inválidos generan 400, recurso inexistente 404 y colisiones 409. A.4.2 puede reutilizar el servicio de consultas, los contratos y `ClienteCatalogosApi` para sus selectores. El alta de productos sigue vinculada a compras como establece el plan. Las futuras mutaciones de disponibilidad deben usar el bloqueo de inventario existente.

## Permisos para aceptación manual

Ejecutar únicamente con un mantenedor autorizado conectado a `rerum_pruebas_manual`. El bloque valida el destino antes de modificar permisos. El rol de API ya dispone de SELECT en los catálogos según el informe del desarrollador. Estas concesiones se limitan a las columnas de edición y alta. Comprobar por separado los permisos vigentes de auditoría, con SELECT e INSERT y sin UPDATE ni DELETE.

```sql
BEGIN;
DO $validar$
BEGIN
    IF current_database() <> 'rerum_pruebas_manual' THEN
        RAISE EXCEPTION 'Esta configuración solo se aplica a rerum_pruebas_manual';
    END IF;
END;
$validar$;

GRANT INSERT (nombre_area, codigo_prefijo), UPDATE (nombre_area, codigo_prefijo)
    ON public.categoria_area TO rerum_manual_app;
GRANT INSERT (med_nombre), UPDATE (med_nombre)
    ON public.medida TO rerum_manual_app;
GRANT INSERT (talla_nombre), UPDATE (talla_nombre)
    ON public.talla TO rerum_manual_app;
COMMIT;
```

1. En la instalación aislada, verificar el rol de ejecución y las ACL efectivas. Iniciar API por HTTPS y abrir WPF con una cuenta de Administrador de prueba.
2. Buscar por nombre y por prefijo, cambiar de pestaña y comprobar paginación, estado vacío y ambos temas.
3. Crear valores sintéticos en los tres catálogos. Probar duplicados y campos vacíos, verificar que el diálogo sigue abierto después de un error y que la tabla se actualiza cuando el servidor confirma.
4. Editar un catálogo que tenga vínculos con productos. Comprobar que el identificador, los códigos existentes y los vínculos permanecen intactos y que auditoría identifica al actor.
5. Verificar que la sesión de Asistente carece del menú y del acceso a las rutas de mantenimiento. Cambiar de módulo o cerrar sesión durante una consulta y comprobar que la vista anterior no se actualiza.

El esquema, los scripts de instalación y el historial de migraciones se conservan. El SQL de permisos queda como instrucción para el entorno manual. La comprobación real de persistencia, permisos y fluidez WPF queda pendiente de aceptación.

## Validación registrada

Codex compiló la solución en una carpeta temporal con 0 advertencias y 0 errores debido a que una API en ejecución mantenía bloqueada la salida habitual. También verificó el formato y ejecutó 259 pruebas unitarias, 47 WPF y 34 de HTTP/HTTPS y lector Excel. Pasaron las 340 pruebas de esas selecciones. La suite PostgreSQL quedó pendiente porque no estaba disponible `RERUM_TEST_CONNECTION`. Se incorporaron casos de colisiones concurrentes y edición con referencias y auditoría para esa validación.
