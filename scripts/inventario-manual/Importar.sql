\set ON_ERROR_STOP on
SET client_encoding = 'UTF8';
BEGIN;
SET LOCAL DateStyle = 'ISO, YMD';
SET LOCAL TimeZone = 'UTC';
SET LOCAL lock_timeout = '10s';
SET LOCAL search_path = pg_catalog, pg_temp, public;

DO $verificar$
BEGIN
    IF current_database() <> 'rerum_pruebas_manual' OR session_user = 'rerum_manual_app'
       OR COALESCE(inet_server_addr() NOT IN ('127.0.0.1'::inet, '::1'::inet), true)
       OR inet_server_port() IS DISTINCT FROM 5432 THEN
        RAISE EXCEPTION 'Importe exclusivamente en rerum_pruebas_manual con la cuenta de mantenimiento.';
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'rerum_manual_app') THEN
        RAISE EXCEPTION 'El rol rerum_manual_app debe existir.';
    END IF;
END;
$verificar$;

CREATE TEMP TABLE origen_productos ON COMMIT DROP AS
    SELECT p.codigo_barras, c.nombre_area, c.codigo_prefijo, p.prod_nombre, p.tipo, p.marca, p.modelo,
           p.serie, p.cantidad_actual, p.stock_minimo, p.estado_operativo, p.lead_time_dias, p.fecha_registro, p.estado
    FROM public.producto p JOIN public.categoria_area c USING (id_categoria) WITH NO DATA;
CREATE TEMP TABLE origen_codigos ON COMMIT DROP AS
    SELECT codigo_barras_prov, codigo_barras FROM public.produ_cod_prov WITH NO DATA;
CREATE TEMP TABLE origen_medidas ON COMMIT DROP AS
    SELECT r.codigo_barras, m.med_nombre FROM public.medi_d_prod r JOIN public.medida m USING (id_unidad) WITH NO DATA;
CREATE TEMP TABLE origen_tallas ON COMMIT DROP AS
    SELECT r.codigo_barras, t.talla_nombre, r.cantidad_talla
    FROM public.talla_producto r JOIN public.talla t USING (id_talla) WITH NO DATA;
CREATE TEMP TABLE origen_fechas ON COMMIT DROP AS
    SELECT codigo_barras, adquisicion, fabricacion, caducidad FROM public.fecha WITH NO DATA;

\copy origen_productos FROM 'productos.csv' WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy origen_codigos FROM 'codigos.csv' WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy origen_medidas FROM 'medidas.csv' WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy origen_tallas FROM 'tallas.csv' WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy origen_fechas FROM 'fechas.csv' WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')

ALTER TABLE origen_productos ADD PRIMARY KEY (codigo_barras);
ALTER TABLE origen_codigos ADD PRIMARY KEY (codigo_barras_prov);
ALTER TABLE origen_medidas ADD PRIMARY KEY (codigo_barras, med_nombre);
ALTER TABLE origen_tallas ADD PRIMARY KEY (codigo_barras, talla_nombre);

DO $validar_archivos$
BEGIN
    IF (SELECT count(*) FROM origen_productos) <> 369
       OR EXISTS (SELECT 1 FROM origen_productos
                  WHERE nombre_area IS NULL OR codigo_prefijo IS NULL OR cantidad_actual IS NULL OR cantidad_actual < 0)
       OR EXISTS (
           SELECT 1 FROM (
               SELECT codigo_barras FROM origen_codigos
               UNION ALL SELECT codigo_barras FROM origen_medidas
               UNION ALL SELECT codigo_barras FROM origen_tallas
               UNION ALL SELECT codigo_barras FROM origen_fechas
           ) r WHERE NOT EXISTS (SELECT 1 FROM origen_productos p WHERE p.codigo_barras = r.codigo_barras)
       ) THEN
        RAISE EXCEPTION 'Instantánea incompleta o con relaciones huérfanas.';
    END IF;
END;
$validar_archivos$;

LOCK TABLE public.categoria_area, public.medida, public.talla, public.producto,
    public.produ_cod_prov, public.medi_d_prod, public.talla_producto, public.fecha
    IN SHARE ROW EXCLUSIVE MODE;
LOCK TABLE public.administracion, public.sesion_usuario, public.auditoria IN SHARE MODE;

-- Se comprueban claves y versiones de fila sin leer datos sensibles.
CREATE TEMP TABLE protegidos_antes ON COMMIT DROP AS
    SELECT 'cuentas' AS entidad, id_admin::text AS id, xmin::text AS version FROM public.administracion
    UNION ALL SELECT 'sesiones', id_sesion::text, xmin::text FROM public.sesion_usuario
    UNION ALL SELECT 'auditoria', id_auditoria::text, xmin::text FROM public.auditoria;

