using ConexaoSolidaria.Domain.Campanhas;

namespace ConexaoSolidaria.Application.Campanhas.RegistrarDoacao;

public interface IGravadorDeDoacoes
{
    /// <summary>
    /// Em uma transação só: lê a campanha com bloqueio contra edição, chama <paramref name="receber"/> e grava a doação e o
    /// evento dela. <paramref name="receber"/> ganha a campanha, ou nulo se ela não existir; se lançar, nada é gravado.
    /// </summary>
    Task<Doacao> GravarAsync(
        Guid campanhaId, Func<Campanha?, Doacao> receber, string correlationId, CancellationToken ct);
}
