using ConexaoSolidaria.Domain.Identidade.Excecoes;

namespace ConexaoSolidaria.Domain.Identidade;

public sealed record NomeCompleto
{
    private const int TamanhoMinimo = 3;
    private const int TamanhoMaximo = 150;

    private NomeCompleto(string valor) => Valor = valor;

    public string Valor { get; }

    public static NomeCompleto Criar(string? valor)
    {
        var nome = valor?.Trim() ?? "";

        // Caractere de controle: o PostgreSQL recusa o nulo, e a requisição viraria 500.
        return nome.Length is < TamanhoMinimo or > TamanhoMaximo || nome.Any(char.IsControl)
            ? throw new NomeCompletoInvalidoException()
            : new NomeCompleto(nome);
    }

    /// <summary>Só para o mapeamento do banco: não valida.</summary>
    public static NomeCompleto DoBanco(string valor) => new(valor);
}
