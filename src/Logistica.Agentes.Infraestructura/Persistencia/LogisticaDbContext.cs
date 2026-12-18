using Logistica.Agentes.Dominio.Entregas;
using Logistica.Agentes.Dominio.Manufactura.Materiales;
using Logistica.Agentes.Dominio.Manufactura.OrdenesProduccion;
using Logistica.Agentes.Dominio.Manufactura.Productos;
using Logistica.Agentes.Dominio.Pedidos;
using Logistica.Agentes.Infraestructura.Persistencia.Autorizacion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using System.Runtime.CompilerServices;

namespace Logistica.Agentes.Infraestructura.Persistencia;

public sealed class LogisticaDbContext(DbContextOptions<LogisticaDbContext> options) : DbContext(options)
{
    public DbSet<Pedido> Pedidos => Set<Pedido>();
    public DbSet<Material> Materiales => Set<Material>();
    public DbSet<Producto> Productos => Set<Producto>();
    public DbSet<OrdenProduccion> OrdenesProduccion => Set<OrdenProduccion>();
    public DbSet<DocumentoRag> DocumentosRag => Set<DocumentoRag>();
    public DbSet<FragmentoRag> FragmentosRag => Set<FragmentoRag>();
    public DbSet<UsuarioAutorizacion> Usuarios => Set<UsuarioAutorizacion>();
    public DbSet<RolAutorizacion> Roles => Set<RolAutorizacion>();
    public DbSet<PermisoAutorizacion> Permisos => Set<PermisoAutorizacion>();
    public DbSet<FuncionalidadAutorizacion> Funcionalidades => Set<FuncionalidadAutorizacion>();
    public DbSet<UsuarioRolAutorizacion> UsuariosRoles => Set<UsuarioRolAutorizacion>();
    public DbSet<RolPermisoAutorizacion> RolesPermisos => Set<RolPermisoAutorizacion>();

    public IQueryable<Pedido> PedidosConHistorialOrdenado =>
        Pedidos
            .Include(pedido => pedido.Entrega)
            .ThenInclude(entrega => entrega.Historial
                .OrderBy(cambio => EF.Property<int>(cambio, "Orden")));

    public IQueryable<Pedido> PedidosCandidatosDemorados(DateTimeOffset fechaReferencia) =>
        PedidosConHistorialOrdenado
            .Where(pedido =>
                pedido.Entrega.FechaEstimadaEntrega <= fechaReferencia &&
                pedido.Entrega.Estado != EstadoEntrega.Entregada &&
                pedido.Entrega.Estado != EstadoEntrega.Cancelada)
            .OrderBy(pedido => pedido.Entrega.FechaEstimadaEntrega);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LogisticaDbContext).Assembly);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        AsignarOrdenHistorial();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        AsignarOrdenHistorial();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void AsignarOrdenHistorial()
    {
        ChangeTracker.DetectChanges();

        var cambiosRastreados =
            new Dictionary<CambioEstadoEntrega, EntityEntry<CambioEstadoEntrega>>(
                new CambioEstadoEntregaReferenceComparer());
        foreach (var cambioEntry in ChangeTracker.Entries<CambioEstadoEntrega>())
        {
            cambiosRastreados.Add(cambioEntry.Entity, cambioEntry);
        }

        foreach (var entregaEntry in ChangeTracker.Entries<Entrega>())
        {
            var historial = entregaEntry.Entity.Historial;
            for (var orden = 0; orden < historial.Count; orden++)
            {
                if (!cambiosRastreados.TryGetValue(historial[orden], out var cambioEntry))
                {
                    throw new InvalidOperationException(
                        "El historial de una entrega no está siendo rastreado por el contexto.");
                }

                cambioEntry.Property<int>("Orden").CurrentValue = orden;
            }
        }
    }

    private sealed class CambioEstadoEntregaReferenceComparer : IEqualityComparer<CambioEstadoEntrega>
    {
        public bool Equals(CambioEstadoEntrega? x, CambioEstadoEntrega? y) => ReferenceEquals(x, y);

        public int GetHashCode(CambioEstadoEntrega cambio) => RuntimeHelpers.GetHashCode(cambio);
    }
}
