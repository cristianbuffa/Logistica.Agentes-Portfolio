namespace Logistica.Agentes.Rag;

public sealed class FragmentadorTextoRag
{
    public IReadOnlyList<string> Fragmentar(
        string contenido,
        int maxCaracteres,
        int caracteresSolapamiento)
    {
        ArgumentNullException.ThrowIfNull(contenido);
        if (maxCaracteres <= 0 ||
            caracteresSolapamiento < 0 ||
            caracteresSolapamiento >= maxCaracteres)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxCaracteres),
                "El tamaño del fragmento debe ser positivo y mayor que el solapamiento.");
        }

        var texto = contenido
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Trim();
        if (texto.Length == 0)
        {
            return [];
        }

        var fragmentos = new List<string>();
        var inicio = 0;
        while (inicio < texto.Length)
        {
            var fin = Math.Min(inicio + maxCaracteres, texto.Length);
            if (fin < texto.Length)
            {
                var inicioBusqueda = Math.Max(inicio + maxCaracteres / 2, fin - 500);
                var longitudBusqueda = fin - inicioBusqueda;
                var corte = texto.LastIndexOf('\n', fin - 1, longitudBusqueda);
                if (corte < inicioBusqueda)
                {
                    corte = texto.LastIndexOf(' ', fin - 1, longitudBusqueda);
                }

                if (corte > inicio)
                {
                    fin = corte;
                }
            }

            var fragmento = texto[inicio..fin].Trim();
            if (fragmento.Length > 0)
            {
                fragmentos.Add(fragmento);
            }

            if (fin == texto.Length)
            {
                break;
            }

            inicio = Math.Max(inicio + 1, fin - caracteresSolapamiento);
            while (inicio < fin && char.IsWhiteSpace(texto[inicio]))
            {
                inicio++;
            }
        }

        return fragmentos;
    }
}
