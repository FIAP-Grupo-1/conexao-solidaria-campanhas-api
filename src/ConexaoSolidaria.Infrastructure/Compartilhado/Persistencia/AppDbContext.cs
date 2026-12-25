using Microsoft.EntityFrameworkCore;

namespace ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    /// <summary>Configuração única do provedor, usada pela API, pela fábrica de design e pelos testes.</summary>
    /// <remarks>Sem <c>EnableRetryOnFailure</c>: conflita com transação explícita.</remarks>
    public static void Configurar(DbContextOptionsBuilder builder, string connectionString) =>
        builder.UseNpgsql(
            connectionString,
            npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "public"));

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
}
