namespace ConexaoSolidaria.Infrastructure.Campanhas.Outbox;

/// <param name="Publicadas">Mensagens confirmadas pelo broker e gravadas.</param>
/// <param name="FalhaDoBroker">Motivo de o lote ter parado antes do fim; nulo se não houve falha.</param>
internal sealed record ResultadoDoLote(int Publicadas, Exception? FalhaDoBroker);
