using ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ConexaoSolidaria.UnitTests.Infrastructure;

public sealed class AppDbContextTests
{
    [Theory]
    [InlineData("Host=banco", GssEncryptionMode.Disable)]
    [InlineData("Host=banco;GSS Encryption Mode=Prefer", GssEncryptionMode.Prefer)]
    public void Configurar_QuandoConnectionStringRecebida_DeveDesligarGssSalvoSeAConfiguracaoPedir(
        string connectionString, GssEncryptionMode esperado)
    {
        var builder = new DbContextOptionsBuilder<AppDbContext>();
        AppDbContext.Configurar(builder, connectionString);
        using var contexto = new AppDbContext(builder.Options);

        var final = new NpgsqlConnectionStringBuilder(contexto.Database.GetConnectionString());

        final.Host.ShouldBe("banco");
        final.GssEncryptionMode.ShouldBe(esperado);
    }
}
