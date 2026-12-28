using ConexaoSolidaria.Domain.Campanhas.Excecoes;
using ConexaoSolidaria.Domain.Compartilhado.Excecoes;

namespace ConexaoSolidaria.Domain.Campanhas;

/// <summary>Valor já validado, sempre com 2 casas.</summary>
public sealed record ValorDaDoacao
{
    public const decimal Minimo = 0.01m;

    /// <summary>Sem teto, uma doação perto do limite do <c>numeric(18,2)</c> faria a soma do Worker estourar.</summary>
    public const decimal Maximo = 999999999.99m;

    private const int CasasDecimais = 2;

    private ValorDaDoacao(decimal valor) => Valor = valor;

    public decimal Valor { get; }

    public static ValorDaDoacao Criar(decimal? valor)
    {
        var informado = valor ?? throw new CampoObrigatorioException("valorDoacao");

        // Somar 0.00 fixa as 2 casas na resposta.
        return informado is < Minimo or > Maximo || decimal.Round(informado, CasasDecimais) != informado
            ? throw new ValorDaDoacaoInvalidoException()
            : new ValorDaDoacao(decimal.Round(informado, CasasDecimais) + 0.00m);
    }
}
