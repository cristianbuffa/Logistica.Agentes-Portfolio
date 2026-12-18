using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Logistica.Agentes.Aplicacion.Pedidos;
using Logistica.Agentes.Api.Autenticacion;
using Logistica.Agentes.Api.Endpoints;
using Logistica.Agentes.Infraestructura.Persistencia.Autorizacion;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.TestHost;

namespace Logistica.Agentes.IntegrationTests;

public sealed class AutenticacionJwtTests
{
    private const string Emisor = "https://issuer.test.invalid";
    private const string Audiencia = "logistica-api-test";
    private const string ContrasenaValida = "demo-test-password";

    [Fact]
    public async Task Token_EmiteJwtRS256ParaCredencialesValidas()
    {
        using var host = CrearAplicacion();
        using var client = host.Factory.CreateClient();

        using var response = await SolicitarTokenAsync(client, "usuario-demo", ContrasenaValida);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var token = await response.Content.ReadFromJsonAsync<TokenEmitido>();
        Assert.NotNull(token);
        Assert.Equal("Bearer", token.TokenType);
        Assert.InRange(
            token.ExpiresAtUtc,
            DateTimeOffset.UtcNow.AddMinutes(14),
            DateTimeOffset.UtcNow.AddMinutes(15).AddSeconds(2));
        Assert.True(new JwtSecurityTokenHandler().ReadJwtToken(token.AccessToken)
            .Header.Alg == SecurityAlgorithms.RsaSha256);
    }

    [Fact]
    public async Task Endpoints_ExigenBearerYAceptanTokenEmitido()
    {
        using var host = CrearAplicacion();
        using var client = host.Factory.CreateClient();

        using var sinToken = await client.GetAsync("/api/agentes");
        Assert.Equal(HttpStatusCode.Unauthorized, sinToken.StatusCode);

        using var respuestaToken = await SolicitarTokenAsync(
            client,
            "usuario-demo",
            ContrasenaValida);
        Assert.Equal(HttpStatusCode.OK, respuestaToken.StatusCode);
        var token = await respuestaToken.Content.ReadFromJsonAsync<TokenEmitido>();
        Assert.NotNull(token);

        using var solicitud = new HttpRequestMessage(HttpMethod.Get, "/api/agentes");
        solicitud.Headers.Authorization =
            new AuthenticationHeaderValue(token.TokenType, token.AccessToken);
        using var autenticado = await client.SendAsync(solicitud);

        Assert.Equal(HttpStatusCode.OK, autenticado.StatusCode);
    }

    [Fact]
    public async Task Autorizacion_LogisticaAccedeAPedidosPeroNoAAgentesYAdministradorAccede()
    {
        using var host = CrearAplicacion(incluirPedidosDePrueba: true);
        using var client = host.Factory.CreateClient();

        var tokenLogistica = await ObtenerTokenAsync(client, "usuario_logistica");
        using var pedidos = await SolicitarConBearerAsync(
            client,
            HttpMethod.Get,
            "/api/pedidos",
            tokenLogistica);
        using var agentesLogistica = await SolicitarConBearerAsync(
            client,
            HttpMethod.Get,
            "/api/agentes",
            tokenLogistica);

        Assert.Equal(HttpStatusCode.OK, pedidos.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, agentesLogistica.StatusCode);

        var tokenAdministrador = await ObtenerTokenAsync(client, "usuario-demo");
        using var agentesAdministrador = await SolicitarConBearerAsync(
            client,
            HttpMethod.Get,
            "/api/agentes",
            tokenAdministrador);
        Assert.Equal(HttpStatusCode.OK, agentesAdministrador.StatusCode);
    }

