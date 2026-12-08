\set ON_ERROR_STOP on
SET client_encoding = 'UTF8';
BEGIN ISOLATION LEVEL REPEATABLE READ READ ONLY;
SET LOCAL DateStyle = 'ISO, YMD';
SET LOCAL TimeZone = 'UTC';

DO $verificar$
BEGIN
    IF current_database() <> 'rerum' OR current_setting('transaction_read_only') <> 'on'
       OR COALESCE(inet_server_addr() NOT IN ('127.0.0.1'::inet, '::1'::inet), true)
       OR inet_server_port() IS DISTINCT FROM 5432 THEN
        RAISE EXCEPTION 'La exportación requiere la base rerum y una transacción de solo lectura.';
    END IF;
    IF (SELECT count(*) FROM public.producto) <> 369 THEN
        RAISE EXCEPTION 'La instantánea de origen debe contener 369 productos.';
    END IF;
END;
$verificar$;

\copy (SELECT p.codigo_barras, c.nombre_area, c.codigo_prefijo, p.prod_nombre, p.tipo, p.marca, p.modelo, p.serie, p.cantidad_actual, p.stock_minimo, p.estado_operativo, p.lead_time_dias, p.fecha_registro, p.estado FROM public.producto p LEFT JOIN public.categoria_area c USING (id_categoria) ORDER BY p.codigo_barras) TO 'productos.csv' WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy (SELECT codigo_barras_prov, codigo_barras FROM public.produ_cod_prov ORDER BY codigo_barras_prov) TO 'codigos.csv' WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy (SELECT r.codigo_barras, m.med_nombre FROM public.medi_d_prod r LEFT JOIN public.medida m USING (id_unidad) ORDER BY r.codigo_barras, r.id_unidad) TO 'medidas.csv' WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy (SELECT r.codigo_barras, t.talla_nombre, r.cantidad_talla FROM public.talla_producto r LEFT JOIN public.talla t USING (id_talla) ORDER BY r.codigo_barras, r.id_talla) TO 'tallas.csv' WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
\copy (SELECT codigo_barras, adquisicion, fabricacion, caducidad FROM public.fecha ORDER BY id_fecha) TO 'fechas.csv' WITH (FORMAT csv, HEADER true, ENCODING 'UTF8')
COMMIT;
