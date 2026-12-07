START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202180856_MarcaPorSedeYTipoDispositivoNormalizado') THEN
    DROP INDEX public."IX_tipo_dispositivo_id_organizacion_nombre";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202180856_MarcaPorSedeYTipoDispositivoNormalizado') THEN
    UPDATE public.tipo_dispositivo
       SET nombre = regexp_replace(btrim(nombre), '\s+', ' ', 'g')
     WHERE nombre <> regexp_replace(btrim(nombre), '\s+', ' ', 'g');

    UPDATE public.tipo_dispositivo t
       SET nombre = t.nombre || ' (id ' || t.id_tipo_dispositivo || ')'
      FROM (SELECT id_tipo_dispositivo,
                   row_number() OVER (PARTITION BY id_organizacion, upper(nombre) ORDER BY id_tipo_dispositivo) AS orden
              FROM public.tipo_dispositivo) d
     WHERE d.id_tipo_dispositivo = t.id_tipo_dispositivo AND d.orden > 1;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202180856_MarcaPorSedeYTipoDispositivoNormalizado') THEN
    ALTER TABLE public.tipo_dispositivo ADD nombre_normalizado character varying(2000) GENERATED ALWAYS AS (upper(regexp_replace(btrim(nombre), '\s+', ' ', 'g'))) STORED NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202180856_MarcaPorSedeYTipoDispositivoNormalizado') THEN
    CREATE TABLE public.marca_sede (
        id_sede integer NOT NULL,
        nombre_comercial character varying(150),
        color_primario character varying(7),
        color_secundario character varying(7),
        remitente_nombre character varying(150),
        remitente_correo character varying(254),
        pie_pagina character varying(1000),
        texto_bienvenida character varying(1000),
        texto_instrucciones character varying(1000),
        terminologia_destino character varying(40),
        id_archivo_logo uuid,
        creado_en timestamp with time zone NOT NULL,
        actualizado_en timestamp with time zone NOT NULL,
        id_usuario_actualiza integer,
        id_organizacion integer NOT NULL,
        CONSTRAINT "PK_marca_sede" PRIMARY KEY (id_sede),
        CONSTRAINT ck_marca_sede_color_primario CHECK (color_primario IS NULL OR color_primario ~ '^#[0-9A-Fa-f]{6}$'),
        CONSTRAINT ck_marca_sede_color_secundario CHECK (color_secundario IS NULL OR color_secundario ~ '^#[0-9A-Fa-f]{6}$'),
        CONSTRAINT "FK_marca_sede_archivo_id_archivo_logo" FOREIGN KEY (id_archivo_logo) REFERENCES public.archivo (id_archivo) ON DELETE RESTRICT,
        CONSTRAINT "FK_marca_sede_sede_id_organizacion_id_sede" FOREIGN KEY (id_organizacion, id_sede) REFERENCES public.sede (id_organizacion, id_sede) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202180856_MarcaPorSedeYTipoDispositivoNormalizado') THEN
    CREATE UNIQUE INDEX "IX_tipo_dispositivo_id_organizacion_nombre_normalizado" ON public.tipo_dispositivo (id_organizacion, nombre_normalizado);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202180856_MarcaPorSedeYTipoDispositivoNormalizado') THEN
    CREATE INDEX "IX_marca_sede_id_archivo_logo" ON public.marca_sede (id_archivo_logo);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202180856_MarcaPorSedeYTipoDispositivoNormalizado') THEN
    CREATE UNIQUE INDEX "IX_marca_sede_id_organizacion_id_sede" ON public.marca_sede (id_organizacion, id_sede);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202180856_MarcaPorSedeYTipoDispositivoNormalizado') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261202180856_MarcaPorSedeYTipoDispositivoNormalizado', '9.0.6');
    END IF;
END $EF$;
COMMIT;

