using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ConexaoSolidaria.Infrastructure.Campanhas.Arrecadacao;

internal sealed class DoacaoProcessadaConfiguration : IEntityTypeConfiguration<DoacaoProcessadaRegistro>
{
    public void Configure(EntityTypeBuilder<DoacaoProcessadaRegistro> builder)
    {
        builder.ToTable("doacoes_processadas", "arrecadacao", tabela =>
            tabela.HasCheckConstraint("ck_doacoes_processadas_valor", "valor > 0"));

        builder.HasKey(x => x.DoacaoId).HasName("pk_doacoes_processadas");
        builder.Property(x => x.DoacaoId).HasColumnName("doacao_id").ValueGeneratedNever();
        builder.Property(x => x.CampanhaId).HasColumnName("campanha_id");
        builder.Property(x => x.Valor).HasColumnName("valor").HasPrecision(18, 2);
        builder.Property(x => x.ProcessadoEm).HasColumnName("processado_em").HasDefaultValueSql("now()");
    }
}
