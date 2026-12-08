\set ON_ERROR_STOP on
BEGIN;
DO $validar$
BEGIN
    IF current_database() <> 'rerum_pruebas_manual'
        OR session_user = 'rerum_manual_app'
        OR COALESCE(inet_server_addr() NOT IN ('127.0.0.1'::inet, '::1'::inet), true)
        OR inet_server_port() IS DISTINCT FROM 5432 THEN
        RAISE EXCEPTION 'Ejecute únicamente como mantenedor en localhost:5432/rerum_pruebas_manual.';
    END IF;
END;
$validar$;

GRANT SELECT ON public.area_prov, public.proveedor, public.compra, public.detalle_compra,
    public.producto, public.categoria_area, public.medida, public.talla, public.produ_cod_prov,
    public.medi_d_prod, public.talla_producto, public.fecha TO rerum_manual_app;
GRANT SELECT (codigo_barras_snapshot) ON public.baja TO rerum_manual_app;

GRANT INSERT (area_prov_nombre) ON public.area_prov TO rerum_manual_app;
GRANT INSERT (id_area_prov, codigo_proveedor, prov_nombre, prov_telefono, correo_contacto, descripcion, lead_time_dias),
      UPDATE (id_area_prov, prov_nombre, prov_telefono, correo_contacto, descripcion, lead_time_dias)
      ON public.proveedor TO rerum_manual_app;

GRANT INSERT (id_admin, id_proveedor, comp_monto, fecha, id_autoriza, estado_compra,
              fecha_hora_solicitud, fecha_hora_autorizacion, motivo_rechazo),
      UPDATE (id_autoriza, estado_compra, fecha_hora_autorizacion, motivo_rechazo)
      ON public.compra TO rerum_manual_app;
GRANT INSERT (id_compra, codigo_barras, det_comp_cantidad, precio_unitario, det_comp_monto)
      ON public.detalle_compra TO rerum_manual_app;

GRANT INSERT (codigo_barras, id_categoria, prod_nombre, tipo, marca, modelo, serie, cantidad_actual,
              stock_minimo, estado_operativo, imagen, lead_time_dias, fecha_registro, estado),
      UPDATE (cantidad_actual) ON public.producto TO rerum_manual_app;
GRANT INSERT (codigo_barras_prov, codigo_barras) ON public.produ_cod_prov TO rerum_manual_app;
GRANT INSERT (id_unidad, codigo_barras) ON public.medi_d_prod TO rerum_manual_app;
-- El alta escribe la distribución inicial y la aprobación modifica solo el saldo por talla.
GRANT INSERT (id_talla, codigo_barras, cantidad_talla),
      UPDATE (cantidad_talla) ON public.talla_producto TO rerum_manual_app;
GRANT INSERT (codigo_barras, adquisicion, fabricacion, caducidad) ON public.fecha TO rerum_manual_app;

DO $validar_acl$
BEGIN
    IF has_table_privilege('rerum_manual_app', 'public.producto', 'UPDATE')
       OR has_column_privilege('rerum_manual_app', 'public.producto', 'codigo_barras', 'UPDATE')
       OR has_table_privilege('rerum_manual_app', 'public.compra', 'UPDATE')
       OR has_table_privilege('rerum_manual_app', 'public.proveedor', 'UPDATE')
       OR has_table_privilege('rerum_manual_app', 'public.talla_producto', 'UPDATE')
       OR has_column_privilege('rerum_manual_app', 'public.talla_producto', 'id_talla', 'UPDATE')
       OR has_column_privilege('rerum_manual_app', 'public.talla_producto', 'codigo_barras', 'UPDATE')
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
       OR EXISTS (
          SELECT 1 FROM pg_class c
          WHERE c.relnamespace = 'public'::regnamespace AND c.relkind IN ('r','p','S')
            AND pg_has_role('rerum_manual_app', c.relowner, 'MEMBER')
       ) THEN
        RAISE EXCEPTION 'Revise los privilegios efectivos de rerum_manual_app. Las concesiones de A.5 se revertirán.';
    END IF;
END;
$validar_acl$;
COMMIT;
