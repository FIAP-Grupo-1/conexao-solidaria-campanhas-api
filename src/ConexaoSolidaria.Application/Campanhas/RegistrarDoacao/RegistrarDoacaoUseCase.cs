using ConexaoSolidaria.Domain.Campanhas;
using ConexaoSolidaria.Domain.Campanhas.Excecoes;
using ConexaoSolidaria.Domain.Compartilhado.Excecoes;

namespace ConexaoSolidaria.Application.Campanhas.RegistrarDoacao;

public sealed class RegistrarDoacaoUseCase(IGravadorDeDoacoes gravador, TimeProvider relogio)
{
    public async Task<DoacaoResponse> ExecuteAsync(
        RegistrarDoacaoRequest request, Guid doadorId, string correlationId, CancellationToken ct)
    {
        // Antes da transação: corpo inválido é 400 sem ir ao banco.
        var campanhaId = request.IdCampanha ?? throw new CampoObrigatorioException("idCampanha");
        var valor = ValorDaDoacao.Criar(request.ValorDoacao);

        var doacao = await gravador.GravarAsync(campanhaId, Receber, correlationId, ct);

        return DoacaoResponse.De(doacao);

        // A hora é lida aqui, com a campanha já bloqueada: a espera pelo bloqueio pode passar do término.
        Doacao Receber(Campanha? campanha) =>
            (campanha ?? throw new CampanhaNaoEncontradaException())
                .ReceberDoacao(doadorId, valor, relogio.GetUtcNow());
    }
}
