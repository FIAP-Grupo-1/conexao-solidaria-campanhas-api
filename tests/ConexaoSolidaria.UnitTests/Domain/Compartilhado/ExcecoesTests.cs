using ConexaoSolidaria.Domain.Compartilhado.Excecoes;

namespace ConexaoSolidaria.UnitTests.Domain.Compartilhado;

public sealed class ExcecoesTests
{
    private const string Mensagem = "mensagem de teste";

    public static TheoryData<Exception, Type> Bases => new()
    {
        { new ValidacaoDeTeste(), typeof(ValidacaoException) },
        { new NaoAutenticadoDeTeste(), typeof(NaoAutenticadoException) },
        { new NaoEncontradoDeTeste(), typeof(NaoEncontradoException) },
        { new ConflitoDeTeste(), typeof(ConflitoException) },
        { new RegraDeTeste(), typeof(RegraNegocioException) },
    };

    [Theory]
    [MemberData(nameof(Bases))]
    public void Construtor_QuandoBaseConcretizada_DevePreservarMensagemEHerdarDeDomainException(
        Exception excecao, Type baseEsperada)
    {
        excecao.Message.ShouldBe(Mensagem);
        excecao.ShouldBeAssignableTo<DomainException>();
        excecao.GetType().BaseType.ShouldBe(baseEsperada);
        baseEsperada.IsAbstract.ShouldBeTrue();
    }

    private sealed class ValidacaoDeTeste() : ValidacaoException(Mensagem);

    private sealed class NaoAutenticadoDeTeste() : NaoAutenticadoException(Mensagem);

    private sealed class NaoEncontradoDeTeste() : NaoEncontradoException(Mensagem);

    private sealed class ConflitoDeTeste() : ConflitoException(Mensagem);

    private sealed class RegraDeTeste() : RegraNegocioException(Mensagem);
}
