using Microsoft.EntityFrameworkCore;

namespace ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    /// <summary>Configuração única do provedor, usada pela API, pela fábrica de design e pelos testes.</summary>
    /// <remarks>Sem <c>EnableRetryOnFailure</c>: conflita com transação explícita.</remarks>
    public static void Configurar(DbContextOptionsBuilder builder, string connectionString)
    {
        // A imagem não tem libgssapi_krb5, e a tentativa de carregá-la escreve erros fora do JSON do log. A chave vem antes
        // porque, repetida, vale a última: a configuração ainda pode reativar.
        builder.UseNpgsql(
            "GSS Encryption Mode=Disable;" + connectionString,
            npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "public"));
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
}
