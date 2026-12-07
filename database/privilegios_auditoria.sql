-- Núcleo compartido por instalación y actualización. Ejecutar dentro de una transacción.
SET LOCAL search_path = pg_catalog, public;

DO $privilegios$
DECLARE
  ejecutor text := current_setting('rerum.rol_ejecucion', true);
  objetivo text := current_setting('rerum.base_objetivo', true);
  auditoria regclass := to_regclass('public.auditoria');
  cuentas regclass := to_regclass('public.administracion');
  secuencia regclass;
  ejecutor_oid oid;
  rol_acl text;
  destinatario text;
  columnas text;
  candidato record;
BEGIN
  IF objetivo IS DISTINCT FROM current_database() THEN
    RAISE EXCEPTION 'La base conectada (%) no coincide con la base autorizada (%).', current_database(), objetivo;
  END IF;
  IF auditoria IS NULL OR cuentas IS NULL THEN
    RAISE EXCEPTION 'Faltan las tablas esperadas de RERUM.';
  END IF;
  secuencia := pg_get_serial_sequence('public.auditoria', 'id_auditoria')::regclass;
  SELECT oid INTO ejecutor_oid FROM pg_roles
    WHERE rolname = ejecutor AND rolcanlogin AND NOT (rolsuper OR rolcreaterole OR rolcreatedb OR rolreplication OR rolbypassrls);
  IF ejecutor_oid IS NULL OR secuencia IS NULL THEN
    RAISE EXCEPTION 'Se requiere un login de ejecución sin privilegios administrativos y la secuencia de auditoría.';
  END IF;

  RAISE NOTICE 'Antes: SELECT=%, INSERT=%, UPDATE de tabla o columna=%, DELETE=%, TRUNCATE=%.',
    has_table_privilege(ejecutor_oid, auditoria, 'SELECT'), has_table_privilege(ejecutor_oid, auditoria, 'INSERT'),
    has_any_column_privilege(ejecutor_oid, auditoria, 'UPDATE'), has_table_privilege(ejecutor_oid, auditoria, 'DELETE'),
    has_table_privilege(ejecutor_oid, auditoria, 'TRUNCATE');

  SELECT string_agg(format('%I', attname), ', ' ORDER BY attnum) INTO columnas
    FROM pg_attribute WHERE attrelid = auditoria AND attnum > 0 AND NOT attisdropped;

  FOR rol_acl IN SELECT unnest(ARRAY[ejecutor, 'r_admin', 'r_asistente', 'PUBLIC']) LOOP
    IF rol_acl <> 'PUBLIC' AND NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = rol_acl) THEN
      CONTINUE;
    END IF;
    destinatario := CASE WHEN rol_acl = 'PUBLIC' THEN 'PUBLIC' ELSE format('%I', rol_acl) END;
    EXECUTE format('REVOKE UPDATE, DELETE, TRUNCATE, TRIGGER, MAINTAIN ON TABLE public.auditoria FROM %s', destinatario);
    EXECUTE format('REVOKE UPDATE (%s) ON TABLE public.auditoria FROM %s', columnas, destinatario);
    EXECUTE format('REVOKE DELETE, TRUNCATE, TRIGGER ON TABLE public.administracion FROM %s', destinatario);
    EXECUTE format('REVOKE SELECT, UPDATE ON SEQUENCE %s FROM %s', secuencia, destinatario);
    IF rol_acl IN ('PUBLIC', 'r_asistente') THEN
      EXECUTE format('REVOKE SELECT, INSERT ON TABLE public.auditoria FROM %s', destinatario);
      EXECUTE format('REVOKE SELECT (%s), INSERT (%s) ON TABLE public.auditoria FROM %s', columnas, columnas, destinatario);
      EXECUTE format('REVOKE USAGE ON SEQUENCE %s FROM %s', secuencia, destinatario);
    END IF;
  END LOOP;

  EXECUTE format('GRANT USAGE ON SCHEMA public TO %I', ejecutor);
  EXECUTE format('GRANT SELECT, INSERT ON TABLE public.auditoria TO %I', ejecutor);
  EXECUTE format('GRANT USAGE ON SEQUENCE %s TO %I', secuencia, ejecutor);

  -- Probar cada identidad alcanzable por SET ROLE. has_* incluye sus permisos heredados y PUBLIC.
  FOR candidato IN SELECT * FROM pg_roles WHERE oid = ejecutor_oid OR pg_has_role(ejecutor_oid, oid, 'SET') LOOP
    IF candidato.rolsuper OR candidato.rolcreaterole OR candidato.rolcreatedb
      OR candidato.rolreplication OR candidato.rolbypassrls
      OR EXISTS (
        SELECT 1 FROM (
          SELECT relowner AS propietario FROM pg_class WHERE oid IN (auditoria, cuentas, secuencia)
          UNION SELECT nspowner FROM pg_namespace WHERE nspname = 'public'
          UNION SELECT datdba FROM pg_database WHERE datname = current_database()
        ) propietarios WHERE pg_has_role(candidato.oid, propietario, 'USAGE')
      )
      OR EXISTS (SELECT 1 FROM pg_auth_members WHERE member = candidato.oid AND admin_option)
      OR has_any_column_privilege(candidato.oid, auditoria, 'UPDATE')
      OR has_table_privilege(candidato.oid, auditoria, 'DELETE, TRUNCATE, TRIGGER, MAINTAIN')
      OR has_table_privilege(candidato.oid, cuentas, 'DELETE, TRUNCATE, TRIGGER')
      OR has_sequence_privilege(candidato.oid, secuencia, 'UPDATE')
      OR EXISTS (
        SELECT 1 FROM pg_proc p JOIN pg_namespace n ON n.oid = p.pronamespace
        WHERE p.prosecdef AND n.nspname NOT IN ('pg_catalog', 'information_schema')
          AND has_schema_privilege(candidato.oid, n.oid, 'USAGE')
          AND has_function_privilege(candidato.oid, p.oid, 'EXECUTE')
      )
    THEN
      RAISE EXCEPTION 'El rol alcanzable % conserva privilegios de mutación, administración, propiedad o SECURITY DEFINER. Revise sus concesiones antes de reintentar.', candidato.rolname;
    END IF;
  END LOOP;

  IF NOT (has_table_privilege(ejecutor_oid, auditoria, 'SELECT')
      AND has_table_privilege(ejecutor_oid, auditoria, 'INSERT')
      AND has_sequence_privilege(ejecutor_oid, secuencia, 'USAGE')) THEN
    RAISE EXCEPTION 'Faltan los privilegios de lectura, inserción o identidad.';
  END IF;
  RAISE NOTICE 'Después: % puede consultar e insertar auditoría y no puede modificarla directa ni indirectamente por las vías comprobadas.', ejecutor;
END
$privilegios$;
