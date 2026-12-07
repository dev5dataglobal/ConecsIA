using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ConecsIA.Tests.Infraestructura;

namespace ConecsIA.Tests;

/// <summary>
/// Módulos Vehículos y Dispositivos: consulta con filtros combinados y gestión de solicitudes de acceso (solicitar, aprobar,
/// rechazar, revocar, reenviar) sobre el mismo núcleo que Control de accesos. Verifica que lo hecho en un módulo se ve en el
/// otro, que no se duplican solicitudes (también en paralelo), el historial y la auditoría, los permisos y el aislamiento.
/// </summary>
public sealed class GestionVehiculosDispositivosTests(ApiFactory api) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private int _orgA, _orgB, _sedeA, _areaA, _areaA2, _membresiaAdmin, _tipoPersona, _cc, _categoria, _categoriaSinObjetos;
    private string _sufijo = "";
    private static string EnDias(int dias) => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(dias).ToString("yyyy-MM-dd");

    public async Task InitializeAsync()
    {
        _sufijo = Guid.NewGuid().ToString("N")[..8];
        _orgA = await api.CrearOrganizacionAsync($"Org A {_sufijo}");
        _orgB = await api.CrearOrganizacionAsync($"Org B {_sufijo}");

        var rolAdmin = await api.CrearRolAsync(_orgA, "Administrador");
        foreach (var m in new[] { "personas", "control_accesos", "autorizaciones", "vehiculos", "dispositivos" }) await api.AsignarModuloAsync(_orgA, rolAdmin, m);
        await api.CrearUsuarioAsync(Correo("admin"), _orgA, rolAdmin);
        // Solo consulta los módulos de objetos: no solicita ni decide.
        var rolConsulta = await api.CrearRolAsync(_orgA, "Consulta");
        await api.AsignarModuloAsync(_orgA, rolConsulta, "vehiculos", consultar: true, anadir: false, editar: false);
        await api.AsignarModuloAsync(_orgA, rolConsulta, "dispositivos", consultar: true, anadir: false, editar: false);
        await api.CrearUsuarioAsync(Correo("consulta"), _orgA, rolConsulta);
        // Solicita vehículos pero no tiene Autorizaciones·Editar: no aprueba.
        var rolSolicitante = await api.CrearRolAsync(_orgA, "Solicitante");
        await api.AsignarModuloAsync(_orgA, rolSolicitante, "vehiculos", consultar: true, anadir: true, editar: false);
        await api.CrearUsuarioAsync(Correo("solicitante"), _orgA, rolSolicitante);
        // Aprueba autorizaciones pero no tiene el módulo de dispositivos.
        var rolSoloVehiculos = await api.CrearRolAsync(_orgA, "Solo vehículos");
        await api.AsignarModuloAsync(_orgA, rolSoloVehiculos, "vehiculos");
        await api.AsignarModuloAsync(_orgA, rolSoloVehiculos, "autorizaciones");
        await api.CrearUsuarioAsync(Correo("soloveh"), _orgA, rolSoloVehiculos);
        var rolB = await api.CrearRolAsync(_orgB, "Administrador B");
        foreach (var m in new[] { "personas", "control_accesos", "autorizaciones", "vehiculos", "dispositivos" }) await api.AsignarModuloAsync(_orgB, rolB, m);
        await api.CrearUsuarioAsync(Correo("adminb"), _orgB, rolB);

        var ciudad = await api.ScalarAsync<int>("SELECT min(id_ciudad) FROM ciudad");
        _sedeA = await api.ScalarAsync<int>("INSERT INTO sede (id_organizacion, id_ciudad, nombre, zona_horaria, activo) VALUES (@p0, @p1, 'Sede A', 'UTC', true) RETURNING id_sede", _orgA, ciudad);
        _areaA = await api.ScalarAsync<int>("INSERT INTO area (id_organizacion, id_sede, nombre, es_comun_zona_empresarial, activo) VALUES (@p0, @p1, 'Gerencia', false, true) RETURNING id_area", _orgA, _sedeA);
        _areaA2 = await api.ScalarAsync<int>("INSERT INTO area (id_organizacion, id_sede, nombre, es_comun_zona_empresarial, activo) VALUES (@p0, @p1, 'Recepción', false, true) RETURNING id_area", _orgA, _sedeA);
        _membresiaAdmin = await api.ScalarAsync<int>("SELECT m.id_membresia FROM membresia_organizacion m JOIN usuario u ON u.id_usuario = m.id_usuario WHERE u.correo = @p0", Correo("admin"));
        _cc = await api.ScalarAsync<int>("SELECT id_tipo_documento FROM tipo_documento WHERE codigo = 'CC'");
        _tipoPersona = await api.ScalarAsync<int>("INSERT INTO tipo_persona (id_organizacion, nombre, activo) VALUES (@p0, 'Visitante', true) RETURNING id_tipo_persona", _orgA);
        _categoria = await Categoria("CONTRATISTA", "Contratista", true);
        _categoriaSinObjetos = await Categoria("PEATON", "Peatón", false);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    // ---------- Apoyo ----------

    private string Correo(string nombre) => $"{nombre}.{_sufijo}@ejemplo.test";
    private Task<HttpClient> Cliente(string nombre) => api.ClienteAutenticadoAsync(Correo(nombre));

    private Task<int> Categoria(string codigo, string nombre, bool objetos) =>
        api.ScalarAsync<int>("""
            INSERT INTO categoria_acceso (id_organizacion, codigo, nombre, flujo_aprobacion, modalidades_permitidas, exige_anfitrion, exige_motivo, permite_vehiculos, permite_dispositivos, orden, activo, creado_en)
            VALUES (@p0, @p1, @p2, 'Seguridad', '{Unica,Diaria,Temporal}'::text[], true, false, @p3, @p3, 0, true, now()) RETURNING id_categoria_acceso
            """, _orgA, codigo, nombre, objetos);

    private static async Task<JsonElement> Leer(HttpResponseMessage respuesta, HttpStatusCode esperado)
    {
        var cuerpo = await respuesta.Content.ReadAsStringAsync();
        Assert.True(esperado == respuesta.StatusCode, $"Se esperaba {(int)esperado} y llegó {(int)respuesta.StatusCode}: {cuerpo}");
        return cuerpo.Length == 0 ? default : JsonDocument.Parse(cuerpo).RootElement.Clone();
    }

    private async Task<int> PersonaAsync(HttpClient cliente, string apellido = "Visitante")
    {
        var persona = await Leer(await cliente.PostAsJsonAsync("/api/personas", new
        {
            idTipoPersona = _tipoPersona, idTipoDocumento = _cc, numeroDocumento = Random.Shared.NextInt64(10_000_000, 9_999_999_999).ToString(),
            nombres = "Ana", apellidos = $"{apellido} {_sufijo}", correo = "ana@ejemplo.test",
        }), HttpStatusCode.Created);
        return persona.GetProperty("idPersona").GetInt32();
    }

    /// <summary>Registra el vehículo con el endpoint existente de Personas (mismo que usa el formulario del módulo).</summary>
    private async Task<(int IdVehiculo, string Placa)> VehiculoAsync(HttpClient cliente, int persona, string prefijo, string marca = "Mazda")
    {
        var placa = $"{prefijo}{Random.Shared.Next(100, 999)}";
        var v = await Leer(await cliente.PostAsJsonAsync($"/api/personas/{persona}/vehiculos", new { placa, tipo = "Automóvil", marca, modelo = "2022", color = "Rojo", relacion = "Propietario" }), HttpStatusCode.Created);
        return (v.GetProperty("idVehiculo").GetInt32(), placa);
    }

    private async Task<int> DispositivoAsync(HttpClient cliente, int persona, string serial)
    {
        var tipo = await Leer(await cliente.PostAsJsonAsync("/api/dispositivos/tipos", new { nombre = $"Portátil {Guid.NewGuid():N}"[..20] }), HttpStatusCode.Created);
        var d = await Leer(await cliente.PostAsJsonAsync($"/api/personas/{persona}/dispositivos", new
        {
            idTipoDispositivo = tipo.GetProperty("idTipoDispositivo").GetInt32(), codigoIdentificador = $"INV-{serial}", serial, marca = "Lenovo",
        }), HttpStatusCode.Created);
        return d.GetProperty("idDispositivo").GetInt32();
    }

    private async Task<int> RegistroAsync(HttpClient cliente, int persona, int? categoria = null, int? area = null)
    {
        var r = await Leer(await cliente.PostAsJsonAsync("/api/accesos", new
        {
            idPersona = persona, idCategoriaAcceso = categoria ?? _categoria, idSede = _sedeA, idArea = area ?? _areaA, idMembresiaResponsable = _membresiaAdmin,
            modalidad = "Temporal", fechaInicio = EnDias(0), fechaFin = EnDias(10), horaInicio = "00:00:00", horaFin = "23:59:00", motivo = "Mantenimiento",
        }), HttpStatusCode.Created);
        return r.GetProperty("idAutorizacion").GetInt32();
    }

    private static Task<HttpResponseMessage> SolicitarVehiculo(HttpClient c, int vehiculo, int persona, int registro, string? motivo = null) =>
        c.PostAsJsonAsync($"/api/vehiculos/{vehiculo}/personas/{persona}/solicitudes", new { idAutorizacion = registro, motivo });

    private static Task<HttpResponseMessage> Decidir(HttpClient c, string modulo, int solicitud, string accion, string? motivo = null) =>
        c.PostAsJsonAsync($"/api/{modulo}/solicitudes/{solicitud}/{accion}", new { motivo });

    private static async Task<JsonElement> Fila(HttpClient c, string modulo, string buscar, string? estado = null)
    {
        var pagina = await Leer(await c.GetAsync($"/api/{modulo}?buscar={Uri.EscapeDataString(buscar)}{(estado is null ? "" : $"&estado={estado}")}"), HttpStatusCode.OK);
        Assert.Equal(1, pagina.GetProperty("total").GetInt32());
        return pagina.GetProperty("registros")[0];
    }

    private static async Task<JsonElement> ObjetoEnControlAccesos(HttpClient c, int registro, int solicitud) =>
        (await Leer(await c.GetAsync($"/api/accesos/{registro}"), HttpStatusCode.OK)).GetProperty("objetos").EnumerateArray()
            .Single(o => o.GetProperty("idAutorizacionObjeto").GetInt32() == solicitud);

    // ---------- Vehículos ----------

    [Fact]
    public async Task Registrar_solicitar_y_aprobar_desde_vehiculos_se_refleja_en_control_de_accesos()
    {
        var admin = await Cliente("admin");
        var persona = await PersonaAsync(admin);
        var (vehiculo, placa) = await VehiculoAsync(admin, persona, "VA");

        var registrado = await Fila(admin, "vehiculos", placa);
        Assert.Equal("SinSolicitud", registrado.GetProperty("estado").GetString());
        Assert.Equal(persona, registrado.GetProperty("idPersona").GetInt32());
        Assert.Equal("Mazda", registrado.GetProperty("marca").GetString());
        Assert.Equal("2022", registrado.GetProperty("modelo").GetString());

        var registro = await RegistroAsync(admin, persona);
        var solicitud = await Leer(await SolicitarVehiculo(admin, vehiculo, persona, registro, "Ingreso con herramienta"), HttpStatusCode.Created);
        var id = solicitud.GetProperty("idAutorizacionObjeto").GetInt32();
        Assert.Equal("Pendiente", solicitud.GetProperty("estado").GetString());
        Assert.Equal(Correo("admin"), solicitud.GetProperty("solicitadoPor").GetString());
        Assert.Equal(Correo("admin"), solicitud.GetProperty("encargado").GetString());
        Assert.Equal("Pendiente", (await ObjetoEnControlAccesos(admin, registro, id)).GetProperty("estado").GetString());

        var aprobada = await Leer(await Decidir(admin, "vehiculos", id, "aprobar"), HttpStatusCode.OK);
        Assert.Equal("Aprobada", aprobada.GetProperty("estado").GetString());
        Assert.Equal(Correo("admin"), aprobada.GetProperty("decididoPor").GetString());
        Assert.True(aprobada.GetProperty("decididoEn").ValueKind == JsonValueKind.String);
        Assert.Equal("Aprobada", (await ObjetoEnControlAccesos(admin, registro, id)).GetProperty("estado").GetString());
        Assert.Equal("Aprobada", (await Fila(admin, "vehiculos", placa)).GetProperty("estado").GetString());
        Assert.Equal(1, await api.ScalarAsync<long>("SELECT count(*) FROM auditoria WHERE entidad = 'AutorizacionObjeto' AND accion = 'Solicitar' AND id_registro = @p0", id.ToString()));
    }

    [Fact]
    public async Task Aprobar_desde_control_de_accesos_se_refleja_en_el_modulo_de_vehiculos()
    {
        var admin = await Cliente("admin");
        var persona = await PersonaAsync(admin);
        var (vehiculo, placa) = await VehiculoAsync(admin, persona, "VB");
        var registro = await RegistroAsync(admin, persona);
        var detalle = await Leer(await admin.PostAsJsonAsync($"/api/accesos/{registro}/objetos", new { tipoObjeto = "Vehiculo", idObjeto = vehiculo }), HttpStatusCode.OK);
        var id = detalle.GetProperty("objetos")[0].GetProperty("idAutorizacionObjeto").GetInt32();
        Assert.Equal("Pendiente", (await Fila(admin, "vehiculos", placa)).GetProperty("estado").GetString());

        await Leer(await admin.PostAsJsonAsync($"/api/accesos/{registro}/objetos/{id}/aprobar", new { motivo = (string?)null }), HttpStatusCode.OK);

        var fila = await Fila(admin, "vehiculos", placa);
        Assert.Equal("Aprobada", fila.GetProperty("estado").GetString());
        Assert.Equal(id, fila.GetProperty("idAutorizacionObjeto").GetInt32());
        Assert.Equal("Sede A", fila.GetProperty("sede").GetString());
        // Mismo objeto desde Control de accesos y desde el módulo: no se crea una segunda solicitud.
        await Leer(await SolicitarVehiculo(admin, vehiculo, persona, registro), HttpStatusCode.Conflict);
        Assert.Equal(1, await api.ScalarAsync<long>("SELECT count(*) FROM autorizacion_objeto WHERE id_vehiculo = @p0", vehiculo));
    }

    [Fact]
    public async Task Rechazar_exige_motivo_y_registra_responsable_y_justificacion()
    {
        var admin = await Cliente("admin");
        var persona = await PersonaAsync(admin);
        var (vehiculo, placa) = await VehiculoAsync(admin, persona, "VC");
        var id = (await Leer(await SolicitarVehiculo(admin, vehiculo, persona, await RegistroAsync(admin, persona)), HttpStatusCode.Created)).GetProperty("idAutorizacionObjeto").GetInt32();

        await Leer(await Decidir(admin, "vehiculos", id, "rechazar"), HttpStatusCode.BadRequest);
        var rechazada = await Leer(await Decidir(admin, "vehiculos", id, "rechazar", "Sin SOAT vigente"), HttpStatusCode.OK);

        Assert.Equal("Rechazada", rechazada.GetProperty("estado").GetString());
        Assert.Equal("Sin SOAT vigente", rechazada.GetProperty("motivoDecision").GetString());
        Assert.Equal(Correo("admin"), rechazada.GetProperty("decididoPor").GetString());
        var transicion = rechazada.GetProperty("transiciones").EnumerateArray().Last();
        Assert.Equal("Rechazada", transicion.GetProperty("estadoNuevo").GetString());
        Assert.Equal("Sin SOAT vigente", transicion.GetProperty("motivo").GetString());
        Assert.Equal("Rechazada", (await Fila(admin, "vehiculos", placa)).GetProperty("estado").GetString());
        // Una rechazada no se aprueba ni se reenvía (el reenvío es para revocadas).
        await Leer(await Decidir(admin, "vehiculos", id, "aprobar"), HttpStatusCode.Conflict);
        await Leer(await admin.PostAsJsonAsync($"/api/vehiculos/solicitudes/{id}/reenviar", new { }), HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Revocar_y_reenviar_crea_una_nueva_pendiente_sin_perder_el_historial_y_no_se_reenvia_dos_veces()
    {
        var admin = await Cliente("admin");
        var persona = await PersonaAsync(admin);
        var (vehiculo, placa) = await VehiculoAsync(admin, persona, "VD");
        var registro = await RegistroAsync(admin, persona);
        var id = (await Leer(await SolicitarVehiculo(admin, vehiculo, persona, registro), HttpStatusCode.Created)).GetProperty("idAutorizacionObjeto").GetInt32();
        await Leer(await Decidir(admin, "vehiculos", id, "aprobar"), HttpStatusCode.OK);

        await Leer(await Decidir(admin, "vehiculos", id, "revocar"), HttpStatusCode.BadRequest);
        var revocada = await Leer(await Decidir(admin, "vehiculos", id, "revocar", "Vehículo vendido"), HttpStatusCode.OK);
        Assert.Equal("Revocada", revocada.GetProperty("estado").GetString());
        Assert.Equal("Revocada", (await ObjetoEnControlAccesos(admin, registro, id)).GetProperty("estado").GetString());

        var nueva = await Leer(await admin.PostAsJsonAsync($"/api/vehiculos/solicitudes/{id}/reenviar", new { motivo = "Se presentó la nueva tarjeta de propiedad" }), HttpStatusCode.Created);
        var idNueva = nueva.GetProperty("idAutorizacionObjeto").GetInt32();
        Assert.NotEqual(id, idNueva);
        Assert.Equal("Pendiente", nueva.GetProperty("estado").GetString()); // reenviar no habilita el acceso
        Assert.Equal(id, nueva.GetProperty("idAutorizacionObjetoAnterior").GetInt32());
        Assert.Equal("Pendiente", (await ObjetoEnControlAccesos(admin, registro, idNueva)).GetProperty("estado").GetString());
        Assert.Equal("Pendiente", (await Fila(admin, "vehiculos", placa)).GetProperty("estado").GetString());

        // Historial: la revocada sigue igual y apunta al reenvío.
        var historial = await Leer(await admin.GetAsync($"/api/vehiculos/{vehiculo}/personas/{persona}/solicitudes"), HttpStatusCode.OK);
        Assert.Equal(2, historial.GetArrayLength());
        var anterior = historial.EnumerateArray().Single(s => s.GetProperty("idAutorizacionObjeto").GetInt32() == id);
        Assert.Equal("Revocada", anterior.GetProperty("estado").GetString());
        Assert.Equal("Vehículo vendido", anterior.GetProperty("motivoDecision").GetString());
        Assert.Equal(idNueva, anterior.GetProperty("reenviadaComo").GetInt32());
        Assert.Equal(3, anterior.GetProperty("transiciones").GetArrayLength()); // Pendiente, Aprobada, Revocada

        await Leer(await admin.PostAsJsonAsync($"/api/vehiculos/solicitudes/{id}/reenviar", new { }), HttpStatusCode.Conflict);
        Assert.Equal(1, await api.ScalarAsync<long>("SELECT count(*) FROM auditoria WHERE entidad = 'AutorizacionObjeto' AND accion = 'Reenviar' AND id_registro = @p0", idNueva.ToString()));
    }

    [Fact]
    public async Task Solicitudes_simultaneas_del_mismo_vehiculo_dejan_una_sola()
    {
        var admin = await Cliente("admin");
        var persona = await PersonaAsync(admin);
        var (vehiculo, _) = await VehiculoAsync(admin, persona, "VE");
        var registro = await RegistroAsync(admin, persona);

        var respuestas = await Task.WhenAll(Enumerable.Range(0, 4).Select(i => i % 2 == 0
            ? SolicitarVehiculo(admin, vehiculo, persona, registro)
            : admin.PostAsJsonAsync($"/api/accesos/{registro}/objetos", new { tipoObjeto = "Vehiculo", idObjeto = vehiculo })));

        Assert.Equal(1, respuestas.Count(r => r.IsSuccessStatusCode));
        Assert.All(respuestas.Where(r => !r.IsSuccessStatusCode), r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        Assert.Equal(1, await api.ScalarAsync<long>("SELECT count(*) FROM autorizacion_objeto WHERE id_vehiculo = @p0", vehiculo));
    }

    [Fact]
    public async Task Decisiones_simultaneas_dejan_una_sola_transicion()
    {
        var admin = await Cliente("admin");
        var persona = await PersonaAsync(admin);
        var (vehiculo, _) = await VehiculoAsync(admin, persona, "VF");
        var registro = await RegistroAsync(admin, persona);
        var id = (await Leer(await SolicitarVehiculo(admin, vehiculo, persona, registro), HttpStatusCode.Created)).GetProperty("idAutorizacionObjeto").GetInt32();

        var respuestas = await Task.WhenAll(
            Decidir(admin, "vehiculos", id, "aprobar"),
            admin.PostAsJsonAsync($"/api/accesos/{registro}/objetos/{id}/rechazar", new { motivo = "No corresponde" }),
            Decidir(admin, "vehiculos", id, "rechazar", "Duplicado"));

        Assert.Equal(1, respuestas.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(1, await api.ScalarAsync<long>("SELECT count(*) FROM autorizacion_objeto_transicion WHERE id_autorizacion_objeto = @p0 AND estado_anterior = 'Pendiente'", id));
    }

    [Fact]
    public async Task Solo_se_solicita_en_registros_activos_de_la_misma_persona_que_admitan_vehiculos()
    {
        var admin = await Cliente("admin");
        var persona = await PersonaAsync(admin);
        var otra = await PersonaAsync(admin, "Otra");
        var (vehiculo, _) = await VehiculoAsync(admin, persona, "VG");
        var registro = await RegistroAsync(admin, persona);
        var registroOtra = await RegistroAsync(admin, otra);
        var registroSinObjetos = await RegistroAsync(admin, persona, _categoriaSinObjetos, _areaA2);
        var cancelado = await RegistroAsync(admin, (await PersonaAsync(admin, "Cancelado")));

        var disponibles = await Leer(await admin.GetAsync($"/api/vehiculos/{vehiculo}/personas/{persona}/registros-disponibles"), HttpStatusCode.OK);
        Assert.Equal([registro], disponibles.EnumerateArray().Select(r => r.GetProperty("idAutorizacion").GetInt32()).ToArray());

        await Leer(await SolicitarVehiculo(admin, vehiculo, persona, registroOtra), HttpStatusCode.BadRequest);
        await Leer(await SolicitarVehiculo(admin, vehiculo, persona, registroSinObjetos), HttpStatusCode.BadRequest);
        await Leer(await admin.PostAsJsonAsync($"/api/accesos/{registro}/cancelar", new { motivo = "Ya no viene" }), HttpStatusCode.OK);
        await Leer(await SolicitarVehiculo(admin, vehiculo, persona, registro), HttpStatusCode.Conflict);
        await Leer(await SolicitarVehiculo(admin, vehiculo, persona, cancelado), HttpStatusCode.BadRequest);
        // Vehículo no asociado a la persona indicada.
        await Leer(await admin.GetAsync($"/api/vehiculos/{vehiculo}/personas/{otra}/solicitudes"), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Filtros_combinados_de_texto_y_estado()
    {
        var admin = await Cliente("admin");
        var persona = await PersonaAsync(admin, "Filtros");
        var (v1, placa1) = await VehiculoAsync(admin, persona, "FA", "Renault");
        var (v2, placa2) = await VehiculoAsync(admin, persona, "FB", "Renault");
        await VehiculoAsync(admin, persona, "FC", "Chevrolet");
        var registro = await RegistroAsync(admin, persona);
        var id1 = (await Leer(await SolicitarVehiculo(admin, v1, persona, registro), HttpStatusCode.Created)).GetProperty("idAutorizacionObjeto").GetInt32();
        await Leer(await SolicitarVehiculo(admin, v2, persona, registro), HttpStatusCode.Created);
        await Leer(await Decidir(admin, "vehiculos", id1, "aprobar"), HttpStatusCode.OK);

        var porPersona = await Leer(await admin.GetAsync($"/api/vehiculos?buscar=Filtros {_sufijo}"), HttpStatusCode.OK);
        Assert.Equal(3, porPersona.GetProperty("total").GetInt32());
        Assert.Equal(1, porPersona.GetProperty("porEstado").GetProperty("Aprobada").GetInt32());
        Assert.Equal(1, porPersona.GetProperty("porEstado").GetProperty("Pendiente").GetInt32());
        Assert.Equal(1, porPersona.GetProperty("porEstado").GetProperty("SinSolicitud").GetInt32());

        var renaultAprobados = await Leer(await admin.GetAsync($"/api/vehiculos?buscar=Filtros {_sufijo}&estado=Aprobada"), HttpStatusCode.OK);
        Assert.Equal(placa1, Assert.Single(renaultAprobados.GetProperty("registros").EnumerateArray()).GetProperty("placa").GetString());
        var porMarcaYEstado = await Leer(await admin.GetAsync($"/api/vehiculos?buscar=renault&estado=Pendiente"), HttpStatusCode.OK);
        Assert.Contains(porMarcaYEstado.GetProperty("registros").EnumerateArray(), r => r.GetProperty("placa").GetString() == placa2);
        Assert.DoesNotContain(porMarcaYEstado.GetProperty("registros").EnumerateArray(), r => r.GetProperty("placa").GetString() == placa1);
        // Placa parcial, sin importar guiones ni minúsculas.
        Assert.Equal(placa2, (await Fila(admin, "vehiculos", $"{placa2[..2].ToLowerInvariant()}-{placa2[2..]}")).GetProperty("placa").GetString());
        var sinSolicitud = await Leer(await admin.GetAsync($"/api/vehiculos?buscar=Filtros {_sufijo}&estado=SinSolicitud"), HttpStatusCode.OK);
        Assert.Equal("Chevrolet", Assert.Single(sinSolicitud.GetProperty("registros").EnumerateArray()).GetProperty("marca").GetString());
    }

    // ---------- Dispositivos ----------

    [Fact]
    public async Task Ciclo_completo_de_dispositivos_sincronizado_con_control_de_accesos()
    {
        var admin = await Cliente("admin");
        var persona = await PersonaAsync(admin, "Equipos");
        var serial = $"SN{_sufijo}".ToUpperInvariant();
        var dispositivo = await DispositivoAsync(admin, persona, serial);
        var fila = await Fila(admin, "dispositivos", serial);
        Assert.Equal("SinSolicitud", fila.GetProperty("estado").GetString());
        Assert.Equal("Lenovo", fila.GetProperty("marca").GetString());
        Assert.Equal(persona, fila.GetProperty("idPersona").GetInt32());

        var registro = await RegistroAsync(admin, persona);
        var disponibles = await Leer(await admin.GetAsync($"/api/dispositivos/{dispositivo}/registros-disponibles"), HttpStatusCode.OK);
        Assert.Equal(registro, Assert.Single(disponibles.EnumerateArray()).GetProperty("idAutorizacion").GetInt32());
        var id = (await Leer(await admin.PostAsJsonAsync($"/api/dispositivos/{dispositivo}/solicitudes", new { idAutorizacion = registro }), HttpStatusCode.Created))
            .GetProperty("idAutorizacionObjeto").GetInt32();
        Assert.Equal("Pendiente", (await ObjetoEnControlAccesos(admin, registro, id)).GetProperty("estado").GetString());

        await Leer(await Decidir(admin, "dispositivos", id, "aprobar"), HttpStatusCode.OK);
        Assert.Equal("Aprobada", (await ObjetoEnControlAccesos(admin, registro, id)).GetProperty("estado").GetString());
        await Leer(await admin.PostAsJsonAsync($"/api/accesos/{registro}/objetos/{id}/revocar", new { motivo = "Equipo dado de baja" }), HttpStatusCode.OK);
        Assert.Equal("Revocada", (await Fila(admin, "dispositivos", serial, "Revocada")).GetProperty("estado").GetString());

        var nueva = await Leer(await admin.PostAsJsonAsync($"/api/dispositivos/solicitudes/{id}/reenviar", new { }), HttpStatusCode.Created);
        Assert.Equal("Pendiente", nueva.GetProperty("estado").GetString());
        var historial = await Leer(await admin.GetAsync($"/api/dispositivos/{dispositivo}/solicitudes"), HttpStatusCode.OK);
        Assert.Equal(new[] { "Pendiente", "Revocada" }, historial.EnumerateArray().Select(s => s.GetProperty("estado").GetString()!).ToArray());
        // Una solicitud de dispositivo no se decide por la ruta de vehículos.
        await Leer(await Decidir(admin, "vehiculos", nueva.GetProperty("idAutorizacionObjeto").GetInt32(), "aprobar"), HttpStatusCode.NotFound);
    }

    // ---------- Permisos y aislamiento ----------

    [Fact]
    public async Task Usuarios_sin_permiso_no_ejecutan_operaciones_no_autorizadas()
    {
        var admin = await Cliente("admin");
        var persona = await PersonaAsync(admin);
        var (vehiculo, placa) = await VehiculoAsync(admin, persona, "VP");
        var dispositivo = await DispositivoAsync(admin, persona, $"P{_sufijo}");
        var registro = await RegistroAsync(admin, persona);

        var consulta = await Cliente("consulta");
        Assert.Equal(placa, (await Fila(consulta, "vehiculos", placa)).GetProperty("placa").GetString());
        await Leer(await SolicitarVehiculo(consulta, vehiculo, persona, registro), HttpStatusCode.Forbidden);
        await Leer(await consulta.GetAsync($"/api/vehiculos/{vehiculo}/personas/{persona}/registros-disponibles"), HttpStatusCode.Forbidden);

        var solicitante = await Cliente("solicitante");
        var id = (await Leer(await SolicitarVehiculo(solicitante, vehiculo, persona, registro), HttpStatusCode.Created)).GetProperty("idAutorizacionObjeto").GetInt32();
        await Leer(await Decidir(solicitante, "vehiculos", id, "aprobar"), HttpStatusCode.Forbidden);
        await Leer(await consulta.PostAsJsonAsync($"/api/vehiculos/solicitudes/{id}/reenviar", new { }), HttpStatusCode.Forbidden);
        await Leer(await solicitante.GetAsync("/api/dispositivos"), HttpStatusCode.Forbidden);

        // Aprueba autorizaciones pero no tiene el módulo de dispositivos: no decide dispositivos.
        var idDispositivo = (await Leer(await admin.PostAsJsonAsync($"/api/dispositivos/{dispositivo}/solicitudes", new { idAutorizacion = registro }), HttpStatusCode.Created))
            .GetProperty("idAutorizacionObjeto").GetInt32();
        var soloVehiculos = await Cliente("soloveh");
        await Leer(await Decidir(soloVehiculos, "dispositivos", idDispositivo, "aprobar"), HttpStatusCode.Forbidden);
        await Leer(await Decidir(soloVehiculos, "vehiculos", id, "aprobar"), HttpStatusCode.OK);
        Assert.Equal("Pendiente", await api.ScalarAsync<string>("SELECT estado FROM autorizacion_objeto WHERE id_autorizacion_objeto = @p0", idDispositivo));
    }

    [Fact]
    public async Task Otra_organizacion_no_ve_ni_decide_solicitudes_ajenas()
    {
        var admin = await Cliente("admin");
        var persona = await PersonaAsync(admin);
        var (vehiculo, placa) = await VehiculoAsync(admin, persona, "VO");
        var id = (await Leer(await SolicitarVehiculo(admin, vehiculo, persona, await RegistroAsync(admin, persona)), HttpStatusCode.Created)).GetProperty("idAutorizacionObjeto").GetInt32();

        var adminB = await Cliente("adminb");
        Assert.Equal(0, (await Leer(await adminB.GetAsync($"/api/vehiculos?buscar={placa}"), HttpStatusCode.OK)).GetProperty("total").GetInt32());
        await Leer(await adminB.GetAsync($"/api/vehiculos/{vehiculo}/personas/{persona}/solicitudes"), HttpStatusCode.NotFound);
        await Leer(await Decidir(adminB, "vehiculos", id, "aprobar"), HttpStatusCode.NotFound);
        await Leer(await adminB.PostAsJsonAsync($"/api/vehiculos/solicitudes/{id}/reenviar", new { }), HttpStatusCode.NotFound);
        Assert.Equal("Pendiente", await api.ScalarAsync<string>("SELECT estado FROM autorizacion_objeto WHERE id_autorizacion_objeto = @p0", id));
    }
}
