using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ConexaoSolidaria.Infrastructure.Campanhas.Outbox;

internal sealed class OutboxConfiguration : IEntityTypeConfiguration<OutboxRegistro>
{
    public void Configure(EntityTypeBuilder<OutboxRegistro> builder)
    {
        builder.ToTable("outbox", "campanhas");
        builder.HasKey(x => x.Id).HasName("pk_outbox");

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        // text, não jsonb: o jsonb reescreve o texto.
        builder.Property(x => x.Conteudo).HasColumnName("conteudo").HasColumnType("text");
        builder.Property(x => x.CorrelationId).HasColumnName("correlation_id").HasMaxLength(64);
        builder.Property(x => x.CriadoEm).HasColumnName("criado_em");
        builder.Property(x => x.PublicadoEm).HasColumnName("publicado_em");

        // Parcial: as linhas publicadas ficam na tabela e não pesam na consulta de cada segundo.
        builder.HasIndex(x => x.CriadoEm).HasDatabaseName("ix_outbox_pendentes").HasFilter("publicado_em IS NULL");
    }
}
