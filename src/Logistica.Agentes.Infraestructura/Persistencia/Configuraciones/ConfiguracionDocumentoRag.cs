using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Logistica.Agentes.Infraestructura.Persistencia.Configuraciones;

public sealed class ConfiguracionDocumentoRag : IEntityTypeConfiguration<DocumentoRag>
{
    public void Configure(EntityTypeBuilder<DocumentoRag> builder)
    {
        builder.ToTable("rag_documents");
        builder.HasKey(documento => documento.Id);
        builder.Property(documento => documento.Id).HasColumnName("id");
        builder.Property(documento => documento.NombreArchivo)
            .HasColumnName("file_name")
            .HasMaxLength(255)
            .IsRequired();
        builder.Property(documento => documento.Formato)
            .HasColumnName("format")
            .HasMaxLength(4)
            .IsRequired();
        builder.Property(documento => documento.HashContenido)
            .HasColumnName("content_hash")
            .HasMaxLength(64)
            .IsFixedLength()
            .IsRequired();
        builder.Property(documento => documento.FechaIndexacion)
            .HasColumnName("indexed_at")
            .IsRequired();
        builder.HasIndex(documento => documento.NombreArchivo).IsUnique();
        builder.HasMany(documento => documento.Fragmentos)
            .WithOne(fragmento => fragmento.Documento)
            .HasForeignKey(fragmento => fragmento.DocumentoId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
