using System.Text.RegularExpressions;
using ConexaoSolidaria.Domain.Identidade.Excecoes;

namespace ConexaoSolidaria.Domain.Identidade;

/// <summary>Guardado em minúsculas: a unicidade no banco é sobre o texto normalizado.</summary>
public sealed partial record Email
{
    private const int TamanhoMaximo = 254;

    private Email(string valor) => Valor = valor;

    public string Valor { get; }

    public static Email Criar(string? valor) => TentarCriar(valor) ?? throw new EmailInvalidoException();

    /// <summary>Devolve nulo se o formato não for aceito.</summary>
    public static Email? TentarCriar(string? valor)
    {
        var email = valor?.Trim() ?? "";
        return email.Length <= TamanhoMaximo && FormatoAceito().IsMatch(email)
            ? new Email(email.ToLowerInvariant())
            : null;
    }

    /// <summary>Só para o mapeamento do banco: não valida.</summary>
    public static Email DoBanco(string valor) => new(valor);

    // Só ASCII, para não haver e-mails visualmente iguais. Sem IgnoreCase: com ele, o sinal Kelvin (U+212A) passaria por k.
    [GeneratedRegex(
        @"\A[A-Za-z0-9.!#$%&'*+/=?^_`{|}~-]+@[A-Za-z0-9-]+(\.[A-Za-z0-9-]+)+\z",
        RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 250)]
    private static partial Regex FormatoAceito();
}
