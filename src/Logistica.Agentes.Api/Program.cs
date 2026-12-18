using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using System.Net;
using Logistica.Agentes.Api.Swagger;
using Logistica.Agentes.Api;
using Logistica.Agentes.Api.Autenticacion;
using Logistica.Agentes.Api.Conversaciones;
using Logistica.Agentes.Api.Endpoints;
using Logistica.Agentes.Aplicacion.Pedidos;
using Logistica.Agentes.Aplicacion.Manufactura;
using Logistica.Agentes.Infraestructura.Persistencia;
using Logistica.Agentes.Infraestructura.Persistencia.Autorizacion;
using Logistica.Agentes.Dominio;
using Logistica.Agentes.IA;
using Logistica.Agentes.IA.Configuracion;
using Logistica.Agentes.Rag;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// Opt-in only: ForwardedHeaders__KnownProxies__N and/or ForwardedHeaders__KnownNetworks__N.
// The trusted proxy must strip or overwrite client-supplied X-Forwarded-For.
var trustedProxyAddresses = builder.Configuration
	.GetSection("ForwardedHeaders:KnownProxies")
	.Get<string[]>() ?? [];
var trustedProxyNetworks = builder.Configuration
	.GetSection("ForwardedHeaders:KnownNetworks")
	.Get<string[]>() ?? [];
var forwardedHeadersEnabled = trustedProxyAddresses.Length > 0 ||
	trustedProxyNetworks.Length > 0;
var parsedTrustedProxyAddresses = new List<IPAddress>();
foreach (var value in trustedProxyAddresses)
{
	if (!IPAddress.TryParse(value, out var address))
	{
		throw new InvalidOperationException(
			"ForwardedHeaders:KnownProxies contiene una dirección IP inválida.");
	}

	parsedTrustedProxyAddresses.Add(address);
}

var parsedTrustedProxyNetworks = new List<System.Net.IPNetwork>();
foreach (var value in trustedProxyNetworks)
{
	if (!System.Net.IPNetwork.TryParse(value, out var network))
	{
		throw new InvalidOperationException(
			"ForwardedHeaders:KnownNetworks contiene una red CIDR inválida.");
	}

	parsedTrustedProxyNetworks.Add(network);
}

if (forwardedHeadersEnabled)
{
	builder.Services.Configure<ForwardedHeadersOptions>(options =>
	{
		options.ForwardedHeaders = ForwardedHeaders.XForwardedFor;
		options.ForwardLimit = 1;
		options.KnownProxies.Clear();
		options.KnownIPNetworks.Clear();

		foreach (var address in parsedTrustedProxyAddresses)
		{
			options.KnownProxies.Add(address);
		}

		foreach (var network in parsedTrustedProxyNetworks)
		{
			options.KnownIPNetworks.Add(network);
		}
	});
}

builder.Services.Configure<ConfiguracionJwt>(
	builder.Configuration.GetSection(ConfiguracionJwt.SectionName));
builder.Services.Configure<ConfiguracionBootstrapAutorizacion>(
	builder.Configuration.GetSection(ConfiguracionBootstrapAutorizacion.SectionName));
builder.Services.AddSingleton<MaterialClavesJwt>();
builder.Services.AddScoped<AutenticadorUsuarios>();
builder.Services.AddSingleton<EmisorJwt>();
builder.Services.AddScoped<IRepositorioAutorizacion, RepositorioAutorizacionPostgres>();
builder.Services.AddScoped<IAuthorizationHandler, AccesoFuncionalidadHandler>();
builder.Services.AddScoped<IPasswordHasher<UsuarioAutorizacion>, PasswordHasher<UsuarioAutorizacion>>();
builder.Services
	.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
	.AddJwtBearer();
builder.Services.AddSingleton<IConfigureOptions<JwtBearerOptions>, ConfiguradorJwtBearer>();
builder.Services.AddAuthorization(options =>
{
	options.FallbackPolicy = new AuthorizationPolicyBuilder()
		.RequireAuthenticatedUser()
		.AddRequirements(new AccesoFuncionalidadRequirement(null))
		.Build();
	options.AddPolicy(
		PoliticasAutorizacion.Pedidos,
		policy => policy
			.RequireAuthenticatedUser()
			.AddRequirements(new AccesoFuncionalidadRequirement(FuncionalidadesApi.Pedidos)));
	options.AddPolicy(
		PoliticasAutorizacion.Agentes,
		policy => policy
			.RequireAuthenticatedUser()
			.AddRequirements(new AccesoFuncionalidadRequirement(FuncionalidadesApi.Agentes)));
	options.AddPolicy(
		PoliticasAutorizacion.Manufactura,
		policy => policy
			.RequireAuthenticatedUser()
			.AddRequirements(new AccesoFuncionalidadRequirement(FuncionalidadesApi.Manufactura)));
	options.AddPolicy(
		PoliticasAutorizacion.Rag,
		policy => policy
			.RequireAuthenticatedUser()
			.AddRequirements(new AccesoFuncionalidadRequirement(FuncionalidadesApi.Rag)));
});
builder.Services.AddRateLimiter(options =>
{
	options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
	options.OnRejected = async (context, cancellationToken) =>
	{
		context.HttpContext.Response.ContentType = "application/problem+json";
		await context.HttpContext.Response.WriteAsJsonAsync(
			new ProblemDetails
			{
				Status = StatusCodes.Status429TooManyRequests,
				Title = "Demasiadas solicitudes",
				Detail = "Se superó el límite de intentos. Intente más tarde."
			},
			cancellationToken);
	};
	options.AddPolicy(
		AutenticacionEndpoints.PoliticaRateLimitLogin,
		context => RateLimitPartition.GetFixedWindowLimiter(
			context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
			_ => new FixedWindowRateLimiterOptions
			{
				PermitLimit = 5,
				Window = TimeSpan.FromMinutes(1),
				QueueLimit = 0,
				AutoReplenishment = true
			}));
});

