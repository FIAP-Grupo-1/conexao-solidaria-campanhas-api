using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia;

/// <summary>Usada só pelo dotnet-ef para gerar migrations; não abre conexão.</summary>
public sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<AppDbContext>();
        AppDbContext.Configurar(builder, "Host=localhost;Database=design_time");
        return new AppDbContext(builder.Options);
    }
}
