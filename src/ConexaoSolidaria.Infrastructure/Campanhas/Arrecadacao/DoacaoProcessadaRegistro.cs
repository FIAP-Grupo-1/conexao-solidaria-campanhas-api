namespace ConexaoSolidaria.Infrastructure.Campanhas.Arrecadacao;

/// <summary>Modelo de leitura: só o Worker escreve em <c>arrecadacao</c>. A chave primária deduplica a doação.</summary>
internal sealed class DoacaoProcessadaRegistro
{
    public Guid DoacaoId { get; private set; }
    public Guid CampanhaId { get; private set; }
    public decimal Valor { get; private set; }
    public DateTimeOffset ProcessadoEm { get; private set; }
}
