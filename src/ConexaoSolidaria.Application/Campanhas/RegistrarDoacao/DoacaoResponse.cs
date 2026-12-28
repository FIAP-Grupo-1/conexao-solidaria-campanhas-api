using ConexaoSolidaria.Domain.Campanhas;

namespace ConexaoSolidaria.Application.Campanhas.RegistrarDoacao;

public sealed record DoacaoResponse(Guid Id, Guid IdCampanha, decimal ValorDoacao, DateTimeOffset RecebidaEm)
{
    public static DoacaoResponse De(Doacao doacao) =>
        new(doacao.Id, doacao.CampanhaId, doacao.Valor, doacao.RecebidaEm);
}
