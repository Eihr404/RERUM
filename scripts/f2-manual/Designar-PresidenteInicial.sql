\set ON_ERROR_STOP on
-- Procedimiento manual de aprovisionamiento/recuperación. Nunca se invoca desde la API.
-- Ejecutar explícitamente contra la base autorizada como propietario/mantenedor.
\prompt 'Escriba el nombre exacto de la base destino' base_objetivo
\prompt 'ID de la cuenta administradora autorizada que realiza la designación' id_actor
\prompt 'ID de la cuenta administradora activa destinataria' id_destinatario

BEGIN;
SELECT pg_advisory_xact_lock(hashtext('ADMINISTRACION_CUENTAS'), 1);
SELECT set_config('rerum.base_objetivo', :'base_objetivo', true),
       set_config('rerum.id_actor', :'id_actor', true),
       set_config('rerum.id_destinatario', :'id_destinatario', true);

DO $$
DECLARE
    base_objetivo text := current_setting('rerum.base_objetivo');
    actor_id integer := current_setting('rerum.id_actor')::integer;
    destinatario_id integer := current_setting('rerum.id_destinatario')::integer;
BEGIN
    IF current_database() <> base_objetivo THEN
        RAISE EXCEPTION 'La base conectada no coincide con la base destino confirmada';
    END IF;
    IF EXISTS (SELECT FROM administracion WHERE es_presidente) THEN
        RAISE EXCEPTION 'Ya existe una cuenta presidencial; no se realizó ningún cambio';
    END IF;
    IF NOT EXISTS (
        SELECT FROM administracion
        WHERE id_admin = actor_id AND rol_db = 'r_admin' AND estado_admin
          AND NOT solo_lectura AND NOT debe_cambiar_password
          AND (bloqueado_hasta IS NULL OR bloqueado_hasta <= now())
    ) THEN
        RAISE EXCEPTION 'El actor indicado no es un administrador activo habilitado';
    END IF;
    IF NOT EXISTS (
        SELECT FROM administracion
        WHERE id_admin = destinatario_id AND rol_db = 'r_admin' AND estado_admin
          AND NOT solo_lectura AND NOT debe_cambiar_password
          AND (bloqueado_hasta IS NULL OR bloqueado_hasta <= now())
    ) THEN
        RAISE EXCEPTION 'La cuenta destinataria no es un administrador activo elegible';
    END IF;

    UPDATE administracion SET es_presidente = TRUE WHERE id_admin = destinatario_id;
    INSERT INTO auditoria
        (id_admin, accion, entidad, id_entidad, datos_antes, datos_despues, fecha_hora)
    VALUES
        (actor_id, 'PRESIDENTE_DESIGNACION_INICIAL', 'ADMINISTRACION', destinatario_id::text,
         jsonb_build_object('esPresidente', false),
         jsonb_build_object('idPresidente', destinatario_id, 'idActor', actor_id, 'esPresidente', true), now());
END
$$;

COMMIT;