builder.Services.AddLogisticaPostgres(builder.Configuration);
if (builder.Configuration.GetValue<bool>(
		$"{ConfiguracionBootstrapAutorizacion.SectionName}:Enabled"))
{
	builder.Services.AddHostedService<InicializadorUsuariosAutorizacion>();
}
builder.Services.AddScoped<IPedidos, Pedidos>();
builder.Services.AddScoped<IManufactura, Manufactura>();
builder.Services.AddAgenteLogistico(builder.Configuration);
builder.Services.AddSingleton<FragmentadorTextoRag>();
builder.Services.AddScoped<IIngestorDocumentosRag, IngestorDocumentosRag>();
builder.Services.AddScoped<IBuscadorRag, BuscadorSemanticoRag>();
builder.Services.AddSingleton<ConversacionStore>();
builder.Services.AddHealthChecks()
	.AddCheck("self", () => HealthCheckResult.Healthy(), tags: ["live"])
	.AddCheck<PostgreSqlHealthCheck>("postgres", tags: ["ready"]);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
	options.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.OpenApiSecurityScheme
	{
		Type = Microsoft.OpenApi.SecuritySchemeType.Http,
		Scheme = "bearer",
		BearerFormat = "JWT",
		Description = "Pegue el accessToken obtenido en POST /api/auth/token."
	});
	options.OperationFilter<BearerSecurityOperationFilter>();
});
builder.Services.ConfigureHttpJsonOptions(options =>
	options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();
var exceptionLogger = app.Services
	.GetRequiredService<ILoggerFactory>()
	.CreateLogger("Logistica.Agentes.Api.ExceptionHandler");

app.UseExceptionHandler(errorApp => errorApp.Run(async context =>
{
	var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
	if (exception is not null)
	{
		exceptionLogger.LogError(exception, "Unhandled API request exception.");
	}

	var errorDeSolicitud = exception switch
	{
		ExcepcionDominio => (StatusCodes.Status400BadRequest, "Solicitud inválida", exception.Message),
		ArgumentException => (StatusCodes.Status400BadRequest, "Solicitud inválida", exception.Message),
		AgenteLogisticoNoConfiguradoException => (
			StatusCodes.Status503ServiceUnavailable,
			"Agente no disponible",
			exception.Message),
		AgentRuntimeNoConfiguradoException => (
			StatusCodes.Status503ServiceUnavailable,
			"Agente no disponible",
			exception.Message),
		GeminiProviderException => (
			StatusCodes.Status503ServiceUnavailable,
			"Proveedor Gemini no disponible",
			exception.Message),
		ErrorProveedorEmbeddingsRag => (
			StatusCodes.Status503ServiceUnavailable,
			"Proveedor de embeddings no disponible",
			exception.Message),
		BadHttpRequestException error => (error.StatusCode, "Solicitud inválida", error.Message),
		_ => (StatusCodes.Status500InternalServerError, "Error interno", "Ocurrió un error inesperado.")
	};
	var problem = new ProblemDetails
	{
		Status = errorDeSolicitud.Item1,
		Title = errorDeSolicitud.Item2,
		Detail = errorDeSolicitud.Item3
	};

	context.Response.StatusCode = problem.Status.Value;
	await context.Response.WriteAsJsonAsync(problem);
}));

if (forwardedHeadersEnabled)
{
	app.UseForwardedHeaders();
}

if (app.Environment.IsDevelopment())
{
	app.UseSwagger();
	app.UseSwaggerUI();
}

app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapLogisticaEndpoints();
app.MapManufacturaEndpoints();
app.MapAgenteEndpoints();
app.MapRagEndpoints();
app.MapAutenticacionEndpoints();
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
	Predicate = registration => registration.Tags.Contains("live")
}).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
	Predicate = registration => registration.Tags.Contains("ready")
}).AllowAnonymous();

app.Run();

public partial class Program
{
}
