namespace Logistica.Agentes.Api.Autenticacion;

public sealed class ConfiguracionJwt
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = string.Empty;

    public string Audience { get; set; } = string.Empty;

    public string PrivateKeyPath { get; set; } = string.Empty;

    public string PublicKeyPath { get; set; } = string.Empty;
}

public sealed class ConfiguracionBootstrapAutorizacion
{
    public const string SectionName = "AuthBootstrap";

    public bool Enabled { get; set; }

    public string? AdministratorPassword { get; set; }

    public string? LogisticsPassword { get; set; }
}

public sealed class AutenticacionNoConfiguradaException(
    string message,
    Exception? innerException = null) : Exception(message, innerException);