    [Fact]
    public async Task Token_RechazaContrasenaIncorrecta()
    {
        using var host = CrearAplicacion();
        using var client = host.Factory.CreateClient();

        using var response = await SolicitarTokenAsync(client, "usuario-demo", "incorrecta");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("Credenciales inválidas", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Token_RechazaUsuarioInexistente()
    {
        using var host = CrearAplicacion();
        using var client = host.Factory.CreateClient();

        using var response = await SolicitarTokenAsync(client, "no-existe", ContrasenaValida);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("Credenciales inválidas", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Token_RechazaUsuarioDeshabilitado()
    {
        using var host = CrearAplicacion();
        using var client = host.Factory.CreateClient();

        using var response = await SolicitarTokenAsync(
            client,
            "usuario-deshabilitado",
            ContrasenaValida);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("Credenciales inválidas", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Token_ErroresNoRevelanSiElUsuarioExiste()
    {
        using var host = CrearAplicacion();
        using var client = host.Factory.CreateClient();

        using var incorrecta = await SolicitarTokenAsync(client, "usuario-demo", "incorrecta");
        using var inexistente = await SolicitarTokenAsync(client, "no-existe", ContrasenaValida);
        using var deshabilitado = await SolicitarTokenAsync(
            client,
            "usuario-deshabilitado",
            ContrasenaValida);

        Assert.Equal(HttpStatusCode.Unauthorized, incorrecta.StatusCode);
        Assert.Equal(
            await LeerDetalleCredencialesAsync(incorrecta),
            await LeerDetalleCredencialesAsync(inexistente));
        Assert.Equal(
            await LeerDetalleCredencialesAsync(incorrecta),
            await LeerDetalleCredencialesAsync(deshabilitado));
    }

    [Fact]
    public async Task JwtBearer_AutenticaTokenEmitidoYContieneClaimsRequeridos()
    {
        using var host = CrearAplicacion();
        using var client = host.Factory.CreateClient();
        using var response = await SolicitarTokenAsync(client, "usuario-demo", ContrasenaValida);
        var tokenEmitido = await response.Content.ReadFromJsonAsync<TokenEmitido>();
        Assert.NotNull(tokenEmitido);

        var resultado = await AutenticarBearerAsync(host.Factory.Services, tokenEmitido.AccessToken);

        Assert.True(resultado.Succeeded);
        var principal = Assert.IsAssignableFrom<ClaimsPrincipal>(resultado.Principal);
        Assert.Equal("11111111-1111-1111-1111-111111111111", principal.FindFirst("sub")?.Value);
        Assert.Contains(
            principal.Claims,
            claim => claim.Type == "role" && claim.Value == RolesAutorizacion.Administrador);

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(tokenEmitido.AccessToken);
        Assert.Equal(Emisor, jwt.Issuer);
        Assert.Contains(Audiencia, jwt.Audiences);
        Assert.False(string.IsNullOrWhiteSpace(jwt.Id));
        Assert.True(jwt.ValidFrom > DateTime.MinValue);
        Assert.True(jwt.ValidTo > DateTime.UtcNow);
        Assert.Contains(jwt.Payload.Keys, key => key == JwtRegisteredClaimNames.Iat);
        Assert.Contains(jwt.Payload.Keys, key => key == JwtRegisteredClaimNames.Nbf);
        Assert.Contains(jwt.Payload.Keys, key => key == JwtRegisteredClaimNames.Exp);
        Assert.Contains(jwt.Payload.Keys, key => key == JwtRegisteredClaimNames.Jti);
    }

    [Fact]
    public async Task JwtBearer_RechazaTokenExpirado()
    {
        using var host = CrearAplicacion();
        var token = CrearToken(
            host.SigningKey,
            Emisor,
            Audiencia,
            DateTime.UtcNow.AddMinutes(-10),
            DateTime.UtcNow.AddMinutes(-5));

        var resultado = await AutenticarBearerAsync(host.Factory.Services, token);

        Assert.False(resultado.Succeeded);
    }

    [Fact]
    public async Task JwtBearer_RechazaAlgoritmoDistintoDeRS256()
    {
        using var host = CrearAplicacion();
        var ahora = DateTime.UtcNow;
        var token = CrearTokenHs256(
            Emisor,
            Audiencia,
            ahora,
            ahora.AddMinutes(5));

        var resultado = await AutenticarBearerAsync(host.Factory.Services, token);

        Assert.False(resultado.Succeeded);
    }

    [Fact]
    public async Task JwtBearer_RechazaFirmaInvalida()
    {
        using var host = CrearAplicacion();
        using var otraClave = RSA.Create(2048);
        var ahora = DateTime.UtcNow;
        var token = CrearToken(
            otraClave,
            Emisor,
            Audiencia,
            ahora,
            ahora.AddMinutes(5));

        var resultado = await AutenticarBearerAsync(host.Factory.Services, token);

        Assert.False(resultado.Succeeded);
    }

    [Fact]
    public async Task Token_RechazaClaveRsaMenorDe2048Bits()
    {
        using var host = CrearAplicacion(tamanoClave: 1024);
        using var client = host.Factory.CreateClient();

        using var response = await SolicitarTokenAsync(client, "usuario-demo", ContrasenaValida);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("El servicio de autenticación no está configurado.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Token_RechazaClavesPublicaYPrivadaQueNoFormanPar()
    {
        using var host = CrearAplicacion(clavePublicaDistinta: true);
        using var client = host.Factory.CreateClient();

        using var response = await SolicitarTokenAsync(client, "usuario-demo", ContrasenaValida);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("El servicio de autenticación no está configurado.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Token_ConfigClaveInvalidaNoRevelaInformacionSensible()
    {
        const string materialSensibleFicticio = "CONTENIDO-CLAVE-TEST-NO-REAL";
        using var host = CrearAplicacion(contenidoClavePublica: materialSensibleFicticio);
        using var client = host.Factory.CreateClient();

        using var response = await SolicitarTokenAsync(client, "usuario-demo", ContrasenaValida);
        var contenido = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("El servicio de autenticación no está configurado.", contenido);
        Assert.DoesNotContain(materialSensibleFicticio, contenido, StringComparison.Ordinal);
        Assert.DoesNotContain(host.DirectorioTemporal, contenido, StringComparison.Ordinal);
    }

    [Fact]
    public async Task JwtBearer_RechazaIssuerIncorrecto()
    {
        using var host = CrearAplicacion();
        var ahora = DateTime.UtcNow;
        var token = CrearToken(
            host.SigningKey,
            "https://otro-issuer.test.invalid",
            Audiencia,
            ahora,
            ahora.AddMinutes(5));

        var resultado = await AutenticarBearerAsync(host.Factory.Services, token);

        Assert.False(resultado.Succeeded);
    }

    [Fact]
    public async Task JwtBearer_RechazaAudienceIncorrecta()
    {
        using var host = CrearAplicacion();
        var ahora = DateTime.UtcNow;
        var token = CrearToken(
            host.SigningKey,
            Emisor,
            "otra-audiencia",
            ahora,
            ahora.AddMinutes(5));

        var resultado = await AutenticarBearerAsync(host.Factory.Services, token);

        Assert.False(resultado.Succeeded);
    }

    [Fact]
    public async Task Token_NoIncluyeLaContrasenaEnElJwt()
    {
        using var host = CrearAplicacion();
        using var client = host.Factory.CreateClient();
        using var response = await SolicitarTokenAsync(client, "usuario-demo", ContrasenaValida);
        var token = await response.Content.ReadFromJsonAsync<TokenEmitido>();
        Assert.NotNull(token);

        Assert.DoesNotContain(ContrasenaValida, token.AccessToken, StringComparison.Ordinal);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token.AccessToken);
        Assert.DoesNotContain(jwt.Claims, claim =>
            claim.Type.Contains("password", StringComparison.OrdinalIgnoreCase) ||
            claim.Value == ContrasenaValida);
    }

    [Fact]
    public async Task Token_AplicaRateLimitPorDireccionRemota()
    {
        using var host = CrearAplicacion();
        using var client = host.Factory.CreateClient();

        for (var intento = 0; intento < 5; intento++)
        {
            using var response = await SolicitarTokenAsync(
                client,
                "no-existe",
                ContrasenaValida,
                $"198.51.100.{intento + 1}");
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        using var limitado = await SolicitarTokenAsync(
            client,
            "no-existe",
            ContrasenaValida,
            "198.51.100.200");

        Assert.Equal(HttpStatusCode.TooManyRequests, limitado.StatusCode);
    }

    [Fact]
    public async Task Token_UsaIpReenviadaSoloDesdeRedDeProxyConfiable()
    {
        using var host = CrearAplicacion(configurarProxyConfiable: true);
        using var client = host.Factory.CreateClient();

        for (var intento = 0; intento < 5; intento++)
        {
            using var response = await SolicitarTokenAsync(
                client,
                "no-existe",
                ContrasenaValida,
                "198.51.100.10");
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        using var limitado = await SolicitarTokenAsync(
            client,
            "no-existe",
            ContrasenaValida,
            "198.51.100.10");
        using var otraIp = await SolicitarTokenAsync(
            client,
            "no-existe",
            ContrasenaValida,
            "198.51.100.11");

        Assert.Equal(HttpStatusCode.TooManyRequests, limitado.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, otraIp.StatusCode);
    }

    private static async Task<HttpResponseMessage> SolicitarTokenAsync(
        HttpClient client,
        string username,
        string password,
        string? forwardedFor = null)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "/api/auth/token")
        {
            Content = JsonContent.Create(new SolicitudToken(username, password))
        };
        if (forwardedFor is not null)
        {
            request.Headers.TryAddWithoutValidation("X-Forwarded-For", forwardedFor);
        }

        return await client.SendAsync(request);
    }

    private static async Task<string> ObtenerTokenAsync(HttpClient client, string username)
    {
        using var response = await SolicitarTokenAsync(client, username, ContrasenaValida);
        Assert.True(
            response.StatusCode == HttpStatusCode.OK,
            await response.Content.ReadAsStringAsync());
        var token = await response.Content.ReadFromJsonAsync<TokenEmitido>();
        return Assert.IsType<TokenEmitido>(token).AccessToken;
    }

    private static Task<HttpResponseMessage> SolicitarConBearerAsync(
        HttpClient client,
        HttpMethod metodo,
        string ruta,
        string token)
    {
        var request = new HttpRequestMessage(metodo, ruta);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client.SendAsync(request);
    }

    private static async Task<string> LeerDetalleCredencialesAsync(
        HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        return $"{root.GetProperty("title").GetString()}|{root.GetProperty("detail").GetString()}";
    }

    private static async Task<AuthenticateResult> AutenticarBearerAsync(
        IServiceProvider services,
        string token)
    {
        var authenticationService = services.GetRequiredService<IAuthenticationService>();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Headers.Authorization = $"Bearer {token}";

        return await authenticationService.AuthenticateAsync(
            context,
            JwtBearerDefaults.AuthenticationScheme);
    }

    private static string CrearToken(
        RSA signingKey,
        string issuer,
        string audience,
        DateTime notBefore,
        DateTime expires)
    {
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, "test-user"),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
                new Claim("role", "demo-test")
            ]),
            IssuedAt = notBefore,
            NotBefore = notBefore,
            Expires = expires,
            SigningCredentials = new SigningCredentials(
                new RsaSecurityKey(signingKey),
                SecurityAlgorithms.RsaSha256)
        };

        return new JwtSecurityTokenHandler().WriteToken(
            new JwtSecurityTokenHandler().CreateToken(descriptor));
    }

    private static string CrearTokenHs256(
        string issuer,
        string audience,
        DateTime notBefore,
        DateTime expires)
    {
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, "test-user"),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
            ]),
            IssuedAt = notBefore,
            NotBefore = notBefore,
            Expires = expires,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32)),
                SecurityAlgorithms.HmacSha256)
        };

        return new JwtSecurityTokenHandler().WriteToken(
            new JwtSecurityTokenHandler().CreateToken(descriptor));
    }

    private static TestHost CrearAplicacion(
        int tamanoClave = 2048,
        bool clavePublicaDistinta = false,
        string? contenidoClavePublica = null,
        bool configurarProxyConfiable = false,
        bool incluirPedidosDePrueba = false)
    {
        var directorio = Path.Combine(
            Path.GetTempPath(),
            $"logistica-jwt-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directorio);

        var signingKey = RSA.Create(tamanoClave);
        var privateKeyPath = Path.Combine(directorio, "private.pem");
        var publicKeyPath = Path.Combine(directorio, "public.pem");
        File.WriteAllText(privateKeyPath, signingKey.ExportPkcs8PrivateKeyPem());
        if (contenidoClavePublica is not null)
        {
            File.WriteAllText(publicKeyPath, contenidoClavePublica);
        }
        else if (clavePublicaDistinta)
        {
            using var otraClave = RSA.Create(2048);
            File.WriteAllText(publicKeyPath, otraClave.ExportSubjectPublicKeyInfoPem());
        }
        else
        {
            File.WriteAllText(publicKeyPath, signingKey.ExportSubjectPublicKeyInfoPem());
        }

        var hasher = new PasswordHasher<UsuarioAutorizacion>();
        var usuarioHabilitado = new UsuarioAutorizacion
        {
            Id = Guid.Parse("11111111-1111-1111-1111-111111111111"),
            NombreUsuario = "usuario-demo",
            Habilitado = true
        };
        usuarioHabilitado.HashContrasena = hasher.HashPassword(
            usuarioHabilitado,
            ContrasenaValida);

        var usuarioDeshabilitado = new UsuarioAutorizacion
        {
            Id = Guid.Parse("22222222-2222-2222-2222-222222222222"),
            NombreUsuario = "usuario-deshabilitado",
            Habilitado = false
        };
        usuarioDeshabilitado.HashContrasena = hasher.HashPassword(
            usuarioDeshabilitado,
            ContrasenaValida);

        var usuarioLogistica = new UsuarioAutorizacion
        {
            Id = Guid.Parse("33333333-3333-3333-3333-333333333333"),
            NombreUsuario = "usuario_logistica",
            Habilitado = true
        };
        usuarioLogistica.HashContrasena = hasher.HashPassword(
            usuarioLogistica,
            ContrasenaValida);
        var repositorioAutorizacion = new RepositorioAutorizacionDePrueba(
            [
                new CredencialesUsuario(
                    usuarioHabilitado.Id,
                    usuarioHabilitado.NombreUsuario,
                    usuarioHabilitado.HashContrasena,
                    usuarioHabilitado.Habilitado,
                    [RolesAutorizacion.Administrador]),
                new CredencialesUsuario(
                    usuarioDeshabilitado.Id,
                    usuarioDeshabilitado.NombreUsuario,
                    usuarioDeshabilitado.HashContrasena,
                    usuarioDeshabilitado.Habilitado,
                    [RolesAutorizacion.Administrador]),
                new CredencialesUsuario(
                    usuarioLogistica.Id,
                    usuarioLogistica.NombreUsuario,
                    usuarioLogistica.HashContrasena,
                    usuarioLogistica.Habilitado,
                    [RolesAutorizacion.OperadorLogistica])
            ]);

        var valores = new Dictionary<string, string?>
        {
            ["Jwt:Issuer"] = Emisor,
            ["Jwt:Audience"] = Audiencia,
            ["Jwt:PrivateKeyPath"] = privateKeyPath,
            ["Jwt:PublicKeyPath"] = publicKeyPath,
            ["ConnectionStrings:LogisticaDb"] =
                "Host=localhost;Database=test;Username=test;Password=test"
        };
        if (configurarProxyConfiable)
        {
            valores["ForwardedHeaders:KnownNetworks:0"] = "127.0.0.0/8";
            valores["ForwardedHeaders:KnownNetworks:1"] = "::1/128";
            valores["ForwardedHeaders:KnownNetworks:2"] = "::ffff:127.0.0.0/104";
        }

        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting(
                "ConnectionStrings:LogisticaDb",
                "Host=localhost;Database=test;Username=test;Password=test");
            if (configurarProxyConfiable)
            {
                builder.UseSetting("ForwardedHeaders:KnownNetworks:0", "127.0.0.0/8");
                builder.UseSetting("ForwardedHeaders:KnownNetworks:1", "::1/128");
                builder.UseSetting("ForwardedHeaders:KnownNetworks:2", "::ffff:127.0.0.0/104");
            }
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(valores));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IRepositorioAutorizacion>();
                services.AddSingleton<IRepositorioAutorizacion>(repositorioAutorizacion);
                if (incluirPedidosDePrueba)
                {
                    services.RemoveAll<IPedidos>();
                    services.AddSingleton<IPedidos, PedidosDePrueba>();
                }
            });
        });

        return new TestHost(factory, signingKey, directorio);
    }

    private sealed class RepositorioAutorizacionDePrueba(
        IReadOnlyCollection<CredencialesUsuario> usuarios) : IRepositorioAutorizacion
    {
        public Task<CredencialesUsuario?> ObtenerCredencialesAsync(
            string nombreUsuario,
            CancellationToken cancellationToken) =>
            Task.FromResult(usuarios.SingleOrDefault(
                usuario => usuario.NombreUsuario == nombreUsuario));

        public Task<bool> TieneAccesoAsync(
            Guid usuarioId,
            string? funcionalidad,
            CancellationToken cancellationToken)
        {
            var usuario = usuarios.SingleOrDefault(candidato =>
                candidato.Id == usuarioId && candidato.Habilitado);
            var puedeAcceder = usuario?.Roles.Contains(RolesAutorizacion.Administrador) == true ||
                (funcionalidad == FuncionalidadesApi.Pedidos &&
                 usuario?.Roles.Contains(RolesAutorizacion.OperadorLogistica) == true);
            return Task.FromResult(puedeAcceder);
        }
    }

    private sealed class PedidosDePrueba : IPedidos
    {
        public Task<PedidoDto> CrearAsync(
            CrearPedidoCommand command,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<PedidoDto>> ListarAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PedidoDto>>([]);

        public Task<IReadOnlyList<EntregaDemoradaDto>> ListarEntregasDemoradasAsync(
            DateTimeOffset fechaReferencia,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<EntregaDemoradaDto>>([]);

        public Task<PedidoDto?> ObtenerPorIdAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult<PedidoDto?>(null);

        public Task<PedidoDto?> CambiarEstadoEntregaAsync(
            Guid pedidoId,
            Logistica.Agentes.Dominio.Entregas.EstadoEntrega estado,
            DateTimeOffset? fechaCambio,
            CancellationToken cancellationToken) =>
            Task.FromResult<PedidoDto?>(null);

        public Task<PedidoDto?> RegistrarEntregaAsync(
            Guid pedidoId,
            DateTimeOffset fechaEntregaReal,
            CancellationToken cancellationToken) =>
            Task.FromResult<PedidoDto?>(null);
    }

    private sealed class TestHost(
        WebApplicationFactory<Program> factory,
        RSA signingKey,
        string temporaryDirectory) : IDisposable
    {
        public WebApplicationFactory<Program> Factory { get; } = factory;

        public RSA SigningKey { get; } = signingKey;

        public string DirectorioTemporal { get; } = temporaryDirectory;

        public void Dispose()
        {
            Factory.Dispose();
            SigningKey.Dispose();
            Directory.Delete(DirectorioTemporal, recursive: true);
        }
    }
}