CREATE TEMP TABLE catalogos_antes ON COMMIT DROP AS
    SELECT 'categoria' AS entidad, id_categoria AS id, xmin::text AS version FROM public.categoria_area
    UNION ALL SELECT 'medida', id_unidad, xmin::text FROM public.medida
    UNION ALL SELECT 'talla', id_talla, xmin::text FROM public.talla;

CREATE FUNCTION pg_temp.inventario_diferencias()
RETURNS TABLE (conjunto text, datos jsonb)
LANGUAGE sql
AS $comparar$
WITH origen AS (
    SELECT 'producto' AS conjunto, to_jsonb(p) AS datos FROM origen_productos p
    UNION ALL SELECT 'codigo', to_jsonb(r) FROM origen_codigos r
    UNION ALL SELECT 'medida', to_jsonb(r) FROM origen_medidas r
    UNION ALL SELECT 'talla', to_jsonb(r) FROM origen_tallas r
    UNION ALL SELECT 'fecha', to_jsonb(r) FROM origen_fechas r
), destino AS (
    SELECT 'producto' AS conjunto, to_jsonb(r) AS datos FROM (
        SELECT p.codigo_barras, c.nombre_area, c.codigo_prefijo, p.prod_nombre, p.tipo, p.marca, p.modelo,
               p.serie, p.cantidad_actual, p.stock_minimo, p.estado_operativo, p.lead_time_dias,
               p.fecha_registro, p.estado
        FROM public.producto p LEFT JOIN public.categoria_area c USING (id_categoria)
    ) r
    UNION ALL SELECT 'codigo', to_jsonb(r) FROM (
        SELECT codigo_barras_prov, codigo_barras FROM public.produ_cod_prov
    ) r
    UNION ALL SELECT 'medida', to_jsonb(r) FROM (
        SELECT r.codigo_barras, m.med_nombre FROM public.medi_d_prod r LEFT JOIN public.medida m USING (id_unidad)
    ) r
    UNION ALL SELECT 'talla', to_jsonb(r) FROM (
        SELECT r.codigo_barras, t.talla_nombre, r.cantidad_talla
        FROM public.talla_producto r LEFT JOIN public.talla t USING (id_talla)
    ) r
    UNION ALL SELECT 'fecha', to_jsonb(r) FROM (
        SELECT codigo_barras, adquisicion, fabricacion, caducidad FROM public.fecha
    ) r
)
(SELECT * FROM origen EXCEPT ALL SELECT * FROM destino)
UNION ALL
(SELECT * FROM destino EXCEPT ALL SELECT * FROM origen);
$comparar$;

SELECT NOT EXISTS (SELECT 1 FROM public.producto) AS destino_vacio \gset

\if :destino_vacio
DO $prevalidar$
BEGIN
    IF EXISTS (SELECT 1 FROM public.produ_cod_prov)
       OR EXISTS (SELECT 1 FROM public.medi_d_prod)
       OR EXISTS (SELECT 1 FROM public.talla_producto)
       OR EXISTS (SELECT 1 FROM public.fecha) THEN
        RAISE EXCEPTION 'El destino tiene relaciones previas sin el inventario esperado.';
    END IF;
END;
$prevalidar$;
\else
DO $repeticion$
BEGIN
    IF EXISTS (SELECT 1 FROM pg_temp.inventario_diferencias()) THEN
        RAISE EXCEPTION 'El inventario de destino ya contiene datos distintos o parciales. Se conservan intactos.';
    END IF;
END;
$repeticion$;
\echo Inventario idéntico. Se omiten todas las inserciones.
\endif

-- Concesiones limitadas al rol operativo de la base manual.
GRANT SELECT ON public.producto, public.categoria_area, public.produ_cod_prov,
    public.medida, public.talla, public.medi_d_prod, public.talla_producto, public.fecha TO rerum_manual_app;
GRANT UPDATE (id_categoria, prod_nombre, marca, modelo, serie, stock_minimo, lead_time_dias)
    ON public.producto TO rerum_manual_app;

