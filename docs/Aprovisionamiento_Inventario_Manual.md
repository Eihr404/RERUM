# Aprovisionamiento del inventario manual

`database/04_productos.sql` reproduce los 369 códigos y nombres iniciales del Excel. Cada registro se inserta como activo con una unidad y valores predeterminados. Este procedimiento copia una instantánea vigente del inventario, con existencias, estados, metadatos y relaciones. El script de inicialización del esquema y las semillas generales quedan fuera de este flujo.

## Ejecución

Desde la raíz del repositorio, detén la API que apunta a `rerum_pruebas_manual` para evitar escrituras en el entorno durante la carga. La API del origen puede seguir activa. Usa una cuenta con lectura de inventario en el origen y una cuenta de mantenimiento que pueda modificar tablas, secuencias y ACL del destino. `rerum_manual_app` permanece como cuenta de ejecución de la API.

```powershell
$origenRerum = Read-Host 'Usuario PostgreSQL de lectura para rerum'
$mantenimientoRerum = Read-Host 'Usuario PostgreSQL de mantenimiento para rerum_pruebas_manual'
.\scripts\Aprovisionar-InventarioManual.ps1 -UsuarioOrigen $origenRerum -UsuarioMantenimiento $mantenimientoRerum
```

Si `psql` no está en PATH, añade `-Psql 'C:\Program Files\PostgreSQL\17\bin\psql.exe'`. Cada conexión solicita la contraseña directamente en `psql`. Introduce las contraseñas en esos avisos. El lanzador usa un directorio temporal único y limpia los CSV al terminar o al fallar.

El origen se comprueba en `localhost:5432/rerum` y se exporta en solo lectura, con una instantánea única de los cinco archivos. El destino permitido es `localhost:5432/rerum_pruebas_manual`. La carga concilia categorías por `(nombre_area, codigo_prefijo)`, medidas por `med_nombre` y tallas por `talla_nombre`. Las fechas reciben identificadores locales y conservan sus valores. Las secuencias se posicionan transaccionalmente sin retroceder. [ALTER SEQUENCE en PostgreSQL 17](https://www.postgresql.org/docs/17/sql-altersequence.html)

El código alternativo está en `produ_cod_prov` y su única referencia es el producto. `proveedor` y `area_prov` quedan fuera al igual que compras, movimientos históricos y archivos. La carga inicial deja la imagen vacía para usar el marcador de WPF. En ejecuciones repetidas conserva las imágenes que se hayan agregado localmente.

## Resultados esperados

- `productos = 369` y `codigos_unicos = 369`. La distribución y las existencias por tipo se calculan con los datos del destino.
- `diferencias_de_datos_y_relaciones = 0` y `relaciones_huerfanas = 0`. La comparación verifica existencias y campos por código y todas las filas relacionadas.
- Se conservan las claves y versiones de fila de cuentas, sesiones, auditoría y catálogos preexistentes. Los registros protegidos se verifican por clave y versión y sus datos quedan fuera de los CSV.
- La salida lista las siete columnas de producto editables por `rerum_manual_app`. Si los permisos heredados permiten editar otras columnas, modificar auditoría o administrar la base, la transacción falla y requiere revisar las ACL del entorno por separado. [Permisos de A.4.2](Productos_Inventario.md)
- Si el inventario ya coincide con la instantánea, se omiten las inserciones. Si el destino contiene inventario parcial o distinto, se detiene antes de conceder permisos o insertar filas. Tras modificar datos durante pruebas, una repetición puede detectar diferencias legítimas y detenerse.

Reanuda la API de pruebas una vez que `psql` confirme `COMMIT`. Si hay un error, conserva la primera línea de diagnóstico y revisa el destino y el rol. Los cambios de persistencia, secuencias y privilegios se realizan en la misma transacción.

## Resultado verificado por el desarrollador

Persona A confirmó 369 productos, 369 códigos únicos y 369 activos individuales, con 0 diferencias de datos y relaciones y 0 relaciones huérfanas. También confirmó la conservación de cuentas, sesiones y auditoría y las siete columnas autorizadas para edición.
