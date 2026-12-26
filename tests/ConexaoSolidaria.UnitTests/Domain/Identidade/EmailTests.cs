using ConexaoSolidaria.Domain.Identidade;
using ConexaoSolidaria.Domain.Identidade.Excecoes;

namespace ConexaoSolidaria.UnitTests.Domain.Identidade;

public sealed class EmailTests
{
    private const string Dominio = "@example.com";

    public static TheoryData<string?> Invalidos => new()
    {
        null,
        "",
        "a@b",
        "a@@b.co",
        "a b@c.co",
        "é@b.co",
        "\u212A@b.co",            // sinal Kelvin, que vira k em minúsculas
        "a@b..co",
        "a@.co",
        "a\0@b.co",
        MontarComTamanho(255),
    };

    [Fact]
    public void Criar_QuandoValido_DeveTirarEspacosEGuardarEmMinusculas() =>
        Email.Criar(" A@B.Co ").Valor.ShouldBe("a@b.co");

    [Fact]
    public void Criar_QuandoTamanhoNoLimite_DeveAceitar() =>
        Email.Criar(MontarComTamanho(254)).Valor.Length.ShouldBe(254);

    [Theory]
    [MemberData(nameof(Invalidos))]
    public void Criar_QuandoInvalido_DeveLancarSemCitarOValor(string? valor) =>
        Should.Throw<EmailInvalidoException>(() => Email.Criar(valor)).Message.ShouldBe("O e-mail informado não é válido.");

    [Theory]
    [MemberData(nameof(Invalidos))]
    public void TentarCriar_QuandoInvalido_DeveDevolverNulo(string? valor) => Email.TentarCriar(valor).ShouldBeNull();

    [Fact]
    public void DoBanco_QuandoValorLido_DeveManterSemValidar() => Email.DoBanco("X").Valor.ShouldBe("X");

    private static string MontarComTamanho(int tamanho) => new string('a', tamanho - Dominio.Length) + Dominio;
}
