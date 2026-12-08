# A.4.2 — Productos y códigos de barras

Productos consulta PostgreSQL desde el shell WPF y comparte sesión, cliente HTTP, errores y auditoría de A.3. El listado de activos muestra el estado individual. El listado de consumibles muestra la cantidad real y el estado general. Detalle distingue estado general y condición operativa e incluye códigos de proveedor, medidas, cantidades por talla y fechas cuando existen.

Los campos editables son nombre, categoría, marca, modelo, serie, mínimo de stock y días de entrega. El esquema conserva el código interno como clave, cantidad actual, tipo, estado general, estado operativo, imagen y fecha de registro. La API rechaza campos adicionales en la escritura. La edición usa el bloqueo transaccional `INVENTARIO_ACTIVOS` y el interceptor de auditoría. El producto dado de baja conserva sus datos. Los eventos de auditoría minimizan texto libre según A.3.

## API

| Método y ruta | Uso |
|---|---|
| GET `/api/productos` | `buscar` admite nombre, código interno o código alternativo. Filtros `idCategoria`, `tipo`, `estado` y `estadoOperativo`; `pagina` y `tamanoPagina` con máximo 100. |
| GET `/api/productos/detalle?codigo=...` | Consulta exacta. Tiene prioridad el código interno si coincide con uno de proveedor. |
| GET `/api/productos/categorias` | Categorías paginadas para filtros y selectores autorizados. |
| GET `/api/productos/imagen?codigo=...` | Imagen HTTPS como bytes en JSON, dentro del límite del servidor. HTTP 404 si no está disponible. |
| PUT `/api/productos/detalle?codigo=...` | Edita datos permitidos por código interno. Requiere Administrador con escritura. |

Las consultas se autorizan para Administrador y Asistente. La API reutiliza `ProductoDto`, `RespuestaPaginada<T>` y `RespuestaError`. `SelectorProductos` utiliza el mismo cliente y permite fijar tipo y estado según el formulario consumidor. Los permisos y la disponibilidad deben volver a comprobarse en el servidor al registrar una operación.

## Códigos e imágenes

El lector USB HID puede escribir el código en el buscador y confirmar con Enter. Las etiquetas representan el identificador almacenado en Code 128. Se ofrece Code 39 como referencia para códigos compatibles. WPF usa ZXing.Net 0.16.11, licencia Apache-2.0, compatible con .NET 10 y funcional sin Internet en ejecución. [Paquete ZXing.Net](https://www.nuget.org/packages/ZXing.Net/0.16.11) · [Licencia](https://github.com/micjahn/ZXing.Net)

`PrepararCodigoNuevoAsync` compone el prefijo vigente y un sufijo que suministra el flujo autorizado. Comprueba códigos internos, alternativos y los códigos conservados en bajas. Compras deberá llamar y persistir dentro de una misma transacción para conservar los bloqueos y la unicidad. El esquema mantiene su restricción definitiva. El plan fija los caracteres y el prefijo, y deja por definir cómo se elegirá el sufijo. Cambiar el prefijo de un área no altera códigos existentes. A.4.2 deja para Compras el alta efectiva y para la administración la aceptación de legibilidad, tamaño e impresión.

Las imágenes se obtienen de rutas relativas registradas, contenidas en la raíz del servidor y sin puntos de reanálisis. Se admiten JPEG y PNG con firma compatible y un máximo técnico de lectura de 2 MiB. El cliente mantiene un marcador cuando falta la foto o falla su lectura. Restringir escritura en la carpeta a cuentas autorizadas. La carga queda pendiente de una política aprobada.

## Privilegios para aceptación manual

Ejecutar con el mantenedor autorizado en `rerum_pruebas_manual`. Las instrucciones conceden lectura de los registros que consulta este módulo y escritura limitada a sus columnas editables. Conservar los privilegios de auditoría existentes con SELECT e INSERT y sin UPDATE ni DELETE.

```sql
BEGIN;
DO $validar$
BEGIN
    IF current_database() <> 'rerum_pruebas_manual' THEN
        RAISE EXCEPTION 'Esta configuración solo se aplica a rerum_pruebas_manual';
    END IF;
END;
$validar$;
GRANT SELECT ON public.producto, public.categoria_area, public.produ_cod_prov,
    public.medida, public.talla, public.medi_d_prod, public.talla_producto, public.fecha
    TO rerum_manual_app;
GRANT UPDATE (id_categoria, prod_nombre, marca, modelo, serie, stock_minimo, lead_time_dias)
    ON public.producto TO rerum_manual_app;
COMMIT;
```

1. Iniciar la API HTTPS y WPF contra la base aislada. Filtrar por área, tipo y estado, paginar y comparar activos y consumibles.
2. Escanear un código interno y uno alternativo. Verificar una etiqueta histórica y una Code 128 con el lector físico. Comparar el código mostrado y el almacenado.
3. Abrir un producto con foto válida y uno sin foto en ambos temas. Editar y guardar datos permitidos como Administrador. Confirmar en auditoría el actor y comprobar que stock, estado y código se conservan.
4. Repetir con Asistente y validar consulta sin edición. Probar un error de validación y cancelar una consulta al cambiar de vista. Los botones de alta, baja y ajustes quedan fuera de Productos.

Proveedores utilizará códigos alternativos y relaciones existentes. Compras reutilizará catálogos, selección y preparación de códigos. Movimientos y préstamos reutilizarán el selector con filtros y revalidarán stock o disponibilidad en la transacción. Bajas, importación y alertas comparten la consulta y los identificadores vigentes.

## Aceptación del desarrollador

Persona A confirmó 10 comprobaciones manuales satisfactorias en el entorno aislado. La muestra aprovisionada contiene 369 activos individuales. Siguen pendientes las pruebas automatizadas con PostgreSQL y las comprobaciones manuales con consumibles y lector físico.
