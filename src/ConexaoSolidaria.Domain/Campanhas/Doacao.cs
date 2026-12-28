namespace ConexaoSolidaria.Domain.Campanhas;

/// <summary>Doação aceita, definitiva. Só nasce em <see cref="Campanha.ReceberDoacao"/>, que confere se a campanha recebe.</summary>
public sealed class Doacao
{
    internal Doacao(Guid id, Guid campanhaId, Guid doadorId, decimal valor, DateTimeOffset recebidaEm)
    {
        Id = id;
        CampanhaId = campanhaId;
        DoadorId = doadorId;
        Valor = valor;
        RecebidaEm = recebidaEm;
    }

    public Guid Id { get; }
    public Guid CampanhaId { get; }
    public Guid DoadorId { get; }
    public decimal Valor { get; }

    /// <summary>Em UTC e sem fração de milissegundo, a precisão do evento.</summary>
    public DateTimeOffset RecebidaEm { get; }
}
