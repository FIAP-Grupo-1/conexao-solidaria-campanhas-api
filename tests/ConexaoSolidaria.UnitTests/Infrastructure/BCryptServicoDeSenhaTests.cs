using ConexaoSolidaria.Infrastructure.Identidade.Seguranca;

namespace ConexaoSolidaria.UnitTests.Infrastructure;

public sealed class BCryptServicoDeSenhaTests
{
    private const string Senha = "senha de teste";

    private static readonly BCryptServicoDeSenha Servico = new();

    [Fact]
    public void GerarHash_QuandoSenhaRecebida_DeveUsarBCryptComCusto12()
    {
        ConferirFormato(Servico.GerarHash(Senha));
        ConferirFormato(Servico.HashDeDescarte);
    }

    [Fact]
    public void Verificar_QuandoHashExiste_DeveAceitarSoASenhaCerta()
    {
        var hash = Servico.GerarHash(Senha);

        Servico.Verificar(Senha, hash).ShouldBeTrue();
        Servico.Verificar("outra senha", hash).ShouldBeFalse();
    }

    [Fact]
    public void Verificar_QuandoHashNulo_DeveDevolverFalse() => Servico.Verificar(Senha, null).ShouldBeFalse();

    // Só quem compara com o hash de descarte tropeça no formato inválido dele.
    [Fact]
    public void Verificar_QuandoHashNulo_DeveCompararComOHashDeDescarte()
    {
        var servico = new BCryptServicoDeSenha("hash inválido");

        Should.Throw<BCrypt.Net.SaltParseException>(() => servico.Verificar(Senha, null));
    }

    private static void ConferirFormato(string hash)
    {
        hash.ShouldStartWith("$2a$12$");
        hash.Length.ShouldBe(60);
    }
}
