using ConexaoSolidaria.Domain.Campanhas;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ConexaoSolidaria.Infrastructure.Campanhas.Persistencia;

/// <summary>Sem chave estrangeira para <c>arrecadacao</c>, que é do Worker.</summary>
internal sealed class CampanhaConfiguration : IEntityTypeConfiguration<Campanha>
{
    public void Configure(EntityTypeBuilder<Campanha> builder)
    {
        // Os checks repetem as regras do domínio para quem gravar por SQL.
        builder.ToTable("campanhas", "campanhas", tabela =>
        {
            tabela.HasCheckConstraint("ck_campanhas_meta_financeira", "meta_financeira > 0");
            tabela.HasCheckConstraint("ck_campanhas_periodo", "data_fim >= data_inicio");
            tabela.HasCheckConstraint("ck_campanhas_status", "status IN ('Ativa', 'Concluida', 'Cancelada')");
        });

        builder.HasKey(x => x.Id).HasName("pk_campanhas");

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.Titulo).HasColumnName("titulo").HasMaxLength(Campanha.TituloMaximo);
        builder.Property(x => x.Descricao).HasColumnName("descricao").HasMaxLength(Campanha.DescricaoMaxima);
        builder.Property(x => x.DataInicio).HasColumnName("data_inicio");
        builder.Property(x => x.DataFim).HasColumnName("data_fim");
        builder.Property(x => x.MetaFinanceira).HasColumnName("meta_financeira").HasPrecision(18, 2);
        builder.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).HasConversion<string>();
        builder.Property(x => x.CriadoEm).HasColumnName("criado_em");
    }
}
