\set ON_ERROR_STOP on
BEGIN;
DO $destino$
BEGIN
    IF current_database() <> 'rerum_pruebas_manual'
       OR session_user = 'rerum_manual_app'
       OR COALESCE(inet_server_addr() NOT IN ('127.0.0.1'::inet, '::1'::inet), true)
       OR inet_server_port() IS DISTINCT FROM 5432 THEN
        RAISE EXCEPTION 'Ejecute como mantenedor en localhost:5432/rerum_pruebas_manual.';
    END IF;
END;
$destino$;

GRANT SELECT ON public.movimiento, public.sal_d_prod, public.producto, public.talla_producto,
    public.medi_d_prod, public.talla, public.medida, public.trabajadores, public.area_trabajo,
    public.documento, public.prestamo, public.prest_d_produc, public.estado_prestamo, public.configuracion TO rerum_manual_app;
GRANT INSERT (id_admin, id_trabajador, tipo_movimiento, mov_cantidad, fecha_hora,
    id_autoriza, estado_aprobacion, fecha_hora_solicitud, fecha_hora_autorizacion, motivo_rechazo),
    UPDATE (id_autoriza, estado_aprobacion, fecha_hora_autorizacion, motivo_rechazo)
    ON public.movimiento TO rerum_manual_app;
GRANT INSERT (id_movimiento, codigo_barras, cantidad) ON public.sal_d_prod TO rerum_manual_app;
GRANT UPDATE (cantidad_actual, estado) ON public.producto TO rerum_manual_app;
-- El esquema exige saldos por talla estrictamente positivos. La aplicación retira
-- la relación agotada solo cuando todavía quedan otras tallas con saldo.
GRANT INSERT (id_talla, codigo_barras, cantidad_talla), UPDATE (cantidad_talla), DELETE ON public.talla_producto TO rerum_manual_app;
GRANT INSERT (id_movimiento, id_prestamo, nombre_archivo, ruta, estado_archivo,
    fecha_verificacion, descripcion, fecha_registro, id_admin),
    UPDATE (nombre_archivo, ruta, estado_archivo, fecha_verificacion)
    ON public.documento TO rerum_manual_app;

GRANT INSERT (id_trabajador, id_admin, id_estado, fecha_hora_salida, fecha_hora_limite,
    fecha_hora_devolucion, id_autoriza, estado_aprobacion, fecha_hora_solicitud,
    fecha_hora_autorizacion, motivo_rechazo),
    UPDATE (id_estado, fecha_hora_devolucion, id_autoriza, estado_aprobacion, fecha_hora_autorizacion, motivo_rechazo)
    ON public.prestamo TO rerum_manual_app;
GRANT INSERT (id_prestamo, codigo_barras, cantidad) ON public.prest_d_produc TO rerum_manual_app;

DO $privilegios$
DECLARE
    secuencia text;
BEGIN
    FOREACH secuencia IN ARRAY ARRAY[
        pg_get_serial_sequence('public.movimiento', 'id_movimiento'),
        pg_get_serial_sequence('public.documento', 'id_documento'),
        pg_get_serial_sequence('public.prestamo', 'id_prestamo')
    ] LOOP
        IF secuencia IS NULL THEN
            RAISE EXCEPTION 'Falta una secuencia de identidad esperada.';
        END IF;
        EXECUTE format('GRANT USAGE ON SEQUENCE %s TO rerum_manual_app', secuencia::regclass);
    END LOOP;

    IF has_table_privilege('rerum_manual_app', 'public.movimiento', 'UPDATE')
       OR has_table_privilege('rerum_manual_app', 'public.documento', 'UPDATE')
       OR has_table_privilege('rerum_manual_app', 'public.producto', 'UPDATE')
       OR has_table_privilege('rerum_manual_app', 'public.talla_producto', 'UPDATE')
       OR has_column_privilege('rerum_manual_app', 'public.producto', 'codigo_barras', 'UPDATE')
       OR NOT has_table_privilege('rerum_manual_app', 'public.auditoria', 'SELECT')
       OR NOT has_table_privilege('rerum_manual_app', 'public.auditoria', 'INSERT')
       OR has_any_column_privilege('rerum_manual_app', 'public.auditoria', 'UPDATE')
       OR has_table_privilege('rerum_manual_app', 'public.auditoria', 'DELETE')
       OR has_table_privilege('rerum_manual_app', 'public.auditoria', 'TRUNCATE')
       OR has_schema_privilege('rerum_manual_app', 'public', 'CREATE')
       OR has_database_privilege('rerum_manual_app', current_database(), 'CREATE')
       OR EXISTS (SELECT 1 FROM pg_roles r
            WHERE (r.rolsuper OR r.rolcreatedb OR r.rolcreaterole OR r.rolreplication OR r.rolbypassrls)
            AND pg_has_role('rerum_manual_app', r.oid, 'MEMBER'))
       OR EXISTS (SELECT 1 FROM pg_class c
            WHERE c.relnamespace = 'public'::regnamespace AND c.relkind IN ('r','p','S')
            AND pg_has_role('rerum_manual_app', c.relowner, 'MEMBER')) THEN
        RAISE EXCEPTION 'Los privilegios efectivos de rerum_manual_app requieren revisión.';
    END IF;
END;
$privilegios$;
COMMIT;