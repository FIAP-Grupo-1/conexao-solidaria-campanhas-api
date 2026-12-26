using ConexaoSolidaria.Domain.Identidade;
using ConexaoSolidaria.Domain.Identidade.Excecoes;

namespace ConexaoSolidaria.UnitTests.Domain.Identidade;

public sealed class PoliticaDeSenhaTests
{
    public static TheoryData<string> Aceitas => new()
    {
        "12345678",
        new string('a', 72),
        new string('é', 36),
        string.Concat(Enumerable.Repeat("😀", 8)),
        " 123456 ",
    };

    public static TheoryData<string?> Rejeitadas => new()
    {
        null,
        "1234567",
        new string('a', 73),
        new string('é', 37),
        string.Concat(Enumerable.Repeat("😀", 4)),
        new string(' ', 8),
    };

    [Theory]
    [MemberData(nameof(Aceitas))]
    public void Validar_QuandoDentroDaPolitica_NaoDeveLancar(string senha) =>
        Should.NotThrow(() => PoliticaDeSenha.Validar(senha));

    [Theory]
    [MemberData(nameof(Rejeitadas))]
    public void Validar_QuandoForaDaPolitica_DeveLancar(string? senha) =>
        Should.Throw<SenhaInvalidaException>(() => PoliticaDeSenha.Validar(senha)).Message.ShouldBe(
            "A senha deve ter no mínimo 8 caracteres e no máximo 72 bytes em UTF-8, e não pode ser só espaços.");

    [Theory]
    [InlineData(72, false)]
    [InlineData(73, true)]
    public void ExcedeMaximo_QuandoPertoDoLimite_DeveContarBytes(int tamanho, bool esperado) =>
        PoliticaDeSenha.ExcedeMaximo(new string('a', tamanho)).ShouldBe(esperado);
}
