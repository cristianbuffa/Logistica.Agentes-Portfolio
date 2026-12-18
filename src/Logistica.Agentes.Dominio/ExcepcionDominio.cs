namespace Logistica.Agentes.Dominio;

public sealed class ExcepcionDominio : Exception
{
    public ExcepcionDominio(string message)
        : base(message)
    {
    }
}
