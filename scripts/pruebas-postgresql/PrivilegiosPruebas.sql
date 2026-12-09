-- Se ejecuta como propietario exclusivamente en una base temporal nueva.
DO $$
DECLARE
    operador text := current_setting('rerum.rol_prueba', true);
    permiso record;
    secuencia regclass;
BEGIN
    IF current_database() !~ '^rerum_test_[0-9a-f]{32}$'
       OR NOT EXISTS (
           SELECT FROM pg_database
           WHERE datname = current_database() AND datdba = (current_user::regrole)::oid
             AND shobj_description(oid, 'pg_database') = 'RERUM F.1:' || substring(datname FROM 12)
       ) THEN
        RAISE EXCEPTION 'Destino fuera del fixture temporal';
    END IF;

    IF operador = current_user OR NOT EXISTS (
        SELECT FROM pg_roles r WHERE rolname = operador AND rolcanlogin
          AND NOT (rolsuper OR rolcreatedb OR rolcreaterole OR rolreplication OR rolbypassrls)
          AND NOT EXISTS (SELECT FROM pg_auth_members m WHERE m.member = r.oid)
    ) THEN
        RAISE EXCEPTION 'La cuenta operativa debe ser un login sin roles heredados ni privilegios administrativos';
    END IF;

    EXECUTE format('REVOKE TEMPORARY ON DATABASE %I FROM PUBLIC', current_database());
    EXECUTE format('GRANT CONNECT ON DATABASE %I TO %I', current_database(), operador);
    REVOKE CREATE ON SCHEMA public FROM PUBLIC;
    EXECUTE format('GRANT USAGE ON SCHEMA public TO %I', operador);

    -- Cada fila define lectura de la tabla y las columnas modificables.
    FOR permiso IN SELECT * FROM (VALUES
        ('administracion', 'cedula,nombres_admin,telefono_admin,cargo,rol_db,username,password_hash,estado_admin,ultimo_acceso,debe_cambiar_password,intentos_fallidos,bloqueado_hasta,es_presidente,solo_lectura', 'nombres_admin,telefono_admin,cargo,password_hash,estado_admin,ultimo_acceso,debe_cambiar_password,intentos_fallidos,bloqueado_hasta,es_presidente,solo_lectura,rol_db', false),
        ('sesion_usuario', 'id_sesion,id_admin,token_hash,equipo,direccion_ip,fecha_inicio,ultima_actividad,fecha_fin,estado', 'ultima_actividad,fecha_fin,estado', false),
        ('auditoria', 'id_admin,accion,entidad,id_entidad,datos_antes,datos_despues,fecha_hora,direccion_ip,equipo', NULL, false),
        ('configuracion', NULL, 'valor,id_admin_modifica,fecha_hora', false),
        ('area_prov', 'area_prov_nombre', NULL, false),
        ('area_trabajo', 'area_trab_nombre', 'area_trab_nombre', true),
        ('categoria_area', 'nombre_area,codigo_prefijo', 'nombre_area,codigo_prefijo', false),
        ('estado_prestamo', NULL, NULL, false),
        ('medida', 'med_nombre', 'med_nombre', false),
        ('talla', 'talla_nombre', 'talla_nombre', false),
        ('trabajadores', 'id_area_trab,identificacion,trab_nombres,contacto,trab_estado', 'id_area_trab,identificacion,trab_nombres,contacto,trab_estado', false),
        ('proveedor', 'id_area_prov,codigo_proveedor,prov_nombre,prov_telefono,correo_contacto,descripcion,lead_time_dias', 'id_area_prov,prov_nombre,prov_telefono,correo_contacto,descripcion,lead_time_dias', false),
        ('producto', 'codigo_barras,id_categoria,prod_nombre,tipo,marca,modelo,serie,cantidad_actual,stock_minimo,estado_operativo,imagen,lead_time_dias,fecha_registro,estado', 'id_categoria,prod_nombre,marca,modelo,serie,cantidad_actual,stock_minimo,estado_operativo,imagen,lead_time_dias,estado', true),
        ('produ_cod_prov', 'codigo_barras_prov,codigo_barras', NULL, false),
        ('fecha', 'codigo_barras,adquisicion,fabricacion,caducidad', NULL, false),
        ('medi_d_prod', 'id_unidad,codigo_barras', NULL, false),
        ('talla_producto', 'id_talla,codigo_barras,cantidad_talla', 'cantidad_talla', true),
        ('compra', 'id_admin,id_proveedor,comp_monto,fecha,id_autoriza,estado_compra,fecha_hora_solicitud,fecha_hora_autorizacion,motivo_rechazo', 'id_autoriza,estado_compra,fecha_hora_autorizacion,motivo_rechazo', false),
        ('detalle_compra', 'id_compra,codigo_barras,det_comp_cantidad,precio_unitario,det_comp_monto', NULL, false),
        ('movimiento', 'id_admin,id_trabajador,tipo_movimiento,mov_cantidad,fecha_hora,id_autoriza,estado_aprobacion,fecha_hora_solicitud,fecha_hora_autorizacion,motivo_rechazo', 'id_autoriza,estado_aprobacion,fecha_hora_autorizacion,motivo_rechazo', false),
        ('sal_d_prod', 'id_movimiento,codigo_barras,cantidad', NULL, false),
        ('prestamo', 'id_trabajador,id_admin,id_estado,fecha_hora_salida,fecha_hora_limite,fecha_hora_devolucion,id_autoriza,estado_aprobacion,fecha_hora_solicitud,fecha_hora_autorizacion,motivo_rechazo', 'id_estado,fecha_hora_devolucion,id_autoriza,estado_aprobacion,fecha_hora_autorizacion,motivo_rechazo', false),
        ('prest_d_produc', 'id_prestamo,codigo_barras,cantidad', NULL, false),
        ('baja', 'id_admin,codigo_barras,codigo_barras_snapshot,nombre_producto_snapshot,fecha_registro_producto,motivo,justificacion,fecha_baja,tipo_baja,id_autoriza,estado_aprobacion,fecha_hora_solicitud,fecha_hora_autorizacion,motivo_rechazo', 'codigo_barras,id_autoriza,estado_aprobacion,fecha_hora_autorizacion,motivo_rechazo', false),
        ('documento', 'id_movimiento,id_prestamo,nombre_archivo,ruta,estado_archivo,fecha_verificacion,descripcion,fecha_registro,id_admin', 'nombre_archivo,ruta,estado_archivo,fecha_verificacion', false),
        ('respaldo', 'numero,nombre_archivo,ruta,fecha_hora,tamano_bytes,id_admin,verificado', 'tamano_bytes,verificado', false),
        ('importacion', 'nombre_archivo,fecha_hora,id_admin,filas_totales,filas_ok,filas_error,detalle_errores,estado', NULL, false)
    ) AS matriz(tabla, insertar, actualizar, eliminar)
    LOOP
        EXECUTE format('GRANT SELECT ON public.%I TO %I', permiso.tabla, operador);
        IF permiso.insertar IS NOT NULL THEN
            EXECUTE format('GRANT INSERT (%s) ON public.%I TO %I', permiso.insertar, permiso.tabla, operador);
            FOR secuencia IN
                SELECT pg_get_serial_sequence(format('public.%I', permiso.tabla), a.attname)::regclass
                FROM pg_attribute a
                WHERE a.attrelid = to_regclass(format('public.%I', permiso.tabla)) AND a.attidentity <> ''
            LOOP
                EXECUTE format('GRANT USAGE ON SEQUENCE %s TO %I', secuencia, operador);
            END LOOP;
        END IF;
        IF permiso.actualizar IS NOT NULL THEN
            EXECUTE format('GRANT UPDATE (%s) ON public.%I TO %I', permiso.actualizar, permiso.tabla, operador);
        END IF;
        IF permiso.eliminar THEN
            EXECUTE format('GRANT DELETE ON public.%I TO %I', permiso.tabla, operador);
        END IF;
    END LOOP;

    -- pg_dump necesita leer el estado de estas secuencias del fixture.
    EXECUTE format('GRANT SELECT ON SEQUENCE
        public.administracion_id_admin_seq,
        public.area_prov_id_area_prov_seq,
        public.area_trabajo_id_area_trab_seq,
        public.auditoria_id_auditoria_seq,
        public.baja_id_baja_seq,
        public.categoria_area_id_categoria_seq,
        public.compra_id_compra_seq,
        public.detalle_compra_id_detalle_seq,
        public.documento_id_documento_seq,
        public.estado_prestamo_id_estado_seq,
        public.fecha_id_fecha_seq,
        public.importacion_id_importacion_seq,
        public.medida_id_unidad_seq,
        public.movimiento_id_movimiento_seq,
        public.prestamo_id_prestamo_seq,
        public.proveedor_id_proveedor_seq,
        public.respaldo_id_respaldo_seq,
        public.talla_id_talla_seq,
        public.trabajadores_id_trabajador_seq
        TO %I', operador);
END
$$;