DO $privilegios$
BEGIN
    IF has_table_privilege('rerum_manual_app', 'public.producto', 'UPDATE')
       OR EXISTS (
           SELECT 1 FROM pg_attribute
           WHERE attrelid = 'public.producto'::regclass AND attnum > 0 AND NOT attisdropped
             AND has_column_privilege('rerum_manual_app', 'public.producto', attname, 'UPDATE')
                 IS DISTINCT FROM (attname IN ('id_categoria','prod_nombre','marca','modelo','serie','stock_minimo','lead_time_dias'))
       )
       OR NOT has_table_privilege('rerum_manual_app', 'public.auditoria', 'SELECT')
       OR NOT has_table_privilege('rerum_manual_app', 'public.auditoria', 'INSERT')
       OR has_any_column_privilege('rerum_manual_app', 'public.auditoria', 'UPDATE')
       OR has_table_privilege('rerum_manual_app', 'public.auditoria', 'DELETE')
       OR has_table_privilege('rerum_manual_app', 'public.auditoria', 'TRUNCATE')
       OR NOT has_schema_privilege('rerum_manual_app', 'public', 'USAGE')
       OR NOT has_database_privilege('rerum_manual_app', current_database(), 'CONNECT')
       OR has_schema_privilege('rerum_manual_app', 'public', 'CREATE')
       OR has_database_privilege('rerum_manual_app', current_database(), 'CREATE')
       OR EXISTS (
           SELECT 1 FROM pg_roles r WHERE (r.rolsuper OR r.rolcreatedb OR r.rolcreaterole OR r.rolreplication OR r.rolbypassrls)
               AND pg_has_role('rerum_manual_app', r.oid, 'MEMBER')
       )
       OR EXISTS (
           SELECT 1 FROM pg_class c
           WHERE c.relnamespace = 'public'::regnamespace
             AND c.relkind IN ('r', 'p', 'S')
             AND pg_has_role('rerum_manual_app', c.relowner, 'MEMBER')
       ) THEN
        RAISE EXCEPTION 'Privilegios efectivos incompatibles. Revise membresías, propietarios y ACL del entorno manual.';
    END IF;
END;
$privilegios$;

\if :destino_vacio
-- RESTART fija, dentro de la transacción, un punto de partida nunca inferior
-- al siguiente reservado por la secuencia o al máximo identificador ocupado.
DO $secuencias$
DECLARE
    item record;
    secuencia regclass;
    maximo bigint;
    ultimo bigint;
    usado boolean;
    siguiente bigint;
BEGIN
    FOR item IN SELECT * FROM (VALUES ('categoria_area','id_categoria'), ('medida','id_unidad'),
                                      ('talla','id_talla'), ('fecha','id_fecha')) AS claves(tabla, columna)
    LOOP
        secuencia := pg_get_serial_sequence(format('public.%I', item.tabla), item.columna)::regclass;
        IF secuencia IS NULL THEN
            RAISE EXCEPTION 'Falta la secuencia esperada para %.%.', item.tabla, item.columna;
        END IF;
        EXECUTE format('SELECT max(%I) FROM public.%I', item.columna, item.tabla) INTO maximo;
        EXECUTE format('SELECT last_value, is_called FROM %s', secuencia) INTO ultimo, usado;
        IF EXISTS (SELECT 1 FROM pg_sequence WHERE seqrelid = secuencia AND (seqincrement <> 1 OR seqcycle)) THEN
            RAISE EXCEPTION 'La secuencia de %.% no coincide con el esquema inicial.', item.tabla, item.columna;
        END IF;
        siguiente := GREATEST(maximo + 1, ultimo + CASE WHEN usado THEN 1 ELSE 0 END);
        EXECUTE format('ALTER SEQUENCE %s RESTART WITH %s', secuencia, siguiente);
    END LOOP;
END;
$secuencias$;

INSERT INTO public.categoria_area (nombre_area, codigo_prefijo)
SELECT DISTINCT o.nombre_area, o.codigo_prefijo FROM origen_productos o
WHERE NOT EXISTS (
    SELECT 1 FROM public.categoria_area c WHERE c.nombre_area = o.nombre_area AND c.codigo_prefijo = o.codigo_prefijo
)
ORDER BY o.nombre_area, o.codigo_prefijo
ON CONFLICT (nombre_area, codigo_prefijo) DO NOTHING;

INSERT INTO public.medida (med_nombre)
SELECT DISTINCT o.med_nombre FROM origen_medidas o
WHERE NOT EXISTS (SELECT 1 FROM public.medida m WHERE m.med_nombre = o.med_nombre)
ORDER BY o.med_nombre
ON CONFLICT (med_nombre) DO NOTHING;

INSERT INTO public.talla (talla_nombre)
SELECT DISTINCT o.talla_nombre FROM origen_tallas o
WHERE NOT EXISTS (SELECT 1 FROM public.talla t WHERE t.talla_nombre = o.talla_nombre)
ORDER BY o.talla_nombre
ON CONFLICT (talla_nombre) DO NOTHING;

INSERT INTO public.producto (codigo_barras, id_categoria, prod_nombre, tipo, marca, modelo, serie, cantidad_actual,
    stock_minimo, estado_operativo, imagen, lead_time_dias, fecha_registro, estado)
SELECT o.codigo_barras, c.id_categoria, o.prod_nombre, o.tipo, o.marca, o.modelo, o.serie, o.cantidad_actual,
    o.stock_minimo, o.estado_operativo, NULL, o.lead_time_dias, o.fecha_registro, o.estado
