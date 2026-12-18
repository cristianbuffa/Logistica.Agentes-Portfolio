using Logistica.Agentes.IA;

namespace Logistica.Agentes.Api.Conversaciones;

internal sealed class ConversacionStore
{
    private static readonly TimeSpan DuracionInactividad = TimeSpan.FromHours(2);
    private const int MaximoConversacionesActivas = 1000;
    private readonly object _sincronizacion = new();
    private readonly Dictionary<Guid, ConversacionActiva> _conversaciones = [];

    public ConversacionActiva? Crear(string agenteId)
    {
        lock (_sincronizacion)
        {
            EliminarConversacionesInactivas(DateTimeOffset.UtcNow);
            if (_conversaciones.Count >= MaximoConversacionesActivas)
            {
                return null;
            }

            var conversacion = new ConversacionActiva(Guid.NewGuid(), agenteId);
            _conversaciones.Add(conversacion.Id, conversacion);
            return conversacion;
        }
    }

    public ConversacionActiva? Obtener(Guid id)
    {
        lock (_sincronizacion)
        {
            if (!_conversaciones.TryGetValue(id, out var conversacion))
            {
                return null;
            }

            if (DateTimeOffset.UtcNow - conversacion.UltimaActividadUtc >= DuracionInactividad)
            {
                _conversaciones.Remove(id);
                return null;
            }

            conversacion.UltimaActividadUtc = DateTimeOffset.UtcNow;
            return conversacion;
        }
    }

    private void EliminarConversacionesInactivas(DateTimeOffset ahora)
    {
        var idsInactivos = _conversaciones
            .Where(item => ahora - item.Value.UltimaActividadUtc >= DuracionInactividad)
            .Select(item => item.Key)
            .ToArray();

        foreach (var id in idsInactivos)
        {
            _conversaciones.Remove(id);
        }
    }
}

internal sealed class ConversacionActiva(Guid id, string agenteId)
{
    public Guid Id { get; } = id;

    public string AgenteId { get; } = agenteId;

    public SemaphoreSlim Candado { get; } = new(1, 1);

    public List<AgentRuntimeMessage> Historial { get; } = [];

    public DateTimeOffset UltimaActividadUtc { get; set; } = DateTimeOffset.UtcNow;
}
