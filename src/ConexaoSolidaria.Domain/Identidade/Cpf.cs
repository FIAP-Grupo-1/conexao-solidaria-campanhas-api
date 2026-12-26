using System.Text.RegularExpressions;
using ConexaoSolidaria.Domain.Identidade.Excecoes;

namespace ConexaoSolidaria.Domain.Identidade;

/// <summary>Guarda os 11 dígitos, sem máscara.</summary>
public sealed partial record Cpf
{
    public const int TamanhoSemMascara = 11;
    public const int TamanhoComMascara = 14;

    private Cpf(string valor) => Valor = valor;

    public string Valor { get; }

    public static Cpf Criar(string? valor)
    {
        if (valor is null || !FormatoAceito().IsMatch(valor))
            throw new CpfInvalidoException();

        var digitos = valor.Replace(".", "").Replace("-", "");
        var valido = digitos.Any(digito => digito != digitos[0])
            && CalcularVerificador(digitos[..9]) == digitos[9]
            && CalcularVerificador(digitos[..10]) == digitos[10];

        return valido ? new Cpf(digitos) : throw new CpfInvalidoException();
    }

    /// <summary>Só para o mapeamento do banco: não valida.</summary>
    public static Cpf DoBanco(string valor) => new(valor);

    // O peso do primeiro dígito é a quantidade de dígitos mais um, e cai até 2.
    private static char CalcularVerificador(string digitos)
    {
        var soma = digitos.Select((digito, posicao) => (digito - '0') * (digitos.Length + 1 - posicao)).Sum();
        var resto = soma % 11;
        return (char)('0' + (resto < 2 ? 0 : 11 - resto));
    }

    // [0-9] em vez de \d, que aceita dígitos de outros alfabetos; \z em vez de $, que aceita quebra de linha no fim.
    [GeneratedRegex(@"\A([0-9]{11}|[0-9]{3}\.[0-9]{3}\.[0-9]{3}-[0-9]{2})\z", RegexOptions.CultureInvariant)]
    private static partial Regex FormatoAceito();
}
