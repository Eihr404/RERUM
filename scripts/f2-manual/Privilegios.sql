\set ON_ERROR_STOP on
-- Ejecutar como propietario autorizado de la base y de sus objetos.
BEGIN;
SET LOCAL search_path = pg_catalog, public;

DO $$
DECLARE
    operador constant text := 'rerum_manual_app';
    rol oid;
    permiso record;
    secuencia regclass;
    secuencias regclass[] := ARRAY[]::regclass[];
    tabla regclass;
    columnas text;
    columna text;
    escritura text;
    origen record;
BEGIN
    IF current_database() <> 'rerum_pruebas_manual'
       OR inet_server_addr() IS NULL OR inet_server_port() IS DISTINCT FROM 5432
       OR NOT (inet_server_addr() <<= inet '127.0.0.0/8' OR inet_server_addr() = inet '::1')
       OR inet_client_addr() IS NULL
       OR NOT (inet_client_addr() <<= inet '127.0.0.0/8' OR inet_client_addr() = inet '::1') THEN
        RAISE EXCEPTION 'Se requiere rerum_pruebas_manual por TCP local en el puerto 5432';
    END IF;

    SELECT oid INTO rol FROM pg_roles WHERE rolname = operador AND rolcanlogin
       AND NOT (rolsuper OR rolcreatedb OR rolcreaterole OR rolreplication OR rolbypassrls);
    IF rol IS NULL OR current_user = operador THEN
        RAISE EXCEPTION 'Se requiere un rol operativo no administrativo y un ejecutor distinto';
    END IF;
    FOR origen IN
        SELECT CASE WHEN acl.grantee = 0 THEN 'PUBLIC' ELSE 'directo' END AS alcance,
               acl.privilege_type AS privilegio, count(*) AS concesiones
        FROM (
            SELECT permisos.* FROM pg_class c CROSS JOIN LATERAL aclexplode(c.relacl) permisos
            WHERE c.relnamespace = 'public'::regnamespace AND c.relkind IN ('r', 'p', 'S')
            UNION ALL
            SELECT permisos.* FROM pg_attribute a JOIN pg_class c ON c.oid = a.attrelid
            CROSS JOIN LATERAL aclexplode(a.attacl) permisos
            WHERE c.relnamespace = 'public'::regnamespace AND a.attnum > 0 AND NOT a.attisdropped
        ) acl
        WHERE acl.grantee IN (0, rol)
        GROUP BY acl.grantee, acl.privilege_type
    LOOP
        RAISE NOTICE 'Antes de aplicar: % %, % concesiones explícitas.',
            origen.alcance, origen.privilegio, origen.concesiones;
    END LOOP;
    IF EXISTS (SELECT FROM pg_auth_members WHERE member = rol) THEN
        RAISE EXCEPTION 'El rol operativo tiene membresías globales. Revisar su procedencia antes de aplicar el script';
    END IF;
    IF EXISTS (SELECT FROM pg_database WHERE datname = current_database() AND datdba = rol)
        OR EXISTS (SELECT FROM pg_namespace WHERE nspname = 'public' AND nspowner = rol)
        OR EXISTS (SELECT FROM pg_class WHERE relnamespace = 'public'::regnamespace AND relowner = rol) THEN
        RAISE EXCEPTION 'El rol operativo posee objetos en el destino';
    END IF;

    EXECUTE format('REVOKE CREATE ON DATABASE %I FROM %I', current_database(), operador);
    EXECUTE format('GRANT CONNECT ON DATABASE %I TO %I', current_database(), operador);
    EXECUTE format('REVOKE CREATE ON SCHEMA public FROM %I', operador);
    EXECUTE format('GRANT USAGE ON SCHEMA public TO %I', operador);
    IF has_database_privilege(rol, current_database(), 'CREATE')
        OR has_schema_privilege(rol, 'public', 'CREATE') THEN
        RAISE EXCEPTION 'Persisten privilegios de creación concedidos a PUBLIC';
    END IF;

    FOR secuencia IN SELECT oid::regclass FROM pg_class
        WHERE relnamespace = 'public'::regnamespace AND relkind = 'S'
    LOOP
        EXECUTE format('REVOKE USAGE, SELECT, UPDATE ON SEQUENCE %s FROM %I', secuencia, operador);
    END LOOP;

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
        tabla := format('public.%I', permiso.tabla)::regclass;
        SELECT string_agg(quote_ident(attname), ', ' ORDER BY attnum) INTO columnas
        FROM pg_attribute WHERE attrelid = tabla AND attnum > 0 AND NOT attisdropped;
        EXECUTE format('REVOKE INSERT, UPDATE, DELETE, TRUNCATE, REFERENCES, TRIGGER, MAINTAIN ON %s FROM %I', tabla, operador);
        EXECUTE format('REVOKE INSERT (%s), UPDATE (%s), REFERENCES (%s) ON %s FROM %I',
            columnas, columnas, columnas, tabla, operador);
        EXECUTE format('GRANT SELECT ON public.%I TO %I', permiso.tabla, operador);
        IF permiso.insertar IS NOT NULL THEN
            EXECUTE format('GRANT INSERT (%s) ON public.%I TO %I', permiso.insertar, permiso.tabla, operador);
            FOR secuencia IN
                SELECT pg_get_serial_sequence(format('public.%I', permiso.tabla), a.attname)::regclass
                FROM pg_attribute a
                WHERE a.attrelid = to_regclass(format('public.%I', permiso.tabla)) AND a.attidentity <> ''
            LOOP
                secuencias := array_append(secuencias, secuencia);
                EXECUTE format('GRANT USAGE ON SEQUENCE %s TO %I', secuencia, operador);
            END LOOP;
        END IF;
        IF permiso.actualizar IS NOT NULL THEN
            EXECUTE format('GRANT UPDATE (%s) ON public.%I TO %I', permiso.actualizar, permiso.tabla, operador);
        END IF;
        IF permiso.eliminar THEN
            EXECUTE format('GRANT DELETE ON public.%I TO %I', permiso.tabla, operador);
        END IF;

        IF NOT has_table_privilege(rol, tabla, 'SELECT')
            OR has_table_privilege(rol, tabla, 'DELETE') IS DISTINCT FROM permiso.eliminar
            OR has_table_privilege(rol, tabla, 'INSERT, UPDATE, TRUNCATE, REFERENCES, TRIGGER, MAINTAIN') THEN
            RAISE EXCEPTION 'Privilegios efectivos incompatibles en %. Revisar PUBLIC o propiedad', tabla;
        END IF;

        FOR columna IN SELECT attname FROM pg_attribute WHERE attrelid = tabla AND attnum > 0 AND NOT attisdropped
        LOOP
            FOREACH escritura IN ARRAY ARRAY['INSERT', 'UPDATE']
            LOOP
                IF has_column_privilege(rol, tabla, columna, escritura) IS DISTINCT FROM
                    COALESCE(columna = ANY(string_to_array(CASE escritura WHEN 'INSERT' THEN permiso.insertar
                        ELSE permiso.actualizar END, ',')), false) THEN
                    RAISE EXCEPTION '% efectivo incompatible en %.%. Revisar PUBLIC', escritura, tabla, columna;
                END IF;
            END LOOP;
        END LOOP;
    END LOOP;

    FOR secuencia IN SELECT oid::regclass FROM pg_class
        WHERE relnamespace = 'public'::regnamespace AND relkind = 'S'
    LOOP
        IF has_sequence_privilege(rol, secuencia, 'SELECT, UPDATE')
            OR has_sequence_privilege(rol, secuencia, 'USAGE') IS DISTINCT FROM (secuencia = ANY(secuencias)) THEN
            RAISE EXCEPTION 'Privilegios efectivos incompatibles en %. Revisar PUBLIC', secuencia;
        END IF;
    END LOOP;
END
$$;

COMMIT;
