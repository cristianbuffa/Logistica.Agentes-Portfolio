using Logistica.Agentes.Rag;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistica.Agentes.Infraestructura.Persistencia.Configuraciones;

public sealed class ConfiguracionFragmentoRag : IEntityTypeConfiguration<FragmentoRag>
{
    public void Configure(EntityTypeBuilder<FragmentoRag> builder)
    {
        builder.ToTable("rag_chunks");
        builder.HasKey(fragmento => fragmento.Id);
        builder.Property(fragmento => fragmento.Id).HasColumnName("id");
        builder.Property(fragmento => fragmento.DocumentoId).HasColumnName("document_id");
        builder.Property(fragmento => fragmento.Indice).HasColumnName("chunk_index");
        builder.Property(fragmento => fragmento.Contenido)
            .HasColumnName("content")
            .IsRequired();
        builder.Property(fragmento => fragmento.Embedding)
            .HasColumnName("embedding")
            .HasColumnType($"vector({ConfiguracionRag.DimensionesEmbeddingIniciales})")
            .IsRequired();
        builder.HasIndex(fragmento => new { fragmento.DocumentoId, fragmento.Indice })
            .IsUnique();
    }
}
