-- Invocar con psql y con -v base_objetivo=... -v rol_ejecucion=...
\set ON_ERROR_STOP on
BEGIN;
SELECT set_config('rerum.base_objetivo', :'base_objetivo', true),
       set_config('rerum.rol_ejecucion', :'rol_ejecucion', true);
\ir privilegios_auditoria.sql
COMMIT;
