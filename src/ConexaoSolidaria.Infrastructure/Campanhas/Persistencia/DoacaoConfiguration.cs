using ConexaoSolidaria.Domain.Campanhas;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ConexaoSolidaria.Infrastructure.Campanhas.Persistencia;

/// <summary>Sem chave estrangeira para <c>identidade</c>: um módulo não conhece o outro.</summary>
internal sealed class DoacaoConfiguration : IEntityTypeConfiguration<Doacao>
{
    public void Configure(EntityTypeBuilder<Doacao> builder)
    {
        builder.ToTable("doacoes", "campanhas", tabela =>
            tabela.HasCheckConstraint("ck_doacoes_valor", "valor > 0"));

        builder.HasKey(x => x.Id).HasName("pk_doacoes");

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.CampanhaId).HasColumnName("campanha_id");
        builder.Property(x => x.DoadorId).HasColumnName("doador_id");
        builder.Property(x => x.Valor).HasColumnName("valor").HasPrecision(18, 2);
        builder.Property(x => x.RecebidaEm).HasColumnName("recebida_em");

        builder.HasIndex(x => x.CampanhaId).HasDatabaseName("ix_doacoes_campanha_id");
        builder.HasOne<Campanha>().WithMany().HasForeignKey(x => x.CampanhaId)
            .HasConstraintName("fk_doacoes_campanhas").OnDelete(DeleteBehavior.Restrict);
    }
}
