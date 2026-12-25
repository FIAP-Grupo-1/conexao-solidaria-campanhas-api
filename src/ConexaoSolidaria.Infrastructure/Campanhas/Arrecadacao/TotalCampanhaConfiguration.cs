using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ConexaoSolidaria.Infrastructure.Campanhas.Arrecadacao;

internal sealed class TotalCampanhaConfiguration : IEntityTypeConfiguration<TotalCampanhaRegistro>
{
    public void Configure(EntityTypeBuilder<TotalCampanhaRegistro> builder)
    {
        builder.ToTable("totais_campanha", "arrecadacao", tabela =>
            tabela.HasCheckConstraint("ck_totais_campanha_valor_total", "valor_total >= 0"));

        builder.HasKey(x => x.CampanhaId).HasName("pk_totais_campanha");
        builder.Property(x => x.CampanhaId).HasColumnName("campanha_id").ValueGeneratedNever();
        builder.Property(x => x.ValorTotal).HasColumnName("valor_total").HasPrecision(18, 2).HasDefaultValue(0m);
        builder.Property(x => x.AtualizadoEm).HasColumnName("atualizado_em").HasDefaultValueSql("now()");
    }
}