FROM origen_productos o JOIN public.categoria_area c USING (nombre_area, codigo_prefijo);

INSERT INTO public.produ_cod_prov (codigo_barras_prov, codigo_barras)
SELECT codigo_barras_prov, codigo_barras FROM origen_codigos;

INSERT INTO public.medi_d_prod (codigo_barras, id_unidad)
SELECT r.codigo_barras, m.id_unidad FROM origen_medidas r JOIN public.medida m USING (med_nombre);

INSERT INTO public.talla_producto (codigo_barras, id_talla, cantidad_talla)
SELECT r.codigo_barras, t.id_talla, r.cantidad_talla FROM origen_tallas r JOIN public.talla t USING (talla_nombre);

INSERT INTO public.fecha (codigo_barras, adquisicion, fabricacion, caducidad)
SELECT codigo_barras, adquisicion, fabricacion, caducidad FROM origen_fechas;
\endif

DO $aceptar$
BEGIN
    IF (SELECT count(*) FROM public.producto) <> 369 OR EXISTS (SELECT 1 FROM pg_temp.inventario_diferencias()) THEN
        RAISE EXCEPTION 'El inventario de destino difiere de la instantánea de origen.';
    END IF;
    IF EXISTS (
        WITH despues AS (
            SELECT 'cuentas' AS entidad, id_admin::text AS id, xmin::text AS version FROM public.administracion
            UNION ALL SELECT 'sesiones', id_sesion::text, xmin::text FROM public.sesion_usuario
            UNION ALL SELECT 'auditoria', id_auditoria::text, xmin::text FROM public.auditoria
        )
        (SELECT * FROM protegidos_antes EXCEPT ALL SELECT * FROM despues)
        UNION ALL
        (SELECT * FROM despues EXCEPT ALL SELECT * FROM protegidos_antes)
    ) THEN
        RAISE EXCEPTION 'Cambió el conjunto de registros protegidos.';
    END IF;
    IF EXISTS (
        SELECT * FROM catalogos_antes
        EXCEPT ALL
        SELECT * FROM (
            SELECT 'categoria' AS entidad, id_categoria AS id, xmin::text AS version FROM public.categoria_area
            UNION ALL SELECT 'medida', id_unidad, xmin::text FROM public.medida
            UNION ALL SELECT 'talla', id_talla, xmin::text FROM public.talla
        ) catalogos_despues
    ) THEN
        RAISE EXCEPTION 'Cambió un registro previo del catálogo manual.';
    END IF;
END;
$aceptar$;

SELECT count(*) AS productos, count(DISTINCT codigo_barras) AS codigos_unicos FROM public.producto;
SELECT CASE WHEN tipo THEN 'Consumible' ELSE 'Activo' END AS tipo_producto,
       count(*) AS productos, sum(cantidad_actual) AS existencia
FROM public.producto GROUP BY tipo ORDER BY tipo;
SELECT count(*) AS diferencias_de_datos_y_relaciones FROM pg_temp.inventario_diferencias();
SELECT count(*) AS relaciones_huerfanas
FROM (
    SELECT p.codigo_barras FROM public.producto p LEFT JOIN public.categoria_area c USING (id_categoria)
    WHERE c.id_categoria IS NULL
    UNION ALL
    SELECT r.codigo_barras FROM public.produ_cod_prov r LEFT JOIN public.producto p USING (codigo_barras)
    WHERE p.codigo_barras IS NULL
    UNION ALL
    SELECT r.codigo_barras FROM public.medi_d_prod r LEFT JOIN public.producto p USING (codigo_barras)
    LEFT JOIN public.medida m USING (id_unidad) WHERE p.codigo_barras IS NULL OR m.id_unidad IS NULL
    UNION ALL
    SELECT r.codigo_barras FROM public.talla_producto r LEFT JOIN public.producto p USING (codigo_barras)
    LEFT JOIN public.talla t USING (id_talla) WHERE p.codigo_barras IS NULL OR t.id_talla IS NULL
    UNION ALL
    SELECT r.codigo_barras FROM public.fecha r LEFT JOIN public.producto p USING (codigo_barras)
    WHERE p.codigo_barras IS NULL
) huerfanas;
SELECT entidad, count(*) AS registros_conservados FROM protegidos_antes GROUP BY entidad ORDER BY entidad;
SELECT attname AS columna_editable
FROM pg_attribute
WHERE attrelid = 'public.producto'::regclass AND attnum > 0 AND NOT attisdropped
  AND has_column_privilege('rerum_manual_app', 'public.producto', attname, 'UPDATE')
ORDER BY attnum;

COMMIT;
