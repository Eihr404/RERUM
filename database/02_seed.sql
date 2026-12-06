-- ============================================================
-- RERUM - Datos semilla
-- PostgreSQL 17
--
-- Solo catálogos mínimos. No crea usuarios ni productos:
-- los usuarios se crean con el procedimiento de alta y los
-- productos se cargan con la importación del Excel real.
--
-- Ejecutar después de 01_schema.sql y antes de 03_roles.sql.
-- ============================================================

SET client_encoding = 'UTF8';

BEGIN;

-- Estados del préstamo.
INSERT INTO estado_prestamo (es_pres_desc)
VALUES ('PENDIENTE'), ('FINALIZADO'), ('ATRASADO')
ON CONFLICT (es_pres_desc) DO NOTHING;

-- Los estados de aprobación (PENDIENTE, APROBADA, RECHAZADA), los
-- estados de producto y los tipos de baja no tienen tabla de catálogo:
-- están restringidos con CHECK en 01_schema.sql. No se insertan filas.

-- Áreas del Excel real (hoja "Inventario Fisico (2)").
-- Se conserva el nombre tal como aparece en la columna D y el
-- prefijo de la columna E. Dos áreas pueden compartir prefijo:
-- "Bodega Mz4" y "Bodega Mz5" usan BM4-JAR en el archivo real.
INSERT INTO categoria_area (nombre_area, codigo_prefijo)
VALUES
    ('Sala 1',              'SL1-JAR'),
    ('Sala 2',              'SL2-ADM'),
    ('Sala 3',              'SL3-JAR'),
    ('Sala 3',              'SL3-ADM'),
    ('Bodega Mz4',          'BM4-JAR'),
    ('Bodega Mz5',          'BM4-JAR'),
    ('Bodega MZ9',          'BM9-JAR'),
    ('Co-Adminitracion',    'CAD-ADM'),
    ('Cuarto de Monitoreo', 'MON-ADM'),
    ('Garita de Entrada',   'GDE-ADM'),
    ('Garita de Entrada',   'GDE-VTE'),
    ('Garita de Salida',    'GDS-ADM'),
    ('Garita de Salida',    'GDS-VTE'),
    ('Secretaria',          'SDE-ADM'),
    ('Sala de Estar',       'SDE-ADM'),
    ('Sala de Estar',       'SDE-JAR'),
    ('Sala de Reuniones',   'REU-ADM'),
    ('Comedor',             'COM-ADM'),
    ('Cuarto de Bombas',    'CDB-ADM'),
    ('Zona BBQ MZ9',        'BBQ-JAR'),
    ('Pozo Profundo',       'PPD-ADM')
ON CONFLICT (nombre_area, codigo_prefijo) DO NOTHING;

-- Configuración inicial. Solo la cuenta presidencial puede cambiar
-- HORA_LIMITE_PRESTAMO desde la aplicación.
INSERT INTO configuracion (clave, valor, descripcion)
VALUES
    ('HORA_LIMITE_PRESTAMO', '17:30',
     'Hora límite por defecto para devolver un préstamo. Solo la cuenta del presidente puede cambiarla.'),
    ('BAJA_FISICA_HORAS', '48',
     'Horas posteriores al registro en las que se permite baja física. 0 desactiva la baja física.')
ON CONFLICT (clave) DO NOTHING;

COMMIT;
