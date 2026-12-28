using System.Text;
using ConexaoSolidaria.Application.Campanhas.Eventos;

namespace ConexaoSolidaria.Infrastructure.Campanhas.Outbox;

/// <summary>Evento à espera de publicação. O corpo é gerado uma vez: toda repetição envia os mesmos bytes.</summary>
internal sealed class OutboxRegistro
{
    private OutboxRegistro(Guid id, string conteudo, string correlationId, DateTimeOffset criadoEm)
    {
        Id = id;
        Conteudo = conteudo;
        CorrelationId = correlationId;
        CriadoEm = criadoEm;
    }

    /// <summary>Igual ao <c>eventId</c> do corpo.</summary>
    public Guid Id { get; }
    public string Conteudo { get; }
    public string CorrelationId { get; }
    public DateTimeOffset CriadoEm { get; }

    /// <summary>Nulo enquanto o broker não confirmar.</summary>
    public DateTimeOffset? PublicadoEm { get; private set; }

    public static OutboxRegistro De(DoacaoRecebidaEvent evento, string correlationId) => new(
        evento.EventId,
        Encoding.UTF8.GetString(DoacaoRecebidaSerializer.Serializar(evento)),
        correlationId,
        evento.OcorridoEm);

    public void MarcarPublicado(DateTimeOffset agora) => PublicadoEm = agora;
}
