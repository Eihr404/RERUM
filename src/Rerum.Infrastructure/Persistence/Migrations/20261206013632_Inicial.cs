using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Rerum.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "administracion",
                columns: table => new
                {
                    id_admin = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    cedula = table.Column<string>(type: "character varying(13)", maxLength: 13, nullable: false),
                    nombres_admin = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    telefono_admin = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    cargo = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    rol_db = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    username = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    password_hash = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    estado_admin = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    ultimo_acceso = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    debe_cambiar_password = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    intentos_fallidos = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    bloqueado_hasta = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    es_presidente = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    solo_lectura = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("administracion_pkey", x => x.id_admin);
                    table.UniqueConstraint("uq_administracion_cedula", x => x.cedula);
                    table.UniqueConstraint("uq_administracion_username", x => x.username);
                    table.CheckConstraint("administracion_intentos_fallidos_check", "intentos_fallidos >= 0");
                    table.CheckConstraint("ck_administracion_presidente", "NOT es_presidente OR rol_db = 'r_admin'");
                    table.CheckConstraint("ck_administracion_presidente_lectura", "NOT (es_presidente AND solo_lectura)");
                    table.CheckConstraint("ck_administracion_rol", "rol_db IN ('r_admin', 'r_asistente')");
                });

            migrationBuilder.CreateTable(
                name: "area_prov",
                columns: table => new
                {
                    id_area_prov = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    area_prov_nombre = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("area_prov_pkey", x => x.id_area_prov);
                    table.UniqueConstraint("uq_area_prov_nombre", x => x.area_prov_nombre);
                });

            migrationBuilder.CreateTable(
                name: "area_trabajo",
                columns: table => new
                {
                    id_area_trab = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    area_trab_nombre = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("area_trabajo_pkey", x => x.id_area_trab);
                    table.UniqueConstraint("uq_area_trabajo_nombre", x => x.area_trab_nombre);
                });

            migrationBuilder.CreateTable(
                name: "categoria_area",
                columns: table => new
                {
                    id_categoria = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    nombre_area = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    codigo_prefijo = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("categoria_area_pkey", x => x.id_categoria);
                    table.UniqueConstraint("uq_categoria_area_nombre_prefijo", x => new { x.nombre_area, x.codigo_prefijo });
                });

            migrationBuilder.CreateTable(
                name: "estado_prestamo",
                columns: table => new
                {
                    id_estado = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    es_pres_desc = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("estado_prestamo_pkey", x => x.id_estado);
                    table.UniqueConstraint("uq_estado_prestamo_desc", x => x.es_pres_desc);
                });

            migrationBuilder.CreateTable(
                name: "medida",
                columns: table => new
                {
                    id_unidad = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    med_nombre = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("medida_pkey", x => x.id_unidad);
                    table.UniqueConstraint("uq_medida_nombre", x => x.med_nombre);
                });

            migrationBuilder.CreateTable(
                name: "talla",
                columns: table => new
                {
                    id_talla = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    talla_nombre = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("talla_pkey", x => x.id_talla);
                    table.UniqueConstraint("uq_talla_nombre", x => x.talla_nombre);
                });

            migrationBuilder.CreateTable(
                name: "auditoria",
                columns: table => new
                {
                    id_auditoria = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_admin = table.Column<int>(type: "integer", nullable: true),
                    accion = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    entidad = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    id_entidad = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    datos_antes = table.Column<string>(type: "jsonb", nullable: true),
                    datos_despues = table.Column<string>(type: "jsonb", nullable: true),
                    fecha_hora = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    direccion_ip = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                    equipo = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("auditoria_pkey", x => x.id_auditoria);
                    table.ForeignKey(
                        name: "auditoria_id_admin_fkey",
                        column: x => x.id_admin,
                        principalTable: "administracion",
                        principalColumn: "id_admin",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "configuracion",
                columns: table => new
                {
                    clave = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    valor = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    descripcion = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    id_admin_modifica = table.Column<int>(type: "integer", nullable: true),
                    fecha_hora = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("configuracion_pkey", x => x.clave);
                    table.ForeignKey(
                        name: "configuracion_id_admin_modifica_fkey",
                        column: x => x.id_admin_modifica,
                        principalTable: "administracion",
                        principalColumn: "id_admin",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "importacion",
                columns: table => new
                {
                    id_importacion = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    nombre_archivo = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    fecha_hora = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    id_admin = table.Column<int>(type: "integer", nullable: true),
                    filas_totales = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    filas_ok = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    filas_error = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    detalle_errores = table.Column<string>(type: "jsonb", nullable: true),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValueSql: "'COMPLETADA'")
                },
                constraints: table =>
                {
                    table.PrimaryKey("importacion_pkey", x => x.id_importacion);
                    table.CheckConstraint("ck_importacion_estado", "estado IN ('COMPLETADA', 'CON_ERRORES', 'FALLIDA')");
                    table.CheckConstraint("importacion_filas_error_check", "filas_error >= 0");
                    table.CheckConstraint("importacion_filas_ok_check", "filas_ok >= 0");
                    table.CheckConstraint("importacion_filas_totales_check", "filas_totales >= 0");
                    table.ForeignKey(
                        name: "importacion_id_admin_fkey",
                        column: x => x.id_admin,
                        principalTable: "administracion",
                        principalColumn: "id_admin",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "respaldo",
                columns: table => new
                {
                    id_respaldo = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    numero = table.Column<int>(type: "integer", nullable: false),
                    nombre_archivo = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    ruta = table.Column<string>(type: "text", nullable: false),
                    fecha_hora = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    tamano_bytes = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    id_admin = table.Column<int>(type: "integer", nullable: true),
                    verificado = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("respaldo_pkey", x => x.id_respaldo);
                    table.UniqueConstraint("uq_respaldo_nombre", x => x.nombre_archivo);
                    table.UniqueConstraint("uq_respaldo_numero", x => x.numero);
                    table.CheckConstraint("respaldo_tamano_bytes_check", "tamano_bytes >= 0");
                    table.ForeignKey(
                        name: "respaldo_id_admin_fkey",
                        column: x => x.id_admin,
                        principalTable: "administracion",
                        principalColumn: "id_admin",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "sesion_usuario",
                columns: table => new
                {
                    id_sesion = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    id_admin = table.Column<int>(type: "integer", nullable: false),
                    token_hash = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    equipo = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    direccion_ip = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                    fecha_inicio = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    ultima_actividad = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    fecha_fin = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValueSql: "'ACTIVA'")
                },
                constraints: table =>
                {
                    table.PrimaryKey("sesion_usuario_pkey", x => x.id_sesion);
                    table.UniqueConstraint("uq_sesion_usuario_token", x => x.token_hash);
                    table.CheckConstraint("ck_sesion_usuario_estado", "estado IN ('ACTIVA', 'CERRADA', 'REVOCADA')");
                    table.ForeignKey(
                        name: "sesion_usuario_id_admin_fkey",
                        column: x => x.id_admin,
                        principalTable: "administracion",
                        principalColumn: "id_admin",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "proveedor",
                columns: table => new
                {
                    id_proveedor = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_area_prov = table.Column<int>(type: "integer", nullable: false),
                    codigo_proveedor = table.Column<string>(type: "character varying(13)", maxLength: 13, nullable: false),
                    prov_nombre = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    prov_telefono = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    correo_contacto = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    descripcion = table.Column<string>(type: "text", nullable: true),
                    lead_time_dias = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("proveedor_pkey", x => x.id_proveedor);
                    table.UniqueConstraint("uq_proveedor_codigo", x => x.codigo_proveedor);
                    table.CheckConstraint("proveedor_lead_time_dias_check", "lead_time_dias IS NULL OR lead_time_dias >= 0");
                    table.ForeignKey(
                        name: "proveedor_id_area_prov_fkey",
                        column: x => x.id_area_prov,
                        principalTable: "area_prov",
                        principalColumn: "id_area_prov",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "trabajadores",
                columns: table => new
                {
                    id_trabajador = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_area_trab = table.Column<int>(type: "integer", nullable: false),
                    identificacion = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    trab_nombres = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    contacto = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    trab_estado = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("trabajadores_pkey", x => x.id_trabajador);
                    table.UniqueConstraint("uq_trabajadores_identificacion", x => x.identificacion);
                    table.ForeignKey(
                        name: "trabajadores_id_area_trab_fkey",
                        column: x => x.id_area_trab,
                        principalTable: "area_trabajo",
                        principalColumn: "id_area_trab",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "producto",
                columns: table => new
                {
                    codigo_barras = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    id_categoria = table.Column<int>(type: "integer", nullable: false),
                    prod_nombre = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    tipo = table.Column<bool>(type: "boolean", nullable: false),
                    marca = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    modelo = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    serie = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    cantidad_actual = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false, defaultValueSql: "0"),
                    stock_minimo = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false, defaultValueSql: "0"),
                    estado_operativo = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false, defaultValueSql: "'BUENO'"),
                    imagen = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    lead_time_dias = table.Column<int>(type: "integer", nullable: true),
                    fecha_registro = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValueSql: "'DISPONIBLE'")
                },
                constraints: table =>
                {
                    table.PrimaryKey("producto_pkey", x => x.codigo_barras);
                    table.CheckConstraint("ck_producto_estado", "estado IN ('DISPONIBLE', 'PRESTADO', 'BAJA', 'MANTENIMIENTO')");
                    table.CheckConstraint("ck_producto_estado_operativo", "estado_operativo IN ('BUENO', 'REGULAR', 'MALO', 'FUERA_DE_SERVICIO')");
                    table.CheckConstraint("ck_producto_tipo", "tipo IN (TRUE, FALSE)");
                    table.CheckConstraint("producto_cantidad_actual_check", "cantidad_actual >= 0");
                    table.CheckConstraint("producto_lead_time_dias_check", "lead_time_dias IS NULL OR lead_time_dias >= 0");
                    table.CheckConstraint("producto_stock_minimo_check", "stock_minimo >= 0");
                    table.ForeignKey(
                        name: "producto_id_categoria_fkey",
                        column: x => x.id_categoria,
                        principalTable: "categoria_area",
                        principalColumn: "id_categoria",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "compra",
                columns: table => new
                {
                    id_compra = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_admin = table.Column<int>(type: "integer", nullable: false),
                    id_proveedor = table.Column<int>(type: "integer", nullable: false),
                    comp_monto = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    id_autoriza = table.Column<int>(type: "integer", nullable: true),
                    estado_compra = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValueSql: "'PENDIENTE'"),
                    fecha_hora_solicitud = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    fecha_hora_autorizacion = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    motivo_rechazo = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("compra_pkey", x => x.id_compra);
                    table.CheckConstraint("ck_compra_estado", "estado_compra IN ('PENDIENTE', 'APROBADA', 'RECHAZADA', 'ANULADA')");
                    table.CheckConstraint("compra_comp_monto_check", "comp_monto >= 0");
                    table.ForeignKey(
                        name: "compra_id_admin_fkey",
                        column: x => x.id_admin,
                        principalTable: "administracion",
                        principalColumn: "id_admin",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "compra_id_autoriza_fkey",
                        column: x => x.id_autoriza,
                        principalTable: "administracion",
                        principalColumn: "id_admin",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "compra_id_proveedor_fkey",
                        column: x => x.id_proveedor,
                        principalTable: "proveedor",
                        principalColumn: "id_proveedor",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "movimiento",
                columns: table => new
                {
                    id_movimiento = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_admin = table.Column<int>(type: "integer", nullable: false),
                    id_trabajador = table.Column<int>(type: "integer", nullable: false),
                    tipo_movimiento = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValueSql: "'SALIDA'"),
                    mov_cantidad = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false, defaultValueSql: "0"),
                    fecha_hora = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    id_autoriza = table.Column<int>(type: "integer", nullable: true),
                    estado_aprobacion = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValueSql: "'PENDIENTE'"),
                    fecha_hora_solicitud = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    fecha_hora_autorizacion = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    motivo_rechazo = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("movimiento_pkey", x => x.id_movimiento);
                    table.CheckConstraint("ck_movimiento_estado", "estado_aprobacion IN ('PENDIENTE', 'APROBADA', 'RECHAZADA')");
                    table.CheckConstraint("ck_movimiento_tipo", "tipo_movimiento IN ('SALIDA', 'REPOSICION')");
                    table.CheckConstraint("movimiento_mov_cantidad_check", "mov_cantidad >= 0");
                    table.ForeignKey(
                        name: "movimiento_id_admin_fkey",
                        column: x => x.id_admin,
                        principalTable: "administracion",
                        principalColumn: "id_admin",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "movimiento_id_autoriza_fkey",
                        column: x => x.id_autoriza,
                        principalTable: "administracion",
                        principalColumn: "id_admin",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "movimiento_id_trabajador_fkey",
                        column: x => x.id_trabajador,
                        principalTable: "trabajadores",
                        principalColumn: "id_trabajador",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "prestamo",
                columns: table => new
                {
                    id_prestamo = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_trabajador = table.Column<int>(type: "integer", nullable: false),
                    id_admin = table.Column<int>(type: "integer", nullable: false),
                    id_estado = table.Column<int>(type: "integer", nullable: false),
                    fecha_hora_salida = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    fecha_hora_limite = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    fecha_hora_devolucion = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    id_autoriza = table.Column<int>(type: "integer", nullable: true),
                    estado_aprobacion = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValueSql: "'PENDIENTE'"),
                    fecha_hora_solicitud = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    fecha_hora_autorizacion = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    motivo_rechazo = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("prestamo_pkey", x => x.id_prestamo);
                    table.CheckConstraint("ck_prestamo_estado", "estado_aprobacion IN ('PENDIENTE', 'APROBADA', 'RECHAZADA')");
                    table.ForeignKey(
                        name: "prestamo_id_admin_fkey",
                        column: x => x.id_admin,
                        principalTable: "administracion",
                        principalColumn: "id_admin",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "prestamo_id_autoriza_fkey",
                        column: x => x.id_autoriza,
                        principalTable: "administracion",
                        principalColumn: "id_admin",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "prestamo_id_estado_fkey",
                        column: x => x.id_estado,
                        principalTable: "estado_prestamo",
                        principalColumn: "id_estado",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "prestamo_id_trabajador_fkey",
                        column: x => x.id_trabajador,
                        principalTable: "trabajadores",
                        principalColumn: "id_trabajador",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "baja",
                columns: table => new
                {
                    id_baja = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_admin = table.Column<int>(type: "integer", nullable: false),
                    codigo_barras = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    codigo_barras_snapshot = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    nombre_producto_snapshot = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    fecha_registro_producto = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    motivo = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    justificacion = table.Column<string>(type: "text", nullable: true),
                    fecha_baja = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    tipo_baja = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    id_autoriza = table.Column<int>(type: "integer", nullable: true),
                    estado_aprobacion = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValueSql: "'PENDIENTE'"),
                    fecha_hora_solicitud = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    fecha_hora_autorizacion = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    motivo_rechazo = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("baja_pkey", x => x.id_baja);
                    table.CheckConstraint("ck_baja_estado", "estado_aprobacion IN ('PENDIENTE', 'APROBADA', 'RECHAZADA')");
                    table.CheckConstraint("ck_baja_fisica_sin_producto", "tipo_baja <> 'FISICA' OR codigo_barras IS NULL");
                    table.CheckConstraint("ck_baja_logica_con_producto", "tipo_baja <> 'LOGICA' OR codigo_barras IS NOT NULL");
                    table.CheckConstraint("ck_baja_tipo", "tipo_baja IN ('FISICA', 'LOGICA')");
                    table.ForeignKey(
                        name: "baja_codigo_barras_fkey",
                        column: x => x.codigo_barras,
                        principalTable: "producto",
                        principalColumn: "codigo_barras",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "baja_id_admin_fkey",
                        column: x => x.id_admin,
                        principalTable: "administracion",
                        principalColumn: "id_admin",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "baja_id_autoriza_fkey",
                        column: x => x.id_autoriza,
                        principalTable: "administracion",
                        principalColumn: "id_admin",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "fecha",
                columns: table => new
                {
                    id_fecha = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    codigo_barras = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    adquisicion = table.Column<DateOnly>(type: "date", nullable: false),
                    fabricacion = table.Column<DateOnly>(type: "date", nullable: true),
                    caducidad = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("fecha_pkey", x => x.id_fecha);
                    table.ForeignKey(
                        name: "fecha_codigo_barras_fkey",
                        column: x => x.codigo_barras,
                        principalTable: "producto",
                        principalColumn: "codigo_barras",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "medi_d_prod",
                columns: table => new
                {
                    id_unidad = table.Column<int>(type: "integer", nullable: false),
                    codigo_barras = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("medi_d_prod_pkey", x => new { x.id_unidad, x.codigo_barras });
                    table.ForeignKey(
                        name: "medi_d_prod_codigo_barras_fkey",
                        column: x => x.codigo_barras,
                        principalTable: "producto",
                        principalColumn: "codigo_barras",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "medi_d_prod_id_unidad_fkey",
                        column: x => x.id_unidad,
                        principalTable: "medida",
                        principalColumn: "id_unidad",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "produ_cod_prov",
                columns: table => new
                {
                    codigo_barras_prov = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    codigo_barras = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("produ_cod_prov_pkey", x => x.codigo_barras_prov);
                    table.ForeignKey(
                        name: "produ_cod_prov_codigo_barras_fkey",
                        column: x => x.codigo_barras,
                        principalTable: "producto",
                        principalColumn: "codigo_barras",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "talla_producto",
                columns: table => new
                {
                    id_talla = table.Column<int>(type: "integer", nullable: false),
                    codigo_barras = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    cantidad_talla = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("talla_producto_pkey", x => new { x.id_talla, x.codigo_barras });
                    table.CheckConstraint("talla_producto_cantidad_talla_check", "cantidad_talla > 0");
                    table.ForeignKey(
                        name: "talla_producto_codigo_barras_fkey",
                        column: x => x.codigo_barras,
                        principalTable: "producto",
                        principalColumn: "codigo_barras",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "talla_producto_id_talla_fkey",
                        column: x => x.id_talla,
                        principalTable: "talla",
                        principalColumn: "id_talla",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "detalle_compra",
                columns: table => new
                {
                    id_detalle = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_compra = table.Column<int>(type: "integer", nullable: false),
                    codigo_barras = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    det_comp_cantidad = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    precio_unitario = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    det_comp_monto = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("detalle_compra_pkey", x => x.id_detalle);
                    table.CheckConstraint("ck_detalle_compra_monto", "abs(det_comp_monto - (det_comp_cantidad * precio_unitario)) <= 0.01");
                    table.CheckConstraint("detalle_compra_det_comp_cantidad_check", "det_comp_cantidad > 0");
                    table.CheckConstraint("detalle_compra_det_comp_monto_check", "det_comp_monto >= 0");
                    table.CheckConstraint("detalle_compra_precio_unitario_check", "precio_unitario >= 0");
                    table.ForeignKey(
                        name: "detalle_compra_codigo_barras_fkey",
                        column: x => x.codigo_barras,
                        principalTable: "producto",
                        principalColumn: "codigo_barras",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "detalle_compra_id_compra_fkey",
                        column: x => x.id_compra,
                        principalTable: "compra",
                        principalColumn: "id_compra",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "sal_d_prod",
                columns: table => new
                {
                    id_movimiento = table.Column<int>(type: "integer", nullable: false),
                    codigo_barras = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    cantidad = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("sal_d_prod_pkey", x => new { x.id_movimiento, x.codigo_barras });
                    table.CheckConstraint("sal_d_prod_cantidad_check", "cantidad > 0");
                    table.ForeignKey(
                        name: "sal_d_prod_codigo_barras_fkey",
                        column: x => x.codigo_barras,
                        principalTable: "producto",
                        principalColumn: "codigo_barras",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "sal_d_prod_id_movimiento_fkey",
                        column: x => x.id_movimiento,
                        principalTable: "movimiento",
                        principalColumn: "id_movimiento",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "documento",
                columns: table => new
                {
                    id_documento = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_movimiento = table.Column<int>(type: "integer", nullable: true),
                    id_prestamo = table.Column<int>(type: "integer", nullable: true),
                    nombre_archivo = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    ruta = table.Column<string>(type: "text", nullable: false),
                    estado_archivo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValueSql: "'DISPONIBLE'"),
                    fecha_verificacion = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    descripcion = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    fecha_registro = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    id_admin = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("documento_pkey", x => x.id_documento);
                    table.CheckConstraint("ck_documento_estado", "estado_archivo IN ('DISPONIBLE', 'NO_ENCONTRADO')");
                    table.CheckConstraint("ck_documento_un_padre", "((id_movimiento IS NOT NULL)::INTEGER + (id_prestamo IS NOT NULL)::INTEGER) = 1");
                    table.ForeignKey(
                        name: "documento_id_admin_fkey",
                        column: x => x.id_admin,
                        principalTable: "administracion",
                        principalColumn: "id_admin",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "documento_id_movimiento_fkey",
                        column: x => x.id_movimiento,
                        principalTable: "movimiento",
                        principalColumn: "id_movimiento",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "documento_id_prestamo_fkey",
                        column: x => x.id_prestamo,
                        principalTable: "prestamo",
                        principalColumn: "id_prestamo",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "prest_d_produc",
                columns: table => new
                {
                    id_prestamo = table.Column<int>(type: "integer", nullable: false),
                    codigo_barras = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    cantidad = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false, defaultValueSql: "1")
                },
                constraints: table =>
                {
                    table.PrimaryKey("prest_d_produc_pkey", x => new { x.id_prestamo, x.codigo_barras });
                    table.CheckConstraint("prest_d_produc_cantidad_check", "cantidad > 0");
                    table.ForeignKey(
                        name: "prest_d_produc_codigo_barras_fkey",
                        column: x => x.codigo_barras,
                        principalTable: "producto",
                        principalColumn: "codigo_barras",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "prest_d_produc_id_prestamo_fkey",
                        column: x => x.id_prestamo,
                        principalTable: "prestamo",
                        principalColumn: "id_prestamo",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ux_administracion_presidente",
                table: "administracion",
                column: "es_presidente",
                unique: true,
                filter: "es_presidente = TRUE");

            migrationBuilder.CreateIndex(
                name: "ix_auditoria_admin",
                table: "auditoria",
                column: "id_admin");

            migrationBuilder.CreateIndex(
                name: "ix_auditoria_entidad",
                table: "auditoria",
                column: "entidad");

            migrationBuilder.CreateIndex(
                name: "ix_auditoria_fecha",
                table: "auditoria",
                column: "fecha_hora");

            migrationBuilder.CreateIndex(
                name: "ix_baja_fecha",
                table: "baja",
                column: "fecha_baja");

            migrationBuilder.CreateIndex(
                name: "ix_baja_producto",
                table: "baja",
                column: "codigo_barras");

            migrationBuilder.CreateIndex(
                name: "ix_categoria_area_nombre",
                table: "categoria_area",
                column: "nombre_area");

            migrationBuilder.CreateIndex(
                name: "ix_categoria_area_prefijo",
                table: "categoria_area",
                column: "codigo_prefijo");

            migrationBuilder.CreateIndex(
                name: "ix_compra_estado",
                table: "compra",
                column: "estado_compra");

            migrationBuilder.CreateIndex(
                name: "ix_compra_fecha",
                table: "compra",
                column: "fecha");

            migrationBuilder.CreateIndex(
                name: "ix_compra_proveedor",
                table: "compra",
                column: "id_proveedor");

            migrationBuilder.CreateIndex(
                name: "ix_detalle_compra_compra",
                table: "detalle_compra",
                column: "id_compra");

            migrationBuilder.CreateIndex(
                name: "ix_detalle_compra_producto",
                table: "detalle_compra",
                column: "codigo_barras");

            migrationBuilder.CreateIndex(
                name: "ix_documento_movimiento",
                table: "documento",
                column: "id_movimiento");

            migrationBuilder.CreateIndex(
                name: "ix_documento_prestamo",
                table: "documento",
                column: "id_prestamo");

            migrationBuilder.CreateIndex(
                name: "ix_fecha_producto",
                table: "fecha",
                column: "codigo_barras");

            migrationBuilder.CreateIndex(
                name: "ix_movimiento_admin",
                table: "movimiento",
                column: "id_admin");

            migrationBuilder.CreateIndex(
                name: "ix_movimiento_estado",
                table: "movimiento",
                column: "estado_aprobacion");

            migrationBuilder.CreateIndex(
                name: "ix_movimiento_fecha",
                table: "movimiento",
                column: "fecha_hora");

            migrationBuilder.CreateIndex(
                name: "ix_movimiento_trabajador",
                table: "movimiento",
                column: "id_trabajador");

            migrationBuilder.CreateIndex(
                name: "ix_prestamo_aprobacion",
                table: "prestamo",
                column: "estado_aprobacion");

            migrationBuilder.CreateIndex(
                name: "ix_prestamo_estado",
                table: "prestamo",
                column: "id_estado");

            migrationBuilder.CreateIndex(
                name: "ix_prestamo_salida",
                table: "prestamo",
                column: "fecha_hora_salida");

            migrationBuilder.CreateIndex(
                name: "ix_prestamo_trabajador",
                table: "prestamo",
                column: "id_trabajador");

            migrationBuilder.CreateIndex(
                name: "ix_produ_cod_prov_producto",
                table: "produ_cod_prov",
                column: "codigo_barras");

            migrationBuilder.CreateIndex(
                name: "ix_producto_categoria",
                table: "producto",
                column: "id_categoria");

            migrationBuilder.CreateIndex(
                name: "ix_producto_estado",
                table: "producto",
                column: "estado");

            migrationBuilder.CreateIndex(
                name: "ix_producto_nombre",
                table: "producto",
                column: "prod_nombre");

            migrationBuilder.CreateIndex(
                name: "ix_proveedor_area",
                table: "proveedor",
                column: "id_area_prov");

            migrationBuilder.CreateIndex(
                name: "ix_sesion_usuario_admin",
                table: "sesion_usuario",
                column: "id_admin");

            migrationBuilder.CreateIndex(
                name: "ux_sesion_usuario_activa",
                table: "sesion_usuario",
                column: "id_admin",
                unique: true,
                filter: "estado = 'ACTIVA'");

            migrationBuilder.CreateIndex(
                name: "ix_trabajadores_area",
                table: "trabajadores",
                column: "id_area_trab");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "auditoria");

            migrationBuilder.DropTable(
                name: "baja");

            migrationBuilder.DropTable(
                name: "configuracion");

            migrationBuilder.DropTable(
                name: "detalle_compra");

            migrationBuilder.DropTable(
                name: "documento");

            migrationBuilder.DropTable(
                name: "fecha");

            migrationBuilder.DropTable(
                name: "importacion");

            migrationBuilder.DropTable(
                name: "medi_d_prod");

            migrationBuilder.DropTable(
                name: "prest_d_produc");

            migrationBuilder.DropTable(
                name: "produ_cod_prov");

            migrationBuilder.DropTable(
                name: "respaldo");

            migrationBuilder.DropTable(
                name: "sal_d_prod");

            migrationBuilder.DropTable(
                name: "sesion_usuario");

            migrationBuilder.DropTable(
                name: "talla_producto");

            migrationBuilder.DropTable(
                name: "compra");

            migrationBuilder.DropTable(
                name: "medida");

            migrationBuilder.DropTable(
                name: "prestamo");

            migrationBuilder.DropTable(
                name: "movimiento");

            migrationBuilder.DropTable(
                name: "producto");

            migrationBuilder.DropTable(
                name: "talla");

            migrationBuilder.DropTable(
                name: "proveedor");

            migrationBuilder.DropTable(
                name: "estado_prestamo");

            migrationBuilder.DropTable(
                name: "administracion");

            migrationBuilder.DropTable(
                name: "trabajadores");

            migrationBuilder.DropTable(
                name: "categoria_area");

            migrationBuilder.DropTable(
                name: "area_prov");

            migrationBuilder.DropTable(
                name: "area_trabajo");
        }
    }
}
