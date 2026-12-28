namespace ConexaoSolidaria.API.Campanhas;

/// <summary>Registra a doação aceita. Só ids: com o valor, o log revelaria quanto cada pessoa doou.</summary>
internal sealed partial class RegistroDeDoacoes(ILogger<RegistroDeDoacoes> logger)
{
    [LoggerMessage(
        EventId = 1300,
        Level = LogLevel.Information,
        Message = "Doação aceita: {DoacaoId}, campanha {CampanhaId}, doador {DoadorId}")]
    public partial void Aceita(Guid doacaoId, Guid campanhaId, Guid doadorId);
}
