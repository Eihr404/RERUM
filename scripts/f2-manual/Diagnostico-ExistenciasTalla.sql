-- Consultas de diagnóstico exclusivamente de lectura. No corrigen cantidades.
BEGIN TRANSACTION READ ONLY;

-- A. Saldo general distinto del desglose persistido por talla.
SELECT p.codigo_barras, p.prod_nombre, p.estado, p.cantidad_actual,
       sum(tp.cantidad_talla)::numeric AS suma_tallas,
       p.cantidad_actual - sum(tp.cantidad_talla)::numeric AS diferencia,
       count(*) AS relaciones_talla
FROM producto p
JOIN talla_producto tp ON tp.codigo_barras = p.codigo_barras
GROUP BY p.codigo_barras, p.prod_nombre, p.estado, p.cantidad_actual
HAVING p.cantidad_actual <> sum(tp.cantidad_talla)::numeric
ORDER BY p.codigo_barras;

-- B. Productos con control simultáneo por talla y medida.
SELECT p.codigo_barras, p.prod_nombre, p.estado, p.cantidad_actual,
       (SELECT count(*) FROM talla_producto tp WHERE tp.codigo_barras = p.codigo_barras) AS relaciones_talla,
       (SELECT count(*) FROM medi_d_prod mp WHERE mp.codigo_barras = p.codigo_barras) AS relaciones_medida
FROM producto p
WHERE EXISTS (SELECT FROM talla_producto tp WHERE tp.codigo_barras = p.codigo_barras)
  AND EXISTS (SELECT FROM medi_d_prod mp WHERE mp.codigo_barras = p.codigo_barras)
ORDER BY p.codigo_barras;

-- C. Productos disponibles sin modalidad de control registrada.
SELECT p.codigo_barras, p.prod_nombre, p.cantidad_actual, p.tipo, p.estado
FROM producto p
WHERE p.estado = 'DISPONIBLE'
  AND p.tipo IS TRUE
  AND NOT EXISTS (SELECT FROM talla_producto tp WHERE tp.codigo_barras = p.codigo_barras)
  AND NOT EXISTS (SELECT FROM medi_d_prod mp WHERE mp.codigo_barras = p.codigo_barras)
ORDER BY p.codigo_barras;

-- D. Productos dados de baja que conservan saldos generales o de talla positivos.
SELECT p.codigo_barras, p.prod_nombre, p.cantidad_actual,
       coalesce(sum(tp.cantidad_talla), 0) AS suma_tallas_positivas
FROM producto p
LEFT JOIN talla_producto tp ON tp.codigo_barras = p.codigo_barras AND tp.cantidad_talla > 0
WHERE p.estado = 'BAJA'
GROUP BY p.codigo_barras, p.prod_nombre, p.cantidad_actual
HAVING p.cantidad_actual > 0 OR coalesce(sum(tp.cantidad_talla), 0) > 0
ORDER BY p.codigo_barras;

-- E. Relaciones incompatibles con inventario por talla.
SELECT p.codigo_barras, p.prod_nombre, p.tipo, p.estado,
       t.id_talla, t.talla_nombre, t.cantidad_talla
FROM talla_producto t
LEFT JOIN producto p ON p.codigo_barras = t.codigo_barras
WHERE p.codigo_barras IS NULL
   OR p.tipo IS FALSE
   OR t.cantidad_talla < 0
   OR (p.estado = 'BAJA' AND t.cantidad_talla > 0)
   OR EXISTS (SELECT FROM medi_d_prod mp WHERE mp.codigo_barras = t.codigo_barras)
ORDER BY t.codigo_barras, t.id_talla;

COMMIT;
