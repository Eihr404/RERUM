-- ============================================================
-- RERUM - Roles y privilegios
-- PostgreSQL 17
--
-- Solo existen dos roles de grupo: r_admin y r_asistente.
-- No se crean usuarios de login ni contraseñas en este archivo.
-- La aplicación se conecta con un usuario dedicado (rerum_app)
-- cuyo password se configura fuera del repositorio.
--
-- Ejecutar después de 01_schema.sql y 02_seed.sql.
-- ============================================================

\set ON_ERROR_STOP on
SET client_encoding = 'UTF8';

\if :{?rol_ejecucion}
\else
  \set rol_ejecucion rerum_app
\endif

BEGIN;

DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'r_admin') THEN
        CREATE ROLE r_admin NOLOGIN;
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'r_asistente') THEN
        CREATE ROLE r_asistente NOLOGIN;
    END IF;
END
$$;

GRANT USAGE ON SCHEMA public TO r_admin, r_asistente;

-- Administrador: acceso completo a las tablas del sistema.
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO r_admin;
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO r_admin;

-- La API conserva los permisos operativos del administrador, pero la
-- designación presidencial solo se cambia mediante el flujo autorizado.
-- Sustituir el UPDATE de tabla heredado por permisos acotados a columnas.
REVOKE UPDATE ON TABLE administracion FROM r_admin;
GRANT UPDATE (
    nombres_admin,
    telefono_admin,
    cargo,
    password_hash,
    estado_admin,
    ultimo_acceso,
    debe_cambiar_password,
    intentos_fallidos,
    bloqueado_hasta,
    es_presidente,
    solo_lectura,
    rol_db
) ON TABLE administracion TO r_admin;

-- Asistente: consulta de catálogos y operación de movimientos,
-- reposiciones, préstamos y documentos. Sin usuarios, compras,
-- bajas, respaldos, importación, auditoría ni configuración.
GRANT SELECT ON
    producto,
    categoria_area,
    estado_prestamo,
    medida,
    talla,
    fecha,
    produ_cod_prov,
    medi_d_prod,
    talla_producto,
    trabajadores,
    area_trabajo,
    proveedor,
    movimiento,
    sal_d_prod,
    prestamo,
    prest_d_produc,
    documento
TO r_asistente;

GRANT INSERT, UPDATE ON
    movimiento,
    sal_d_prod,
    prestamo,
    prest_d_produc,
    documento
TO r_asistente;

-- La reposición y la aprobación de movimientos actualizan el stock.
GRANT UPDATE (cantidad_actual, estado) ON producto TO r_asistente;

GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO r_asistente;

-- El login de la API hereda las operaciones ordinarias, sin asumir el grupo.
GRANT r_admin TO :"rol_ejecucion" WITH INHERIT TRUE;
GRANT r_admin TO :"rol_ejecucion" WITH SET FALSE;
GRANT r_admin TO :"rol_ejecucion" WITH ADMIN FALSE;

-- Permisos para tablas y secuencias creadas en el futuro por el
-- usuario que ejecuta este script.
ALTER DEFAULT PRIVILEGES IN SCHEMA public
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO r_admin;
ALTER DEFAULT PRIVILEGES IN SCHEMA public
    GRANT USAGE, SELECT ON SEQUENCES TO r_admin;

SELECT set_config('rerum.base_objetivo', current_database(), true),
       set_config('rerum.rol_ejecucion', :'rol_ejecucion', true);
\ir privilegios_auditoria.sql

COMMIT;
