using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ApiConecsia.Services;
using ApiConecsia.Services.Notificaciones;
using ConecsIA.Application.Interfaces;
using ConecsIA.Tests.Infraestructura;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace ConecsIA.Tests;

/// <summary>
/// Motor centralizado de alertas y notificaciones (RF-21/RF-22, ADR-038) contra PostgreSQL real. El proceso de fondo del outbox y
/// el programador se desactivan y se ejecutan a mano para que cada paso sea determinista.
/// </summary>
public sealed class NotificacionesTests(ApiFactory api) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private sealed class CorreoFalso : IEnviadorCorreo
    {
        private readonly List<MensajeCorreo> _enviados = [];
        public bool Fallar { get; set; }
        public bool Configurado => true;
        public Task EnviarAsync(string destinatario, string asunto, string cuerpoTexto, string cuerpoHtml, CancellationToken cancellationToken = default) =>
            EnviarAsync(new MensajeCorreo(destinatario, asunto, cuerpoTexto, cuerpoHtml), cancellationToken);
        public Task EnviarAsync(MensajeCorreo mensaje, CancellationToken cancellationToken = default) => EnviarConRespuestaAsync(mensaje, cancellationToken);
        public Task<string?> EnviarConRespuestaAsync(MensajeCorreo mensaje, CancellationToken cancellationToken = default)
        {
            if (Fallar) throw new InvalidOperationException("Servidor SMTP no disponible (simulado).");
            lock (_enviados) _enviados.Add(mensaje);
            return Task.FromResult<string?>("250 2.0.0 OK simulado");
        }
        public List<MensajeCorreo> Copia() { lock (_enviados) return [.. _enviados]; }
    }

    private readonly CorreoFalso _correo = new();
    private WebApplicationFactory<Program>? _host;
    private int _orgA, _orgB, _sede1, _sede2, _area1, _area2, _punto1, _tipoPersona, _cc, _categoria, _categoriaAuto, _membresiaAdmin;
    private int _usrAdmin, _usrAut1, _usrAut2, _usrSeguridad;
    private string _sufijo = "";
    private static string EnDias(int dias) => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(dias).ToString("yyyy-MM-dd");

    public async Task InitializeAsync()
    {
        _sufijo = Guid.NewGuid().ToString("N")[..8];
        _orgA = await api.CrearOrganizacionAsync($"Org Notif A {_sufijo}");
        _orgB = await api.CrearOrganizacionAsync($"Org Notif B {_sufijo}");
        var ciudad = await api.ScalarAsync<int>("SELECT min(id_ciudad) FROM ciudad");
        _sede1 = await api.ScalarAsync<int>("INSERT INTO sede (id_organizacion, id_ciudad, nombre, zona_horaria, activo) VALUES (@p0, @p1, 'Sede Norte', 'UTC', true) RETURNING id_sede", _orgA, ciudad);
        _sede2 = await api.ScalarAsync<int>("INSERT INTO sede (id_organizacion, id_ciudad, nombre, zona_horaria, activo) VALUES (@p0, @p1, 'Sede Sur', 'UTC', true) RETURNING id_sede", _orgA, ciudad);
        _area1 = await api.ScalarAsync<int>("INSERT INTO area (id_organizacion, id_sede, nombre, es_comun_zona_empresarial, activo) VALUES (@p0, @p1, 'Gerencia', false, true) RETURNING id_area", _orgA, _sede1);
        _area2 = await api.ScalarAsync<int>("INSERT INTO area (id_organizacion, id_sede, nombre, es_comun_zona_empresarial, activo) VALUES (@p0, @p1, 'Bodega', false, true) RETURNING id_area", _orgA, _sede2);
        _punto1 = await api.ScalarAsync<int>("INSERT INTO punto_acceso (id_organizacion, id_sede, nombre, modo_acceso, activo, creado_en) VALUES (@p0, @p1, 'Recepción', 'Ambos', true, now()) RETURNING id_punto_acceso", _orgA, _sede1);

        // Administrador: gestiona todo, configura notificaciones y es el anfitrión de los registros.
        var rolAdmin = await api.CrearRolAsync(_orgA, "Administrador");
        foreach (var m in new[] { "personas", "control_accesos", "registro", "autorizaciones", "alertas", "config_notificaciones" }) await api.AsignarModuloAsync(_orgA, rolAdmin, m);
        _usrAdmin = await api.CrearUsuarioAsync(Correo("admin"), _orgA, rolAdmin);
        _membresiaAdmin = await Membresia(_usrAdmin);
        // Autorizadores por sede (permiso Autorizaciones·Editar, alcance distinto): el destinatario se decide por permiso + alcance.
        var rolAut = await api.CrearRolAsync(_orgA, "Autorizador");
        await api.AsignarModuloAsync(_orgA, rolAut, "autorizaciones");
        await api.AsignarModuloAsync(_orgA, rolAut, "control_accesos", consultar: true, anadir: false, editar: false);
        _usrAut1 = await api.CrearUsuarioAsync(Correo("aut1"), _orgA, rolAut);
        _usrAut2 = await api.CrearUsuarioAsync(Correo("aut2"), _orgA, rolAut);
        await api.EjecutarAsync("INSERT INTO membresia_sede (id_organizacion, id_membresia, id_sede) VALUES (@p0, @p1, @p2)", _orgA, await Membresia(_usrAut1), _sede1);
        await api.EjecutarAsync("INSERT INTO membresia_sede (id_organizacion, id_membresia, id_sede) VALUES (@p0, @p1, @p2)", _orgA, await Membresia(_usrAut2), _sede2);
        // Registrador sin permiso de decidir ni de alertas: crea los registros (es el actor y el solicitante).
        var rolGestor = await api.CrearRolAsync(_orgA, "Gestor");
        foreach (var m in new[] { "personas", "control_accesos", "registro" }) await api.AsignarModuloAsync(_orgA, rolGestor, m);
        await api.CrearUsuarioAsync(Correo("gestor"), _orgA, rolGestor);
        // Supervisor de seguridad: Alertas·Consultar/Editar, recibe los eventos de seguridad.
        var rolSeg = await api.CrearRolAsync(_orgA, "Seguridad");
        await api.AsignarModuloAsync(_orgA, rolSeg, "alertas");
        await api.AsignarModuloAsync(_orgA, rolSeg, "registro");
        _usrSeguridad = await api.CrearUsuarioAsync(Correo("seguridad"), _orgA, rolSeg);
        // Solo consulta de alertas: no puede revisar ni cerrar.
        var rolLector = await api.CrearRolAsync(_orgA, "Lector");
        await api.AsignarModuloAsync(_orgA, rolLector, "alertas", consultar: true, anadir: false, editar: false);
        await api.CrearUsuarioAsync(Correo("lector"), _orgA, rolLector);

        var rolB = await api.CrearRolAsync(_orgB, "Admin B");
        foreach (var m in new[] { "personas", "control_accesos", "autorizaciones", "alertas", "config_notificaciones" }) await api.AsignarModuloAsync(_orgB, rolB, m);
        await api.CrearUsuarioAsync(Correo("adminb"), _orgB, rolB);

        _cc = await api.ScalarAsync<int>("SELECT id_tipo_documento FROM tipo_documento WHERE codigo = 'CC'");
        _tipoPersona = await api.ScalarAsync<int>("INSERT INTO tipo_persona (id_organizacion, nombre, activo) VALUES (@p0, 'Contratista', true) RETURNING id_tipo_persona", _orgA);
        _categoria = await Categoria("CONTRATISTA", "Contratista", "Seguridad");
        _categoriaAuto = await Categoria("PROVEEDOR", "Proveedor", "Automatico");
    }

    public async Task DisposeAsync()
    {
        if (_host is not null) await _host.DisposeAsync();
    }

    // ---------- Apoyo ----------

    private string Correo(string nombre) => $"{nombre}.{_sufijo}@ejemplo.test";

    private Task<int> Membresia(int idUsuario) => api.ScalarAsync<int>("SELECT id_membresia FROM membresia_organizacion WHERE id_usuario = @p0", idUsuario);

    private Task<int> Categoria(string codigo, string nombre, string flujo) =>
        api.ScalarAsync<int>("""
            INSERT INTO categoria_acceso (id_organizacion, codigo, nombre, flujo_aprobacion, modalidades_permitidas, exige_anfitrion, exige_motivo, permite_vehiculos, permite_dispositivos, exige_invitacion, orden, activo, creado_en)
            VALUES (@p0, @p1, @p2, @p3, '{Unica,Diaria,Temporal}'::text[], true, true, true, true, false, 0, true, now()) RETURNING id_categoria_acceso
            """, _orgA, codigo, nombre, flujo);

    private WebApplicationFactory<Program> Host() => _host ??= api.WithWebHostBuilder(b =>
    {
        b.UseSetting("Outbox:Habilitado", "false");
        b.UseSetting("Outbox:MaximoIntentos", "2");
        b.UseSetting("Notificaciones:Habilitado", "false");
        b.UseSetting("Sesion:UrlFrontend", "http://localhost:5173");
        b.ConfigureTestServices(s => s.AddSingleton<IEnviadorCorreo>(_correo));
    });

    private async Task<HttpClient> ClienteAsync(string nombre)
    {
        var cliente = Host().CreateClient();
        var login = await cliente.PostAsJsonAsync("/api/auth/login", new { correo = Correo(nombre), password = ApiFactory.Contrasena });
        Assert.True(login.IsSuccessStatusCode, await login.Content.ReadAsStringAsync());
        var cuerpo = await login.Content.ReadFromJsonAsync<JsonElement>();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", cuerpo.GetProperty("accessToken").GetString());
        return cliente;
    }

    private static async Task<JsonElement> Leer(HttpResponseMessage r, HttpStatusCode esperado)
    {
        var cuerpo = await r.Content.ReadAsStringAsync();
        Assert.True(esperado == r.StatusCode, $"Se esperaba {(int)esperado} y llegó {(int)r.StatusCode}: {cuerpo}");
        return cuerpo.Length == 0 ? default : JsonDocument.Parse(cuerpo).RootElement.Clone();
    }

    /// <summary>Vacía el outbox disponible (eventos y correos) con el mismo procesador del proceso de fondo.</summary>
    private async Task ProcesarAsync()
    {
        for (var i = 0; i < 20; i++)
        {
            await using var scope = Host().Services.CreateAsyncScope();
            if (await scope.ServiceProvider.GetRequiredService<ProcesadorOutboxLote>().ProcesarAsync(default) == 0) return;
        }
    }

    private async Task<int> ProgramadorAsync()
    {
        await using var scope = Host().Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ProgramadorNotificacionesLote>().EjecutarAsync(DateTime.UtcNow, default);
    }

    private async Task<int> PersonaAsync(HttpClient cliente, string nombres = "Laura")
    {
        var persona = await Leer(await cliente.PostAsJsonAsync("/api/personas", new
        {
            idTipoPersona = _tipoPersona, idTipoDocumento = _cc, numeroDocumento = Random.Shared.NextInt64(1_000_000_000, 9_999_999_999).ToString(),
            nombres, apellidos = $"Gómez {_sufijo}", correo = $"persona.{Guid.NewGuid():N}@ejemplo.test",
        }), HttpStatusCode.Created);
        return persona.GetProperty("idPersona").GetInt32();
    }

    private async Task<int> RegistroAsync(HttpClient cliente, int? categoria = null, int? sede = null, string nombres = "Laura")
    {
        var persona = await PersonaAsync(cliente, nombres);
        var r = await Leer(await cliente.PostAsJsonAsync("/api/accesos", new
        {
            idPersona = persona, idCategoriaAcceso = categoria ?? _categoria, idSede = sede ?? _sede1, idArea = (sede ?? _sede1) == _sede1 ? _area1 : _area2,
            idMembresiaResponsable = _membresiaAdmin, modalidad = "Temporal", fechaInicio = EnDias(0), horaInicio = "00:00:00", fechaFin = EnDias(1), horaFin = "23:59:00",
            motivo = "Mantenimiento",
        }), HttpStatusCode.Created);
        return r.GetProperty("idAutorizacion").GetInt32();
    }

    private Task<long> Cantidad(string sql, params object[] p) => api.ScalarAsync<long>(sql, p);

    private async Task<string> DiagnosticoAsync() =>
        await api.ScalarAsync<string>("SELECT string_agg(id_envio || ':' || codigo_evento || ':' || estado || ':' || coalesce(ultimo_error,'') || ':' || destino, ' | ') FROM envio_correo") + " || outbox: "
        + await api.ScalarAsync<string>("SELECT string_agg(tipo || ':' || estado || ':' || coalesce(ultimo_error,''), ' | ') FROM outbox WHERE tipo LIKE 'notificaciones%' AND estado <> 'Procesado'")
        + " || correos: " + string.Join(" | ", _correo.Copia().Select(x => x.Destinatario + ":" + x.Asunto));

    private Task<long> NotificacionesDe(int idUsuario, string codigo) =>
        Cantidad("SELECT count(*) FROM notificacion WHERE id_usuario = @p0 AND codigo_evento = @p1", idUsuario, codigo);

    private async Task<JsonElement> ConfigAsync(HttpClient admin, string codigo) =>
        (await Leer(await admin.GetAsync("/api/notificaciones/configuracion/eventos"), HttpStatusCode.OK)).EnumerateArray()
            .Single(x => x.GetProperty("evento").GetProperty("codigo").GetString() == codigo);

    private async Task GuardarConfigAsync(HttpClient admin, string codigo, Func<Dictionary<string, object?>, Dictionary<string, object?>> cambiar, HttpStatusCode esperado = HttpStatusCode.OK)
    {
        var actual = await ConfigAsync(admin, codigo);
        var cuerpo = new Dictionary<string, object?>
        {
            ["activo"] = actual.GetProperty("activo").GetBoolean(), ["alertaInterna"] = actual.GetProperty("alertaInterna").GetBoolean(),
            ["correo"] = actual.GetProperty("correo").GetBoolean(), ["prioridad"] = actual.GetProperty("prioridad").GetString(),
            ["reglas"] = JsonSerializer.Deserialize<object>(actual.GetProperty("reglas").GetRawText()),
            ["umbralMinutos"] = null, ["recordatorioMinutos"] = null, ["maximoRecordatorios"] = null, ["agruparMinutos"] = null, ["idPlantilla"] = null,
            ["version"] = actual.GetProperty("version").GetInt32(),
        };
        await Leer(await admin.PutAsJsonAsync($"/api/notificaciones/configuracion/eventos/{codigo}", cambiar(cuerpo)), esperado);
    }

    // ---------- Motor: eventos, alertas y destinatarios ----------

    [Fact]
    public async Task Una_solicitud_pendiente_genera_una_alerta_y_notifica_por_permiso_y_alcance_de_sede_sin_depender_del_perfil()
    {
        var gestor = await ClienteAsync("gestor");
        var id = await RegistroAsync(gestor);
        // El evento existe desde el commit del registro, antes de procesarse.
        Assert.Equal("Pendiente", await api.ScalarAsync<string>("SELECT estado FROM evento_notificacion WHERE codigo_evento = 'autorizacion.solicitada' AND id_autorizacion = @p0", id));
        await ProcesarAsync();

        Assert.Equal("Procesado", await api.ScalarAsync<string>("SELECT estado FROM evento_notificacion WHERE codigo_evento = 'autorizacion.solicitada' AND id_autorizacion = @p0", id));
        Assert.Equal(1, await Cantidad("SELECT count(*) FROM alerta WHERE tipo_alerta = 'autorizacion.solicitada' AND id_autorizacion = @p0 AND estado = 'Nueva'", id));
        // Autorizador con la sede en su alcance: sí. Autorizador de otra sede: no. Responsable del registro: sí. Actor (gestor): no.
        Assert.Equal(1, await NotificacionesDe(_usrAut1, "autorizacion.solicitada"));
        Assert.Equal(0, await NotificacionesDe(_usrAut2, "autorizacion.solicitada"));
        Assert.Equal(1, await NotificacionesDe(_usrAdmin, "autorizacion.solicitada"));
        // Correo desactivado por defecto: no se crea ningún envío.
        Assert.Equal(0, await Cantidad("SELECT count(*) FROM envio_correo WHERE codigo_evento = 'autorizacion.solicitada'"));

        var aut1 = await ClienteAsync("aut1");
        var bandeja = await Leer(await aut1.GetAsync("/api/notificaciones"), HttpStatusCode.OK);
        var item = bandeja.GetProperty("items").EnumerateArray().First(x => x.GetProperty("codigoEvento").GetString() == "autorizacion.solicitada");
        Assert.Contains("Laura", item.GetProperty("mensaje").GetString());
        Assert.StartsWith("/alertas?alerta=", item.GetProperty("enlace").GetString());
        Assert.True(bandeja.GetProperty("noLeidas").GetInt32() >= 1);
    }

    [Fact]
    public async Task Publicar_y_procesar_dos_veces_el_mismo_evento_no_duplica_alertas_ni_comunicaciones()
    {
        var gestor = await ClienteAsync("gestor");
        var id = await RegistroAsync(gestor);
        await using (var scope = Host().Services.CreateAsyncScope())
        {
            var publicador = scope.ServiceProvider.GetRequiredService<PublicadorEventos>();
            var repetido = new EventoNegocio(_orgA, CodigosEvento.AutorizacionSolicitada, id.ToString()) { IdSede = _sede1, IdAutorizacion = id, Entidad = "Autorizacion", IdEntidad = id.ToString() };
            Assert.False(await publicador.PublicarAsync(repetido, default));
        }
        await ProcesarAsync();
        var idEvento = await api.ScalarAsync<long>("SELECT id_evento FROM evento_notificacion WHERE codigo_evento = 'autorizacion.solicitada' AND id_autorizacion = @p0", id);
        await using (var scope = Host().Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<MotorNotificaciones>().ProcesarEventoAsync(_orgA, idEvento, default);

        Assert.Equal(1, await Cantidad("SELECT count(*) FROM evento_notificacion WHERE codigo_evento = 'autorizacion.solicitada' AND id_autorizacion = @p0", id));
        Assert.Equal(1, await Cantidad("SELECT count(*) FROM alerta WHERE id_evento = @p0", idEvento));
        Assert.Equal(1, await Cantidad("SELECT count(*) FROM notificacion_evento WHERE id_evento = @p0 AND id_usuario = @p1 AND canal = 'Interna'", idEvento, _usrAut1));
    }

    [Fact]
    public async Task Correo_configurable_por_organizacion_usa_plantilla_activa_con_datos_reales_y_registra_version_y_respuesta()
    {
        var admin = await ClienteAsync("admin");
        var plantilla = await Leer(await admin.PostAsJsonAsync("/api/notificaciones/configuracion/plantillas", new
        {
            nombre = "Solicitud para autorizadores", evento = "autorizacion.solicitada",
            asunto = "Nueva solicitud en {{sede}} · {{organizacion}}",
            cuerpo = "Hola,\n{{nombre_visitante}} ({{identificacion_visitante}}) necesita autorización para {{destino}}.\nEstado: {{estado_solicitud}}",
        }), HttpStatusCode.Created);
        var idPlantilla = plantilla.GetProperty("idPlantilla").GetInt32();
        Assert.False(plantilla.GetProperty("activo").GetBoolean());
        await Leer(await admin.PostAsync($"/api/notificaciones/configuracion/plantillas/{idPlantilla}/vista-previa", null), HttpStatusCode.OK);
        await Leer(await admin.PostAsync($"/api/notificaciones/configuracion/plantillas/{idPlantilla}/activar", null), HttpStatusCode.OK);
        await GuardarConfigAsync(admin, "autorizacion.solicitada", c => { c["correo"] = true; c["idPlantilla"] = idPlantilla; return c; });

        var gestor = await ClienteAsync("gestor");
        var id = await RegistroAsync(gestor, nombres: "Marta");
        await ProcesarAsync();

        Assert.True(_correo.Copia().Any(m => m.Destinatario == Correo("aut1") && m.Asunto.StartsWith("Nueva solicitud")), await DiagnosticoAsync());
        var correo = Assert.Single(_correo.Copia(), m => m.Destinatario == Correo("aut1") && m.Asunto.StartsWith("Nueva solicitud"));
        Assert.Equal($"Nueva solicitud en Sede Norte · Org Notif A {_sufijo}", correo.Asunto);
        Assert.Contains("Marta", correo.CuerpoHtml);
        Assert.Contains("Gerencia", correo.CuerpoTexto);
        Assert.Contains("http://localhost:5173/alertas?alerta=", correo.CuerpoTexto);
        Assert.DoesNotContain(_correo.Copia(), m => m.Destinatario == Correo("aut2") && m.Asunto.StartsWith("Nueva solicitud"));
        var envio = await api.ScalarAsync<string>(
            "SELECT s.estado || '|' || s.id_plantilla || '|' || s.version_plantilla || '|' || s.respuesta_proveedor FROM envio_correo s JOIN notificacion_evento v ON v.id_envio = s.id_envio JOIN evento_notificacion e ON e.id_evento = v.id_evento WHERE e.id_autorizacion = @p0 AND s.id_usuario = @p1",
            id, _usrAut1);
        Assert.Equal($"Enviado|{idPlantilla}|1|250 2.0.0 OK simulado", envio);
        Assert.Equal(1, await Cantidad("SELECT count(*) FROM envio_correo_intento i JOIN envio_correo s ON s.id_envio = i.id_envio JOIN notificacion_evento v ON v.id_envio = s.id_envio JOIN evento_notificacion e ON e.id_evento = v.id_evento WHERE e.id_autorizacion = @p0 AND s.id_usuario = @p1 AND i.resultado = 'Enviado'", id, _usrAut1));
        await GuardarConfigAsync(admin, "autorizacion.solicitada", c => { c["correo"] = false; c["idPlantilla"] = null; return c; });
    }

    [Fact]
    public async Task Una_falla_del_correo_no_afecta_la_operacion_queda_en_error_y_el_reintento_controlado_no_duplica()
    {
        var admin = await ClienteAsync("admin");
        await GuardarConfigAsync(admin, "autorizacion.rechazada", c => { c["correo"] = true; return c; });
        var gestor = await ClienteAsync("gestor");
        var id = await RegistroAsync(gestor, nombres: "Pedro");
        _correo.Fallar = true;
        // La operación principal se confirma aunque el correo no pueda salir.
        await Leer(await admin.PostAsJsonAsync($"/api/accesos/{id}/rechazar", new { motivo = "Documentación incompleta" }), HttpStatusCode.OK);
        await ProcesarAsync();
        // Outbox:MaximoIntentos = 2 → se fuerza el segundo intento ya vencido el backoff.
        await api.EjecutarAsync("UPDATE outbox SET disponible_en = now() WHERE tipo = 'notificaciones.correo' AND estado = 'Pendiente'");
        await ProcesarAsync();
        var idEnvio = await api.ScalarAsync<long>("SELECT s.id_envio FROM envio_correo s JOIN notificacion_evento v ON v.id_envio = s.id_envio JOIN evento_notificacion e ON e.id_evento = v.id_evento WHERE e.id_autorizacion = @p0 AND e.codigo_evento = 'autorizacion.rechazada' AND s.id_usuario = @p1", id, await api.ScalarAsync<int>("SELECT id_usuario FROM usuario WHERE correo = @p0", Correo("gestor")));
        Assert.True("Error" == await api.ScalarAsync<string>("SELECT estado FROM envio_correo WHERE id_envio = @p0", idEnvio), await DiagnosticoAsync());
        Assert.Equal(2, await Cantidad("SELECT count(*) FROM envio_correo_intento WHERE id_envio = @p0 AND resultado IN ('Reintentando','Error')", idEnvio));
        Assert.Equal("Rechazada", await api.ScalarAsync<string>("SELECT estado FROM autorizacion WHERE id_autorizacion = @p0", id));

        _correo.Fallar = false;
        await Leer(await admin.PostAsync($"/api/notificaciones/configuracion/envios/{idEnvio}/reintentar", null), HttpStatusCode.OK);
        await ProcesarAsync();
        Assert.Equal("Enviado", await api.ScalarAsync<string>("SELECT estado FROM envio_correo WHERE id_envio = @p0", idEnvio));
        Assert.Single(_correo.Copia(), m => m.Destinatario == Correo("gestor") && m.Asunto.Contains("rechazada"));
        // Un envío ya enviado no se reintenta (no hay duplicados).
        await Leer(await admin.PostAsync($"/api/notificaciones/configuracion/envios/{idEnvio}/reintentar", null), HttpStatusCode.Conflict);
        var detalle = await Leer(await admin.GetAsync($"/api/notificaciones/configuracion/envios/{idEnvio}"), HttpStatusCode.OK);
        Assert.Equal(3, detalle.GetProperty("intentos").GetArrayLength());
        await GuardarConfigAsync(admin, "autorizacion.rechazada", c => { c["correo"] = false; return c; });
    }

    [Fact]
    public async Task La_agrupacion_resume_en_una_notificacion_y_un_correo_sin_perder_cada_evento()
    {
        var admin = await ClienteAsync("admin");
        await GuardarConfigAsync(admin, "autorizacion.solicitada", c => { c["agruparMinutos"] = 30; c["correo"] = true; return c; });
        await api.EjecutarAsync("UPDATE notificacion SET leida_en = now() WHERE id_usuario = @p0", _usrAut1);
        var gestor = await ClienteAsync("gestor");
        var ids = new List<int>();
        for (var i = 0; i < 3; i++) { ids.Add(await RegistroAsync(gestor, nombres: $"Grupo{i}")); await ProcesarAsync(); }

        var idNotificacion = await api.ScalarAsync<long>("SELECT id_notificacion FROM notificacion WHERE id_usuario = @p0 AND codigo_evento = 'autorizacion.solicitada' AND leida_en IS NULL", _usrAut1);
        Assert.Equal(3, await api.ScalarAsync<int>("SELECT conteo FROM notificacion WHERE id_notificacion = @p0", idNotificacion));
        Assert.Equal(3, await Cantidad("SELECT count(*) FROM notificacion_evento WHERE id_notificacion = @p0", idNotificacion));
        Assert.Equal(3, await Cantidad("SELECT count(*) FROM alerta WHERE id_autorizacion = ANY(@p0) AND tipo_alerta = 'autorizacion.solicitada'", ids.ToArray()));
        var aut1 = await ClienteAsync("aut1");
        var eventos = await Leer(await aut1.GetAsync($"/api/notificaciones/{idNotificacion}/eventos"), HttpStatusCode.OK);
        Assert.Equal(3, eventos.GetArrayLength());
        // Un solo correo agrupado, aún programado para el fin de la ventana (no ha salido).
        var envio = await api.ScalarAsync<string>("SELECT estado || '|' || conteo FROM envio_correo WHERE id_usuario = @p0 AND codigo_evento = 'autorizacion.solicitada' AND programado_para > now()", _usrAut1);
        Assert.Equal("Pendiente|3", envio);
        // Al cumplirse la ventana sale uno solo; si se gestionó una, ya no se incluye.
        await Leer(await admin.PostAsJsonAsync($"/api/accesos/{ids[0]}/aprobar", new { motivo = (string?)null }), HttpStatusCode.OK);
        await api.EjecutarAsync("UPDATE outbox SET disponible_en = now() WHERE tipo = 'notificaciones.correo' AND estado = 'Pendiente'");
        await api.EjecutarAsync("UPDATE envio_correo SET programado_para = now() WHERE codigo_evento = 'autorizacion.solicitada' AND estado = 'Pendiente'");
        await ProcesarAsync();
        Assert.True(_correo.Copia().Any(m => m.Destinatario == Correo("aut1") && m.Asunto.StartsWith("2 eventos")), await DiagnosticoAsync());
        var agrupado = Assert.Single(_correo.Copia(), m => m.Destinatario == Correo("aut1") && m.Asunto.StartsWith("2 eventos"));
        Assert.Contains("Grupo1", agrupado.CuerpoTexto);
        Assert.DoesNotContain("Grupo0", agrupado.CuerpoTexto);
        await GuardarConfigAsync(admin, "autorizacion.solicitada", c => { c["agruparMinutos"] = null; c["correo"] = false; return c; });
    }

    // ---------- Ciclo de la alerta, lectura y auditoría ----------

    [Fact]
    public async Task La_alerta_transita_nueva_revisada_cerrada_con_seguimiento_auditado_sin_cambiar_el_registro()
    {
        var gestor = await ClienteAsync("gestor");
        var id = await RegistroAsync(gestor);
        await ProcesarAsync();
        var idAlerta = await api.ScalarAsync<int>("SELECT id_alerta FROM alerta WHERE tipo_alerta = 'autorizacion.solicitada' AND id_autorizacion = @p0", id);
        var lector = await ClienteAsync("lector");
        var admin = await ClienteAsync("admin");
        var aut1 = await ClienteAsync("aut1");

        // Lectura por destinatario: que uno la lea no cambia la del otro ni el estado de la alerta.
        await Leer(await aut1.GetAsync($"/api/alertas/{idAlerta}"), HttpStatusCode.OK);
        Assert.NotNull(await api.ScalarAsync<DateTime?>("SELECT leida_en FROM notificacion WHERE id_usuario = @p0 AND id_alerta = @p1", _usrAut1, idAlerta));
        Assert.Null(await api.ScalarAsync<DateTime?>("SELECT leida_en FROM notificacion WHERE id_usuario = @p0 AND id_alerta = @p1", _usrAdmin, idAlerta));
        Assert.Equal("Nueva", await api.ScalarAsync<string>("SELECT estado FROM alerta WHERE id_alerta = @p0", idAlerta));

        await Leer(await lector.PostAsJsonAsync($"/api/alertas/{idAlerta}/revisar", new { version = 1 }), HttpStatusCode.Forbidden);
        await Leer(await aut1.PostAsJsonAsync($"/api/alertas/{idAlerta}/revisar", new { version = 1 }), HttpStatusCode.Forbidden);
        await Leer(await admin.PostAsJsonAsync($"/api/alertas/{idAlerta}/revisar", new { version = 1, observacion = "En revisión" }), HttpStatusCode.OK);
        await Leer(await admin.PostAsJsonAsync($"/api/alertas/{idAlerta}/cerrar", new { version = 1, observacion = "x" }), HttpStatusCode.Conflict); // versión vieja
        await Leer(await admin.PostAsJsonAsync($"/api/alertas/{idAlerta}/cerrar", new { version = 2 }), HttpStatusCode.BadRequest); // sin observación
        await Leer(await admin.PostAsJsonAsync($"/api/alertas/{idAlerta}/cerrar", new { version = 2, observacion = "Atendida por seguridad" }), HttpStatusCode.OK);
        await Leer(await admin.PostAsJsonAsync($"/api/alertas/{idAlerta}/revisar", new { version = 3 }), HttpStatusCode.Conflict); // cerrada es terminal

        var detalle = await Leer(await admin.GetAsync($"/api/alertas/{idAlerta}"), HttpStatusCode.OK);
        var seguimiento = detalle.GetProperty("seguimiento").EnumerateArray().Select(x => $"{x.GetProperty("estadoAnterior").GetString()}>{x.GetProperty("estadoNuevo").GetString()}").ToList();
        Assert.Equal([">Nueva", "Nueva>Revisada", "Revisada>Cerrada"], seguimiento);
        Assert.Equal(Correo("admin"), detalle.GetProperty("alerta").GetProperty("cerradaPor").GetString());
        Assert.Contains(detalle.GetProperty("destinatarios").EnumerateArray(), x => x.GetProperty("idUsuario").GetInt32() == _usrAut1 && x.GetProperty("leidaEn").ValueKind != JsonValueKind.Null);
        Assert.Equal("Pendiente", detalle.GetProperty("estadoRegistro").GetString()); // cerrar la alerta no gestiona la solicitud
        Assert.Equal(2, await Cantidad("SELECT count(*) FROM auditoria WHERE entidad = 'Alerta' AND id_registro = @p0 AND accion IN ('RevisarAlerta','CerrarAlerta')", idAlerta.ToString()));
        // El seguimiento es inmutable en la base.
        await Assert.ThrowsAsync<PostgresException>(() => api.EjecutarAsync("UPDATE alerta_transicion SET observacion = 'cambio' WHERE id_alerta = @p0", idAlerta));
    }

    [Fact]
    public async Task Otra_organizacion_no_ve_alertas_ni_configuracion_y_su_configuracion_es_independiente()
    {
        var gestor = await ClienteAsync("gestor");
        var id = await RegistroAsync(gestor);
        await ProcesarAsync();
        var idAlerta = await api.ScalarAsync<int>("SELECT id_alerta FROM alerta WHERE tipo_alerta = 'autorizacion.solicitada' AND id_autorizacion = @p0", id);
        var adminB = await ClienteAsync("adminb");
        await Leer(await adminB.GetAsync($"/api/alertas/{idAlerta}"), HttpStatusCode.NotFound);
        await Leer(await adminB.PostAsJsonAsync($"/api/alertas/{idAlerta}/revisar", new { version = 1 }), HttpStatusCode.NotFound);
        var listaB = await Leer(await adminB.GetAsync("/api/alertas"), HttpStatusCode.OK);
        Assert.DoesNotContain(listaB.GetProperty("items").EnumerateArray(), x => x.GetProperty("idAlerta").GetInt32() == idAlerta);

        await GuardarConfigAsync(adminB, "visita.llegada", c => { c["activo"] = false; return c; });
        var admin = await ClienteAsync("admin");
        Assert.True((await ConfigAsync(admin, "visita.llegada")).GetProperty("activo").GetBoolean());
        Assert.False((await ConfigAsync(adminB, "visita.llegada")).GetProperty("activo").GetBoolean());
        // Un usuario sin el módulo de configuración no la consulta.
        await Leer(await gestor.GetAsync("/api/notificaciones/configuracion/eventos"), HttpStatusCode.Forbidden);
        // Un destinatario de otra organización no se puede configurar.
        var idAdminB = await api.ScalarAsync<int>("SELECT id_usuario FROM usuario WHERE correo = @p0", Correo("adminb"));
        await GuardarConfigAsync(admin, "visita.llegada", c => { c["reglas"] = new { responsable = true, usuarios = new[] { idAdminB } }; return c; }, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Los_eventos_obligatorios_de_seguridad_no_permiten_desactivar_la_alerta_interna()
    {
        var admin = await ClienteAsync("admin");
        await GuardarConfigAsync(admin, "ingreso.sin_autorizacion", c => { c["alertaInterna"] = false; return c; }, HttpStatusCode.BadRequest);
        await GuardarConfigAsync(admin, "ingreso.sin_autorizacion", c => { c["prioridad"] = "Critica"; c["correo"] = true; return c; });
        var config = await ConfigAsync(admin, "ingreso.sin_autorizacion");
        Assert.True(config.GetProperty("alertaInterna").GetBoolean());
        Assert.Equal("Critica", config.GetProperty("prioridad").GetString());
        await Leer(await admin.PostAsync("/api/notificaciones/configuracion/eventos/ingreso.sin_autorizacion/restablecer", null), HttpStatusCode.OK);
        Assert.Equal("Alta", (await ConfigAsync(admin, "ingreso.sin_autorizacion")).GetProperty("prioridad").GetString());
        Assert.True(await Cantidad("SELECT count(*) FROM auditoria WHERE entidad = 'EventoConfiguracion' AND id_registro = 'ingreso.sin_autorizacion'") >= 2);
    }

    [Fact]
    public async Task Las_plantillas_validan_variables_y_exigen_vista_previa_antes_de_activarse_y_versionan_cada_cambio()
    {
        var admin = await ClienteAsync("admin");
        await Leer(await admin.PostAsJsonAsync("/api/notificaciones/configuracion/plantillas", new { nombre = "Mala", evento = "visita.llegada", asunto = "Hola {{inventada}}", cuerpo = "x" }), HttpStatusCode.BadRequest);
        await Leer(await admin.PostAsJsonAsync("/api/notificaciones/configuracion/plantillas", new { nombre = "Sensible", evento = "visita.llegada", asunto = "{{identificacion_visitante}}", cuerpo = "x" }), HttpStatusCode.BadRequest);
        await Leer(await admin.PostAsJsonAsync("/api/notificaciones/configuracion/plantillas", new { nombre = "No disponible", evento = "visita.llegada", asunto = "Aviso", cuerpo = "{{objeto}}" }), HttpStatusCode.BadRequest);
        var borrador = await Leer(await admin.PostAsJsonAsync("/api/notificaciones/configuracion/plantillas/vista-previa", new { evento = "visita.llegada", asunto = "Llegó {{nombre_visitante}}", cuerpo = "A las {{hora_llegada}}" }), HttpStatusCode.OK);
        Assert.Equal("Llegó Laura Gómez", borrador.GetProperty("asunto").GetString());
        Assert.Empty(borrador.GetProperty("errores").EnumerateArray());

        var p = await Leer(await admin.PostAsJsonAsync("/api/notificaciones/configuracion/plantillas", new { nombre = "Llegada", evento = "visita.llegada", asunto = "Llegó {{nombre_visitante}}", cuerpo = "A las {{hora_llegada}}" }), HttpStatusCode.Created);
        var id = p.GetProperty("idPlantilla").GetInt32();
        await Leer(await admin.PostAsync($"/api/notificaciones/configuracion/plantillas/{id}/activar", null), HttpStatusCode.Conflict);
        await Leer(await admin.PostAsync($"/api/notificaciones/configuracion/plantillas/{id}/vista-previa", null), HttpStatusCode.OK);
        await Leer(await admin.PostAsync($"/api/notificaciones/configuracion/plantillas/{id}/activar", null), HttpStatusCode.OK);
        var editada = await Leer(await admin.PutAsJsonAsync($"/api/notificaciones/configuracion/plantillas/{id}", new { nombre = "Llegada", asunto = "Tu visitante llegó", cuerpo = "{{nombre_visitante}} está en {{punto_acceso}}", version = 1 }), HttpStatusCode.OK);
        Assert.Equal(2, editada.GetProperty("versionActual").GetInt32());
        Assert.False(editada.GetProperty("activo").GetBoolean()); // la nueva versión debe revisarse antes de usarse
        Assert.Equal(2, editada.GetProperty("versiones").GetArrayLength());
        await Leer(await admin.PutAsJsonAsync($"/api/notificaciones/configuracion/plantillas/{id}", new { nombre = "Llegada", asunto = "Otra", cuerpo = "x", version = 1 }), HttpStatusCode.Conflict);
        await Assert.ThrowsAsync<PostgresException>(() => api.EjecutarAsync("DELETE FROM plantilla_notificacion_version WHERE id_plantilla = @p0", id));
    }

    // ---------- Eventos de seguridad, programados y recordatorios ----------

    [Fact]
    public async Task Un_ingreso_denegado_genera_un_evento_de_seguridad_por_ventana_para_los_usuarios_de_alertas()
    {
        var gestor = await ClienteAsync("gestor");
        var id = await RegistroAsync(gestor); // pendiente: no habilita el ingreso
        for (var i = 0; i < 2; i++)
        {
            var r = await gestor.SendAsync(new HttpRequestMessage(HttpMethod.Post, $"/api/accesos/{id}/entrada")
            {
                Content = JsonContent.Create(new { idPuntoAcceso = _punto1 }), Headers = { { "Idempotency-Key", Guid.NewGuid().ToString() } },
            });
            Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        }
        await ProcesarAsync();
        Assert.Equal(1, await Cantidad("SELECT count(*) FROM evento_notificacion WHERE codigo_evento = 'ingreso.sin_autorizacion' AND id_autorizacion = @p0", id));
        Assert.Equal(1, await Cantidad("SELECT count(*) FROM notificacion n JOIN notificacion_evento v ON v.id_notificacion = n.id_notificacion JOIN evento_notificacion e ON e.id_evento = v.id_evento WHERE e.id_autorizacion = @p0 AND e.codigo_evento = 'ingreso.sin_autorizacion' AND n.id_usuario = @p1", id, _usrSeguridad));
        Assert.Equal("Alta", await api.ScalarAsync<string>("SELECT prioridad FROM alerta WHERE tipo_alerta = 'ingreso.sin_autorizacion' AND id_autorizacion = @p0", id));
    }

    [Fact]
    public async Task Los_recordatorios_solo_salen_mientras_la_solicitud_siga_sin_gestionar()
    {
        var admin = await ClienteAsync("admin");
        await GuardarConfigAsync(admin, "autorizacion.solicitada", c => { c["recordatorioMinutos"] = 5; c["maximoRecordatorios"] = 3; return c; });
        var gestor = await ClienteAsync("gestor");
        var id = await RegistroAsync(gestor);
        await ProcesarAsync();
        var idEvento = await api.ScalarAsync<long>("SELECT id_evento FROM evento_notificacion WHERE codigo_evento = 'autorizacion.solicitada' AND id_autorizacion = @p0", id);
        await api.EjecutarAsync("UPDATE evento_notificacion SET procesado_en = now() - interval '10 minutes' WHERE id_evento = @p0", idEvento);
        await ProgramadorAsync();
        Assert.Equal(1, await api.ScalarAsync<int>("SELECT recordatorios FROM evento_notificacion WHERE id_evento = @p0", idEvento));
        Assert.Equal(1, await Cantidad("SELECT count(*) FROM notificacion n JOIN notificacion_evento v ON v.id_notificacion = n.id_notificacion WHERE v.id_evento = @p0 AND v.id_usuario = @p1 AND v.secuencia = 1 AND n.es_recordatorio", idEvento, _usrAut1));

        await Leer(await admin.PostAsJsonAsync($"/api/accesos/{id}/aprobar", new { motivo = (string?)null }), HttpStatusCode.OK);
        await api.EjecutarAsync("UPDATE evento_notificacion SET ultimo_recordatorio_en = now() - interval '10 minutes' WHERE id_evento = @p0", idEvento);
        await ProgramadorAsync();
        Assert.Equal(0, await Cantidad("SELECT count(*) FROM notificacion_evento WHERE id_evento = @p0 AND secuencia = 2", idEvento));
        await GuardarConfigAsync(admin, "autorizacion.solicitada", c => { c["recordatorioMinutos"] = null; c["maximoRecordatorios"] = null; return c; });
    }

    [Fact]
    public async Task La_permanencia_prolongada_solo_se_genera_con_umbral_configurado_y_una_vez_por_permanencia()
    {
        var gestor = await ClienteAsync("gestor");
        var id = await RegistroAsync(gestor, _categoriaAuto); // aprobación automática
        var r = await gestor.SendAsync(new HttpRequestMessage(HttpMethod.Post, $"/api/accesos/{id}/entrada")
        {
            Content = JsonContent.Create(new { idPuntoAcceso = _punto1 }), Headers = { { "Idempotency-Key", Guid.NewGuid().ToString() } },
        });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        await api.EjecutarAsync("UPDATE permanencia SET abierta_en = now() - interval '3 hours' WHERE id_persona = (SELECT id_persona FROM autorizacion WHERE id_autorizacion = @p0) AND estado = 'Abierta'", id);
        await ProgramadorAsync();
        Assert.Equal(0, await Cantidad("SELECT count(*) FROM evento_notificacion WHERE codigo_evento = 'permanencia.prolongada' AND id_autorizacion = @p0", id));

        var admin = await ClienteAsync("admin");
        await GuardarConfigAsync(admin, "permanencia.prolongada", c => { c["umbralMinutos"] = 120; return c; });
        await ProgramadorAsync();
        await ProgramadorAsync();
        await ProcesarAsync();
        Assert.Equal(1, await Cantidad("SELECT count(*) FROM evento_notificacion WHERE codigo_evento = 'permanencia.prolongada' AND id_autorizacion = @p0", id));
        Assert.Equal(1, await Cantidad("SELECT count(*) FROM alerta WHERE tipo_alerta = 'permanencia.prolongada' AND id_autorizacion = @p0", id));
        await GuardarConfigAsync(admin, "permanencia.prolongada", c => { c["umbralMinutos"] = null; return c; });
    }

    [Fact]
    public async Task El_catalogo_se_consulta_por_categoria_en_paginas_de_siete_con_conteos()
    {
        var admin = await ClienteAsync("admin");
        const string Base = "/api/notificaciones/configuracion/eventos/pagina";
        var todas = await Leer(await admin.GetAsync($"{Base}?pagina=1&tamano=7"), HttpStatusCode.OK);
        var porCategoria = todas.GetProperty("porCategoria");
        Assert.Equal(todas.GetProperty("total").GetInt32(), porCategoria.EnumerateObject().Sum(x => x.Value.GetInt32()));
        Assert.Equal(7, todas.GetProperty("items").GetArrayLength());

        // Visitas tiene más de 7 eventos: dos páginas sin repetidos y solo de su categoría.
        var visitas = porCategoria.GetProperty("Visitas").GetInt32();
        Assert.True(visitas > 7);
        var codigos = new HashSet<string>();
        for (var pagina = 1; pagina <= (visitas + 6) / 7; pagina++)
        {
            var r = await Leer(await admin.GetAsync($"{Base}?categoria=Visitas&pagina={pagina}&tamano=7"), HttpStatusCode.OK);
            Assert.Equal(visitas, r.GetProperty("total").GetInt32());
            Assert.True(r.GetProperty("items").GetArrayLength() <= 7);
            foreach (var item in r.GetProperty("items").EnumerateArray())
            {
                Assert.Equal("Visitas", item.GetProperty("evento").GetProperty("categoria").GetString());
                Assert.True(codigos.Add(item.GetProperty("evento").GetProperty("codigo").GetString()!));
            }
        }
        Assert.Equal(visitas, codigos.Count);
        Assert.Equal(0, (await Leer(await admin.GetAsync($"{Base}?categoria=Visitas&pagina=99&tamano=7"), HttpStatusCode.OK)).GetProperty("items").GetArrayLength());

        // La configuración propia de la organización se refleja en la página.
        await GuardarConfigAsync(admin, "visita.llegada", c => { c["prioridad"] = "Critica"; return c; });
        var llegada = codigos.Contains("visita.llegada");
        Assert.True(llegada);
        var encontrada = false;
        for (var pagina = 1; pagina <= 2; pagina++)
            foreach (var item in (await Leer(await admin.GetAsync($"{Base}?categoria=Visitas&pagina={pagina}&tamano=7"), HttpStatusCode.OK)).GetProperty("items").EnumerateArray())
                if (item.GetProperty("evento").GetProperty("codigo").GetString() == "visita.llegada")
                {
                    Assert.Equal("Critica", item.GetProperty("prioridad").GetString());
                    encontrada = true;
                }
        Assert.True(encontrada);
        await Leer(await admin.PostAsync("/api/notificaciones/configuracion/eventos/visita.llegada/restablecer", null), HttpStatusCode.OK);

        await Leer(await (await ClienteAsync("gestor")).GetAsync($"{Base}?pagina=1"), HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Los_textos_estandar_del_catalogo_son_validos_y_no_dependen_de_datos_que_pueden_faltar()
    {
        var admin = await ClienteAsync("admin");
        // Variables obligatorias con valor siempre presente: el resto debe ser opcional («No aplica») para que el correo no se omita.
        string[] siempre = ["organizacion", "evento", "descripcion", "fecha_evento", "hora_evento", "prioridad", "estado_solicitud"];
        foreach (var e in (await Leer(await admin.GetAsync("/api/notificaciones/configuracion/eventos"), HttpStatusCode.OK)).EnumerateArray())
        {
            var ev = e.GetProperty("evento");
            var codigo = ev.GetProperty("codigo").GetString()!;
            var asunto = ev.GetProperty("asuntoDefecto").GetString()!;
            var cuerpo = ev.GetProperty("cuerpoDefecto").GetString()!;
            Assert.DoesNotContain("Estado actual", cuerpo);
            var vista = await Leer(await admin.PostAsJsonAsync("/api/notificaciones/configuracion/plantillas/vista-previa", new { evento = codigo, asunto, cuerpo }), HttpStatusCode.OK);
            Assert.True(vista.GetProperty("errores").GetArrayLength() == 0, $"{codigo}: {vista.GetProperty("errores")}");
            foreach (var v in PlantillasNotificacion.Usadas(asunto + " " + cuerpo))
                Assert.True(PlantillasNotificacion.Buscar(v)!.Opcional || siempre.Contains(v), $"{codigo} usa {{{{{v}}}}}, que puede faltar al enviar.");
        }
        var opciones = await Leer(await admin.GetAsync("/api/notificaciones/configuracion/opciones"), HttpStatusCode.OK);
        Assert.All(opciones.GetProperty("variables").EnumerateArray(), v =>
        {
            Assert.False(string.IsNullOrWhiteSpace(v.GetProperty("etiqueta").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(v.GetProperty("grupo").GetString()));
        });
    }
}
