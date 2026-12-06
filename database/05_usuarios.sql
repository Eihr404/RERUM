-- ============================================================
-- RERUM - Usuarios iniciales (solo desarrollo)
-- PostgreSQL 17
--
-- Crea dos cuentas temporales:
--   admin.inicial       -> Administrador
--   presidente.inicial  -> Administrador presidente
--
-- Las contraseñas NO se guardan en este archivo. Se reciben como
-- variables de psql con el hash generado por
-- scripts/Generar-HashPassword.ps1.
--
-- Uso:
--   $admin = .\scripts\Generar-HashPassword.ps1
--   $pres  = .\scripts\Generar-HashPassword.ps1
--   psql -h localhost -p 5432 -U postgres -d rerum -v ON_ERROR_STOP=1 `
--     -v admin_hash="$admin" -v presidente_hash="$pres" `
--     -f database/05_usuarios.sql
--
-- Los nombres y las cédulas son provisionales. Deben reemplazarse
-- por los datos reales cuando la administración los entregue.
-- Ambas cuentas tienen DEBE_CAMBIAR_PASSWORD = TRUE.
--
-- Ejecutar después de 01_schema.sql, 02_seed.sql, 03_roles.sql y
-- 04_productos.sql. Es idempotente: no duplica usuarios existentes.
-- Codificación: UTF-8 sin BOM.
-- ============================================================

\set ON_ERROR_STOP on

\if :{?admin_hash}
\else
    \echo 'Falta el parámetro -v admin_hash=...'
    \quit
\endif

\if :{?presidente_hash}
\else
    \echo 'Falta el parámetro -v presidente_hash=...'
    \quit
\endif

BEGIN;

INSERT INTO administracion (
    cedula,
    nombres_admin,
    telefono_admin,
    cargo,
    rol_db,
    username,
    password_hash,
    estado_admin,
    debe_cambiar_password,
    intentos_fallidos,
    es_presidente,
    solo_lectura
)
VALUES
    (
        '0000000000',
        'Administrador inicial',
        '0000000000',
        'Administrador',
        'r_admin',
        'admin.inicial',
        :'admin_hash',
        TRUE,
        TRUE,
        0,
        FALSE,
        FALSE
    ),
    (
        '0000000001',
        'Presidente inicial',
        '0000000000',
        'Presidente',
        'r_admin',
        'presidente.inicial',
        :'presidente_hash',
        TRUE,
        TRUE,
        0,
        TRUE,
        FALSE
    )
ON CONFLICT (username) DO NOTHING;

DO $$
DECLARE
    v_usuarios    INTEGER;
    v_presidentes INTEGER;
    v_hash_malo   INTEGER;
BEGIN
    SELECT count(*) INTO v_usuarios
    FROM administracion
    WHERE username IN ('admin.inicial', 'presidente.inicial');

    IF v_usuarios <> 2 THEN
        RAISE EXCEPTION 'Se esperaban 2 usuarios iniciales, se encontraron %', v_usuarios;
    END IF;

    SELECT count(*) INTO v_presidentes
    FROM administracion
    WHERE es_presidente = TRUE;

    IF v_presidentes <> 1 THEN
        RAISE EXCEPTION 'Se esperaba exactamente 1 presidente, se encontraron %', v_presidentes;
    END IF;

    SELECT count(*) INTO v_hash_malo
    FROM administracion
    WHERE username IN ('admin.inicial', 'presidente.inicial')
      AND (
          password_hash !~ '^PBKDF2-SHA256:600000:[A-Za-z0-9+/]{22}==:[A-Za-z0-9+/]{43}=$'
          OR debe_cambiar_password = FALSE
      );

    IF v_hash_malo > 0 THEN
        RAISE EXCEPTION 'Los usuarios iniciales deben tener un hash PBKDF2 válido y cambio de contraseña obligatorio';
    END IF;
END
$$;

COMMIT;
