using Npgsql;

namespace ConexaoSolidaria.IntegrationTests.Infra;

/// <summary>Faz o papel do Worker com o SQL do contrato publicado, não com uma cópia dele.</summary>
public static class SqlDoContrato
{
    /// <summary>Devolve as linhas afetadas: 1 = somou; 0 = doação repetida.</summary>
    public static async Task<int> RegistrarDoacaoAsync(
        this NpgsqlDataSource banco, Guid doacao, Guid campanha, decimal valor)
    {
        await using var comando = banco.CreateCommand(Ler());
        comando.Parameters.AddWithValue("doacao_id", doacao);
        comando.Parameters.AddWithValue("campanha_id", campanha);
        comando.Parameters.AddWithValue("valor", valor);
        return await comando.ExecuteNonQueryAsync();
    }

    private static string Ler()
    {
        var contrato = File
            .ReadAllText(Path.Combine(AppContext.BaseDirectory, "docs", "contrato-doacao-recebida.md"))
            .ReplaceLineEndings("\n");
        const string inicio = "<!-- sql:registrar-doacao -->\n```sql\n";
        var posicao = contrato.IndexOf(inicio, StringComparison.Ordinal);
        posicao.ShouldBeGreaterThan(-1);

        var sql = contrato[(posicao + inicio.Length)..];
        return sql[..sql.IndexOf("\n```", StringComparison.Ordinal)];
    }
}
