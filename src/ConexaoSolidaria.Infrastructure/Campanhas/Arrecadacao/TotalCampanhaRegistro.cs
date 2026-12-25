namespace ConexaoSolidaria.Infrastructure.Campanhas.Arrecadacao;

/// <summary>Modelo de leitura: só o Worker escreve em <c>arrecadacao</c>.</summary>
internal sealed class TotalCampanhaRegistro
{
    public Guid CampanhaId { get; private set; }
    public decimal ValorTotal { get; private set; }
    public DateTimeOffset AtualizadoEm { get; private set; }
}
