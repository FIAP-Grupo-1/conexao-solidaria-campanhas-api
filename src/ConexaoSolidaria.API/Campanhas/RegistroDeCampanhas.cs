using ConexaoSolidaria.Domain.Campanhas;

namespace ConexaoSolidaria.API.Campanhas;

/// <summary>Registra quem criou ou editou. Só ids e status: título e descrição são texto livre e não vão para o log.</summary>
internal sealed partial class RegistroDeCampanhas(ILogger<RegistroDeCampanhas> logger)
{
    [LoggerMessage(
        EventId = 1200,
        Level = LogLevel.Information,
        Message = "Campanha criada: {CampanhaId}, status {Status}, pelo gestor {GestorId}")]
    public partial void Criada(Guid campanhaId, StatusCampanha status, string? gestorId);

    [LoggerMessage(
        EventId = 1201,
        Level = LogLevel.Information,
        Message = "Campanha editada: {CampanhaId}, status {Status}, pelo gestor {GestorId}")]
    public partial void Editada(Guid campanhaId, StatusCampanha status, string? gestorId);
}
