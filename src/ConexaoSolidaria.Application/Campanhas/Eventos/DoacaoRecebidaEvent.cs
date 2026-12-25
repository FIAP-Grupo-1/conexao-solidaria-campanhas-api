namespace ConexaoSolidaria.Application.Campanhas.Eventos;

/// <summary>Contrato com o Worker, versão 1 (docs/contrato-doacao-recebida.md). Só Ids e valor, sem dado pessoal.</summary>
public sealed record DoacaoRecebidaEvent(
    Guid EventId,
    Guid DoacaoId,
    Guid CampanhaId,
    Guid DoadorId,
    decimal Valor,
    DateTimeOffset OcorridoEm);
