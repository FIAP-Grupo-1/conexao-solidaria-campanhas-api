namespace ConexaoSolidaria.Domain.Campanhas;

public interface ICampanhaRepository
{
    Task<Campanha?> ObterPorIdAsync(Guid id, CancellationToken ct);

    Task AdicionarAsync(Campanha campanha, CancellationToken ct);

    /// <summary>Grava todas as colunas, não só as alteradas: com edições simultâneas, vale a última por inteiro.</summary>
    Task AtualizarAsync(Campanha campanha, CancellationToken ct);
}
