using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Logistica.Agentes.Api.Autenticacion;

public sealed class MaterialClavesJwt(IOptions<ConfiguracionJwt> configuracion) : IDisposable
{
    private readonly object _sincronizacion = new();
    private RSA? _clavePublica;
    private string? _rutaClavePublica;

    public RSA? ObtenerClavePublica()
    {
        var ruta = configuracion.Value.PublicKeyPath;
        if (string.IsNullOrWhiteSpace(ruta))
        {
            return null;
        }

        lock (_sincronizacion)
        {
            if (_clavePublica is not null &&
                string.Equals(_rutaClavePublica, ruta, StringComparison.Ordinal))
            {
                return _clavePublica;
            }

            _clavePublica?.Dispose();
            _clavePublica = CargarRsa(ruta, requiereClavePrivada: false);
            _rutaClavePublica = ruta;
            return _clavePublica;
        }
    }

    public RSA CargarClavePrivada()
    {
        var ruta = configuracion.Value.PrivateKeyPath;
        if (string.IsNullOrWhiteSpace(ruta))
        {
            throw new AutenticacionNoConfiguradaException(
                "No está configurada la clave privada JWT.");
        }

        return CargarRsa(ruta, requiereClavePrivada: true);
    }

    public static void ValidarParDeClaves(RSA clavePrivada, RSA clavePublica)
    {
        var parametrosPrivados = clavePrivada.ExportParameters(false);
        var parametrosPublicos = clavePublica.ExportParameters(false);
        if (parametrosPrivados.Modulus is null ||
            parametrosPublicos.Modulus is null ||
            parametrosPrivados.Exponent is null ||
            parametrosPublicos.Exponent is null ||
            !parametrosPrivados.Modulus.SequenceEqual(parametrosPublicos.Modulus) ||
            !parametrosPrivados.Exponent.SequenceEqual(parametrosPublicos.Exponent))
        {
            throw new AutenticacionNoConfiguradaException(
                "Las claves JWT privada y pública no forman un par.");
        }
    }

    public void Dispose()
    {
        lock (_sincronizacion)
        {
            _clavePublica?.Dispose();
            _clavePublica = null;
            _rutaClavePublica = null;
        }
    }

    private static RSA CargarRsa(string ruta, bool requiereClavePrivada)
    {
        if (!Path.IsPathRooted(ruta))
        {
            throw new AutenticacionNoConfiguradaException(
                "Las rutas de claves JWT deben ser absolutas.");
        }

        RSA? rsa = null;
        try
        {
            rsa = RSA.Create();
            var pem = File.ReadAllText(ruta);
            rsa.ImportFromPem(pem);

            if (requiereClavePrivada && !pem.Contains("PRIVATE KEY", StringComparison.Ordinal))
            {
                throw new AutenticacionNoConfiguradaException(
                    "El archivo de firma JWT no contiene una clave privada.");
            }

            if (!requiereClavePrivada && pem.Contains("PRIVATE KEY", StringComparison.Ordinal))
            {
                throw new AutenticacionNoConfiguradaException(
                    "El archivo de validación JWT debe contener únicamente la clave pública.");
            }

            if (rsa.KeySize < 2048)
            {
                throw new AutenticacionNoConfiguradaException(
                    "Las claves RSA JWT deben tener al menos 2048 bits.");
            }

            return rsa;
        }
        catch (AutenticacionNoConfiguradaException)
        {
            rsa?.Dispose();
            throw;
        }
        catch (Exception exception) when (
            exception is IOException or
            UnauthorizedAccessException or
            CryptographicException or
            ArgumentException)
        {
            rsa?.Dispose();
            throw new AutenticacionNoConfiguradaException(
                "No se pudo cargar una clave JWT desde la configuración externa.",
                exception);
        }
    }
}
