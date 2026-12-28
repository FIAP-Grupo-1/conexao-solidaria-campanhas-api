using Npgsql;

namespace ConexaoSolidaria.IntegrationTests.Infra;

/// <summary>Leituras do banco usadas nos testes de doação.</summary>
public static class BancoDeDoacoes
{
    public const string ContarDoacoes = "SELECT count(*) FROM campanhas.doacoes";
    public const string ContarOutbox = "SELECT count(*) FROM campanhas.outbox";
    public const string ContarPendentes = "SELECT count(*) FROM campanhas.outbox WHERE publicado_em IS NULL";

    public const string ContarArrecadacao =
        """
        SELECT (SELECT count(*) FROM arrecadacao.totais_campanha) + (SELECT count(*) FROM arrecadacao.doacoes_processadas)
        """;

    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(30);

    public static async Task<long> ContarAsync(this NpgsqlDataSource banco, string sql)
    {
        await using var comando = banco.CreateCommand(sql);
        return (long)(await comando.ExecuteScalarAsync())!;
    }

    /// <summary>Espera até alguma sessão deste banco ficar presa em um bloqueio, ou até <paramref name="operacao"/> terminar.</summary>
    /// <returns>Verdadeiro se ficou presa. Uma operação que não espera reprova o teste na hora, sem estourar o limite.</returns>
    public static async Task<bool> FicouPresaAsync(this NpgsqlDataSource banco, Task operacao)
    {
        const string presas =
            "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'";
        var presa = false;
        await Esperar.AteAsync(
            async () => (presa = await banco.ContarAsync(presas) > 0) || operacao.IsCompleted,
            Limite);
        return presa;
    }
}
