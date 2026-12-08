DO $$
BEGIN
    IF current_database() !~ '^rerum_test_[0-9a-f]{32}$'
       OR NOT EXISTS (
           SELECT FROM pg_database
           WHERE datname = current_database() AND datdba = (current_user::regrole)::oid
             AND shobj_description(oid, 'pg_database') = 'RERUM F.1:' || substring(datname FROM 12)
       ) THEN
        RAISE EXCEPTION 'Destino fuera del fixture temporal';
    END IF;

    INSERT INTO public.estado_prestamo (es_pres_desc)
    VALUES ('PENDIENTE'), ('FINALIZADO'), ('ATRASADO');

    INSERT INTO public.configuracion (clave, valor, descripcion)
    VALUES ('HORA_LIMITE_PRESTAMO', '17:30', 'Hora límite de prueba'),
           ('BAJA_FISICA_HORAS', '48', 'Ventana de prueba');
END
$$;
