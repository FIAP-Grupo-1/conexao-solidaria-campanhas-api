using ConexaoSolidaria.Domain.Identidade;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ConexaoSolidaria.Infrastructure.Identidade.Persistencia;

internal sealed class UsuarioConfiguration : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> builder)
    {
        builder.ToTable("usuarios", "identidade", tabela =>
        {
            tabela.HasCheckConstraint("ck_usuarios_email_minusculo", "email = lower(email)");
            tabela.HasCheckConstraint(
                "ck_usuarios_papel_cpf",
                "(papel = 'Doador' AND cpf IS NOT NULL) OR (papel = 'GestorONG' AND cpf IS NULL)");
        });

        builder.HasKey(x => x.Id).HasName("pk_usuarios");
        builder.HasIndex(x => x.Email).IsUnique().HasDatabaseName("ux_usuarios_email");

        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.NomeCompleto).HasColumnName("nome_completo").HasMaxLength(150)
            .HasConversion(nome => nome.Valor, valor => NomeCompleto.DoBanco(valor));
        builder.Property(x => x.Email).HasColumnName("email").HasMaxLength(254)
            .HasConversion(email => email.Valor, valor => Email.DoBanco(valor));
        builder.Property(x => x.Cpf).HasColumnName("cpf").HasMaxLength(11)
            .HasConversion(cpf => cpf!.Valor, valor => Cpf.DoBanco(valor));
        builder.Property(x => x.SenhaHash).HasColumnName("senha_hash").HasMaxLength(60);
        builder.Property(x => x.Papel).HasColumnName("papel").HasMaxLength(20).HasConversion<string>();
        builder.Property(x => x.CriadoEm).HasColumnName("criado_em");
    }
}
