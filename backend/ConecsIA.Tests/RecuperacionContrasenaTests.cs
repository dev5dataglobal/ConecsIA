using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using ConecsIA.Application.Interfaces;
using ConecsIA.Tests.Infraestructura;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace ConecsIA.Tests;

/// <summary>
/// «¿Olvidaste tu contraseña?»: solicitud sin enumeración de cuentas, correo en segundo plano, token de un solo uso
/// con hash, vencimiento, reemplazo por solicitudes nuevas, validación al cargar y al enviar, límites por IP y por cuenta.
/// </summary>
public sealed class RecuperacionContrasenaTests(ApiFactory api) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private const string Mensaje = "Si el correo electrónico se encuentra registrado, recibirás instrucciones para restablecer tu contraseña.";
    private int _org, _rol;
    private string _sufijo = "";

    public async Task InitializeAsync()
    {
        _sufijo = Guid.NewGuid().ToString("N")[..8];
        _org = await api.CrearOrganizacionAsync($"Org recuperacion {_sufijo}");
        _rol = await api.CrearRolAsync(_org, "Operador");
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private string Correo(string nombre) => $"{nombre}.{_sufijo}@ejemplo.test";

    private sealed class CorreoFalso(bool falla = false) : IEnviadorCorreo
    {
        public ConcurrentQueue<MensajeCorreo> Enviados { get; } = new();
        public int Intentos;
        public bool Configurado => true;

        public Task EnviarAsync(string destinatario, string asunto, string cuerpoTexto, string cuerpoHtml, CancellationToken cancellationToken = default) =>
            EnviarAsync(new MensajeCorreo(destinatario, asunto, cuerpoTexto, cuerpoHtml), cancellationToken);

        public Task EnviarAsync(MensajeCorreo mensaje, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Intentos);
            if (falla) throw new InvalidOperationException("SMTP rechazó el mensaje");
            Enviados.Enqueue(mensaje);
            return Task.CompletedTask;
        }

        /// <summary>El envío ocurre en segundo plano: espera hasta que haya <paramref name="cantidad"/> intentos.</summary>
        public async Task EsperarIntentosAsync(int cantidad)
        {
            for (var i = 0; i < 100 && Volatile.Read(ref Intentos) < cantidad; i++) await Task.Delay(50);
            Assert.True(Volatile.Read(ref Intentos) >= cantidad, $"Se esperaban {cantidad} envíos y hubo {Intentos}.");
        }
    }

    private (HttpClient Cliente, CorreoFalso Correo) ClienteConCorreo(bool falla = false, Dictionary<string, string>? ajustes = null)
    {
        var correo = new CorreoFalso(falla);
        var cliente = api.WithWebHostBuilder(b =>
        {
            foreach (var (clave, valor) in ajustes ?? []) b.UseSetting(clave, valor);
            b.ConfigureTestServices(s => s.AddSingleton<IEnviadorCorreo>(correo));
        }).CreateClient();
        return (cliente, correo);
    }

    private static string TokenDelEnlace(string texto) => Uri.UnescapeDataString(Regex.Match(texto, "#token=([A-Za-z0-9_%-]+)").Groups[1].Value);

    private static Task<HttpResponseMessage> SolicitarAsync(HttpClient cliente, string correo) =>
        cliente.PostAsJsonAsync("/api/auth/recuperar-contrasena", new { correo });

    private static Task<HttpResponseMessage> ValidarAsync(HttpClient cliente, string token) =>
        cliente.PostAsJsonAsync("/api/auth/restablecer-contrasena/validar", new { token });

    private static Task<HttpResponseMessage> RestablecerAsync(HttpClient cliente, string token, string nueva = "Nueva-Clave-123", string? confirmacion = null) =>
        cliente.PostAsJsonAsync("/api/auth/restablecer-contrasena", new { token, nuevaContrasena = nueva, confirmacionContrasena = confirmacion ?? nueva });

    private static async Task<string?> CodigoAsync(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).TryGetProperty("code", out var c) ? c.GetString() : null;

    private static async Task AssertEnlaceAsync(HttpResponseMessage respuesta, string codigo)
    {
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal(codigo, await CodigoAsync(respuesta));
    }

    private async Task<string> SolicitarTokenAsync(HttpClient cliente, CorreoFalso correo, string correoUsuario)
    {
        var previos = correo.Intentos;
        Assert.Equal(HttpStatusCode.Accepted, (await SolicitarAsync(cliente, correoUsuario)).StatusCode);
        await correo.EsperarIntentosAsync(previos + 1);
        return TokenDelEnlace(correo.Enviados.Last().CuerpoTexto);
    }

    private Task<HttpResponseMessage> LoginAsync(string correo, string contrasena) =>
        api.CreateClient().PostAsJsonAsync("/api/auth/login", new { correo, password = contrasena, recordarme = false });

    // ---------- Solicitud ----------

    [Fact]
    public async Task Sin_correo_configurado_responde_503_sin_simular_el_envio()
    {
        await api.CrearUsuarioAsync(Correo("sincorreo"), _org, _rol);
        var respuesta = await SolicitarAsync(api.CreateClient(), Correo("sincorreo"));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, respuesta.StatusCode);
        Assert.Equal(0, await api.ScalarAsync<int>(
            "SELECT count(*)::int FROM recuperacion_contrasena r JOIN usuario u ON u.id_usuario = r.id_usuario WHERE u.correo = @p0", Correo("sincorreo")));
    }

    [Theory]
    [InlineData("http://app.ejemplo.test", HttpStatusCode.ServiceUnavailable)]
    [InlineData("https://localhost:8443", HttpStatusCode.ServiceUnavailable)]
    [InlineData("https://127.0.0.1", HttpStatusCode.ServiceUnavailable)]
    [InlineData("https://app.ejemplo.test", HttpStatusCode.Accepted)]
    public async Task Fuera_de_Development_exige_url_https_y_no_local(string url, HttpStatusCode esperado)
    {
        var cuenta = Correo($"prod{(int)esperado}{Math.Abs(url.GetHashCode()) % 10000}");
        await api.CrearUsuarioAsync(cuenta, _org, _rol);
        var correo = new CorreoFalso();
        var cliente = api.WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Production");
            b.UseSetting("Sesion:UrlFrontend", url);
            b.UseSetting("Qr:ClaveMaestra", "clave-maestra-de-pruebas-0123456789abcdef");
            b.ConfigureTestServices(s => s.AddSingleton<IEnviadorCorreo>(correo));
        }).CreateClient();

        Assert.Equal(esperado, (await SolicitarAsync(cliente, cuenta)).StatusCode);
        if (esperado == HttpStatusCode.Accepted)
        {
            await correo.EsperarIntentosAsync(1);
            Assert.Contains("https://app.ejemplo.test/restablecer-contrasena#token=", correo.Enviados.Single().CuerpoTexto);
        }
    }

    [Fact]
    public async Task Correo_registrado_envia_correo_con_enlace_y_guarda_solo_el_hash()
    {
        await api.CrearUsuarioAsync(Correo("registrado"), _org, _rol);
        var (cliente, correo) = ClienteConCorreo();

        var respuesta = await SolicitarAsync(cliente, Correo("registrado"));

        Assert.Equal(HttpStatusCode.Accepted, respuesta.StatusCode);
        Assert.Equal(Mensaje, (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("mensaje").GetString());
        await correo.EsperarIntentosAsync(1);
        var mensaje = Assert.Single(correo.Enviados);
        Assert.Equal(Correo("registrado"), mensaje.Destinatario);
        // Identidad institucional: la marca de la organización del usuario (sin configuración propia, su nombre).
        Assert.Equal($"Restablece tu contraseña · Org recuperacion {_sufijo}", mensaje.Asunto);
        Assert.Equal($"Org recuperacion {_sufijo}", mensaje.RemitenteNombre);
        Assert.Contains($"Org recuperacion {_sufijo}", mensaje.CuerpoHtml);
        Assert.Contains("30 minutos", mensaje.CuerpoHtml);
        Assert.Contains("Restablecer contraseña", mensaje.CuerpoHtml);
        Assert.Contains("¿No fuiste tú?", mensaje.CuerpoHtml);
        Assert.Contains(Correo("registrado"), mensaje.CuerpoHtml);
        // Sin logo cargado no se referencia ninguna imagen inline.
        Assert.DoesNotContain("cid:logo", mensaje.CuerpoHtml);
        Assert.Empty(mensaje.Imagenes ?? []);
        Assert.Contains("http://localhost:5173/restablecer-contrasena#token=", mensaje.CuerpoTexto);

        var token = TokenDelEnlace(mensaje.CuerpoTexto);
        Assert.True(token.Length >= 43);
        Assert.Equal(0, await api.ScalarAsync<int>("SELECT count(*)::int FROM recuperacion_contrasena WHERE token_hash = @p0", token));
        Assert.Equal("Pendiente", await api.ScalarAsync<string>(
            "SELECT r.estado FROM recuperacion_contrasena r JOIN usuario u ON u.id_usuario = r.id_usuario WHERE u.correo = @p0", Correo("registrado")));
        Assert.Equal(30, await api.ScalarAsync<int>(
            "SELECT round(extract(epoch FROM r.expira_en - r.creado_en) / 60)::int FROM recuperacion_contrasena r JOIN usuario u ON u.id_usuario = r.id_usuario WHERE u.correo = @p0",
            Correo("registrado")));
    }

    [Fact]
    public async Task Correo_no_registrado_responde_igual_y_no_envia_nada()
    {
        await api.CrearUsuarioAsync(Correo("existe"), _org, _rol);
        var (cliente, correo) = ClienteConCorreo();

        var existente = await SolicitarAsync(cliente, Correo("existe"));
        var inexistente = await SolicitarAsync(cliente, Correo("nadie"));

        Assert.Equal(HttpStatusCode.Accepted, existente.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, inexistente.StatusCode);
        Assert.Equal(await existente.Content.ReadAsStringAsync(), await inexistente.Content.ReadAsStringAsync());
        await correo.EsperarIntentosAsync(1);
        await Task.Delay(200);
        Assert.Single(correo.Enviados);
    }

    [Theory]
    [InlineData("no-es-un-correo")]
    [InlineData("sin@dominio")]
    [InlineData("")]
    public async Task Correo_con_formato_invalido_responde_400(string valor)
    {
        var (cliente, correo) = ClienteConCorreo();

        var respuesta = await SolicitarAsync(cliente, valor);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal(0, correo.Intentos);
    }

    [Fact]
    public async Task Error_del_servicio_de_correo_no_se_revela_y_el_enlace_queda_creado()
    {
        await api.CrearUsuarioAsync(Correo("smtpcaido"), _org, _rol);
        var (cliente, correo) = ClienteConCorreo(falla: true);

        var respuesta = await SolicitarAsync(cliente, Correo("smtpcaido"));

        Assert.Equal(HttpStatusCode.Accepted, respuesta.StatusCode);
        Assert.Equal(Mensaje, (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("mensaje").GetString());
        await correo.EsperarIntentosAsync(1);
        Assert.Empty(correo.Enviados);
        // El usuario puede volver a solicitar cuando el servicio se recupere.
        Assert.Equal(1, await api.ScalarAsync<int>(
            "SELECT count(*)::int FROM recuperacion_contrasena r JOIN usuario u ON u.id_usuario = r.id_usuario WHERE u.correo = @p0", Correo("smtpcaido")));
    }

    [Fact]
    public async Task Solicitudes_consecutivas_reemplazan_el_enlace_anterior()
    {
        await api.CrearUsuarioAsync(Correo("consecutivas"), _org, _rol);
        var (cliente, correo) = ClienteConCorreo();

        var primero = await SolicitarTokenAsync(cliente, correo, Correo("consecutivas"));
        var segundo = await SolicitarTokenAsync(cliente, correo, Correo("consecutivas"));

        Assert.NotEqual(primero, segundo);
        await AssertEnlaceAsync(await ValidarAsync(cliente, primero), "ENLACE_RECUPERACION_REEMPLAZADO");
        await AssertEnlaceAsync(await RestablecerAsync(cliente, primero), "ENLACE_RECUPERACION_REEMPLAZADO");
        Assert.Equal(HttpStatusCode.NoContent, (await ValidarAsync(cliente, segundo)).StatusCode);
        Assert.Equal("Anulada,Pendiente", await api.ScalarAsync<string>(
            "SELECT string_agg(r.estado, ',' ORDER BY r.id_recuperacion_contrasena) FROM recuperacion_contrasena r JOIN usuario u ON u.id_usuario = r.id_usuario WHERE u.correo = @p0",
            Correo("consecutivas")));
    }

    [Fact]
    public async Task Limite_por_cuenta_responde_igual_pero_no_envia_mas_correos()
    {
        await api.CrearUsuarioAsync(Correo("limitada"), _org, _rol);
        var (cliente, correo) = ClienteConCorreo(ajustes: new() { ["Sesion:LimiteRecuperacionPorIp"] = "100" });

        for (var i = 0; i < 5; i++) Assert.Equal(HttpStatusCode.Accepted, (await SolicitarAsync(cliente, Correo("limitada"))).StatusCode);

        await correo.EsperarIntentosAsync(3);
        await Task.Delay(200);
        Assert.Equal(3, correo.Intentos);
        Assert.Equal(2, await api.ScalarAsync<int>(
            "SELECT count(*)::int FROM auditoria a JOIN usuario u ON u.id_usuario = a.id_usuario WHERE u.correo = @p0 AND a.accion = 'SolicitarRecuperacionContrasena' AND a.resultado = 'Limitado'",
            Correo("limitada")));
    }

    [Fact]
    public async Task Solicitudes_masivas_desde_una_ip_reciben_429()
    {
        var (cliente, _) = ClienteConCorreo(ajustes: new() { ["Sesion:LimiteRecuperacionPorIp"] = "3" });

        var estados = new List<HttpStatusCode>();
        for (var i = 0; i < 5; i++) estados.Add((await SolicitarAsync(cliente, Correo($"masiva{i}"))).StatusCode);

        Assert.Equal([HttpStatusCode.Accepted, HttpStatusCode.Accepted, HttpStatusCode.Accepted, HttpStatusCode.TooManyRequests, HttpStatusCode.TooManyRequests], estados);
    }

    // ---------- Validación del enlace y restablecimiento ----------

    [Fact]
    public async Task Restablecer_cambia_la_contrasena_una_sola_vez_y_cierra_las_sesiones()
    {
        await api.CrearUsuarioAsync(Correo("olvido"), _org, _rol);
        var (cliente, correo) = ClienteConCorreo();
        var login = await cliente.PostAsJsonAsync("/api/auth/login", new { correo = Correo("olvido"), password = ApiFactory.Contrasena, recordarme = true });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var tokenAcceso = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString();

        var token = await SolicitarTokenAsync(cliente, correo, Correo("olvido"));
        Assert.Equal(HttpStatusCode.NoContent, (await ValidarAsync(cliente, token)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await RestablecerAsync(cliente, token)).StatusCode);

        // Enlace ya utilizado: al cargar el formulario y al enviarlo otra vez.
        await AssertEnlaceAsync(await ValidarAsync(cliente, token), "ENLACE_RECUPERACION_UTILIZADO");
        await AssertEnlaceAsync(await RestablecerAsync(cliente, token, "Otra-Clave-456"), "ENLACE_RECUPERACION_UTILIZADO");

        // Las sesiones previas quedan invalidadas (renovable y token de acceso).
        var renovar = new HttpRequestMessage(HttpMethod.Post, "/api/auth/renovar") { Headers = { { "X-Conecsia-Sesion", "1" } } };
        Assert.Equal(HttpStatusCode.Unauthorized, (await cliente.SendAsync(renovar)).StatusCode);
        using var perfil = new HttpRequestMessage(HttpMethod.Get, "/api/app-modulos/mios");
        perfil.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokenAcceso);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().SendAsync(perfil)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(Correo("olvido"), ApiFactory.Contrasena)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(Correo("olvido"), "Nueva-Clave-123")).StatusCode);
        Assert.Equal(1, await api.ScalarAsync<int>(
            "SELECT count(*)::int FROM auditoria a JOIN usuario u ON u.id_usuario = a.id_usuario WHERE u.correo = @p0 AND a.accion = 'RestablecerContrasena'",
            Correo("olvido")));
    }

    [Fact]
    public async Task Contrasenas_que_no_coinciden_o_no_cumplen_la_politica_no_consumen_el_enlace()
    {
        await api.CrearUsuarioAsync(Correo("politica"), _org, _rol);
        var (cliente, correo) = ClienteConCorreo();
        var token = await SolicitarTokenAsync(cliente, correo, Correo("politica"));

        var distinta = await RestablecerAsync(cliente, token, "Nueva-Clave-123", "Otra-Clave-123");
        Assert.Equal(HttpStatusCode.BadRequest, distinta.StatusCode);
        Assert.Equal("CONTRASENAS_NO_COINCIDEN", await CodigoAsync(distinta));

        foreach (var debil in new[] { "corta1A", "solominusculas1", "SOLOMAYUSCULAS1", "SinNumeros" })
        {
            var respuesta = await RestablecerAsync(cliente, token, debil);
            Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
            Assert.Equal("CONTRASENA_NO_CUMPLE_POLITICA", await CodigoAsync(respuesta));
        }

        // El enlace sigue sirviendo después de los intentos rechazados.
        Assert.Equal(HttpStatusCode.NoContent, (await ValidarAsync(cliente, token)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await RestablecerAsync(cliente, token)).StatusCode);
    }

    [Fact]
    public async Task Token_inexistente_o_manipulado_es_invalido()
    {
        await api.CrearUsuarioAsync(Correo("manipulado"), _org, _rol);
        var (cliente, correo) = ClienteConCorreo();
        var token = await SolicitarTokenAsync(cliente, correo, Correo("manipulado"));
        var manipulado = token[..^1] + (token[^1] == 'A' ? 'B' : 'A');

        await AssertEnlaceAsync(await ValidarAsync(cliente, "token-inexistente"), "ENLACE_RECUPERACION_INVALIDO");
        await AssertEnlaceAsync(await ValidarAsync(cliente, manipulado), "ENLACE_RECUPERACION_INVALIDO");
        await AssertEnlaceAsync(await RestablecerAsync(cliente, manipulado), "ENLACE_RECUPERACION_INVALIDO");
        Assert.Equal(HttpStatusCode.BadRequest, (await ValidarAsync(cliente, "")).StatusCode);
        // El original no se vio afectado.
        Assert.Equal(HttpStatusCode.NoContent, (await ValidarAsync(cliente, token)).StatusCode);
    }

    [Fact]
    public async Task Token_vencido_no_permite_restablecer()
    {
        await api.CrearUsuarioAsync(Correo("vencido"), _org, _rol);
        var (cliente, correo) = ClienteConCorreo();
        var token = await SolicitarTokenAsync(cliente, correo, Correo("vencido"));
        await api.EjecutarAsync(
            "UPDATE recuperacion_contrasena r SET expira_en = now() - interval '1 minute' FROM usuario u WHERE u.id_usuario = r.id_usuario AND u.correo = @p0",
            Correo("vencido"));

        await AssertEnlaceAsync(await ValidarAsync(cliente, token), "ENLACE_RECUPERACION_VENCIDO");
        await AssertEnlaceAsync(await RestablecerAsync(cliente, token), "ENLACE_RECUPERACION_VENCIDO");
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(Correo("vencido"), ApiFactory.Contrasena)).StatusCode);
    }

    [Fact]
    public async Task Envios_simultaneos_del_mismo_enlace_solo_restablecen_una_vez()
    {
        await api.CrearUsuarioAsync(Correo("concurrente"), _org, _rol);
        var (cliente, correo) = ClienteConCorreo();
        var token = await SolicitarTokenAsync(cliente, correo, Correo("concurrente"));

        var respuestas = await Task.WhenAll(Enumerable.Range(0, 5).Select(i => RestablecerAsync(cliente, token, $"Paralela-Clave-{i}0")));

        Assert.Single(respuestas, r => r.StatusCode == HttpStatusCode.NoContent);
        Assert.All(respuestas.Where(r => r.StatusCode != HttpStatusCode.NoContent), r => Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode));
    }

    [Fact]
    public async Task Usuario_inactivo_no_puede_usar_el_enlace()
    {
        await api.CrearUsuarioAsync(Correo("inactivo"), _org, _rol);
        var (cliente, correo) = ClienteConCorreo();
        var token = await SolicitarTokenAsync(cliente, correo, Correo("inactivo"));
        await api.EjecutarAsync("UPDATE usuario SET activo = false WHERE correo = @p0", Correo("inactivo"));

        await AssertEnlaceAsync(await ValidarAsync(cliente, token), "ENLACE_RECUPERACION_INVALIDO");
        await AssertEnlaceAsync(await RestablecerAsync(cliente, token), "ENLACE_RECUPERACION_INVALIDO");
    }
}
