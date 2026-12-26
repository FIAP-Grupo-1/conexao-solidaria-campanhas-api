using ConexaoSolidaria.Domain.Identidade;
using ConexaoSolidaria.Domain.Identidade.Excecoes;

namespace ConexaoSolidaria.UnitTests.Domain.Identidade;

public sealed class CpfTests
{
    public static TheoryData<string?> Invalidos => new()
    {
        null,
        "",
        "52998224724",            // segundo verificador errado
        "52998224735",            // primeiro verificador errado
        "11111111111",
        "529.982.24725",          // máscara incompleta
        " 52998224725",
        "52998224725 ",
        "52998224725\n",
        "٥٢٩٩٨٢٢٤٧٢٥",            // os mesmos dígitos, em árabe
        "5299822472",
        "529982247250",
    };

    [Theory]
    [InlineData("529.982.247-25", "52998224725")]
    [InlineData("52998224725", "52998224725")]
    [InlineData("00000000191", "00000000191")]
    public void Criar_QuandoValido_DeveGuardarSoOsDigitos(string valor, string esperado) =>
        Cpf.Criar(valor).Valor.ShouldBe(esperado);

    [Theory]
    [MemberData(nameof(Invalidos))]
    public void Criar_QuandoInvalido_DeveLancarSemCitarOValor(string? valor) =>
        Should.Throw<CpfInvalidoException>(() => Cpf.Criar(valor)).Message.ShouldBe("O CPF informado não é válido.");

    [Fact]
    public void DoBanco_QuandoValorLido_DeveManterSemValidar() => Cpf.DoBanco("x").Valor.ShouldBe("x");
}
