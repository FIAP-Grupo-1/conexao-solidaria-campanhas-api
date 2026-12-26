using ConexaoSolidaria.Domain.Identidade;

namespace ConexaoSolidaria.UnitTests.Domain.Identidade;

public sealed class UsuarioTests
{
    private static readonly DateTimeOffset Agora = new(2027, 1, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly NomeCompleto Nome = NomeCompleto.Criar("Maria Exemplo");
    private static readonly Email Email = Email.Criar("maria@example.com");
    private static readonly Cpf Cpf = Cpf.Criar("52998224725");

    [Fact]
    public void CriarDoador_QuandoDadosValidos_DeveDefinirPapelDoadorECpf()
    {
        var usuario = Usuario.CriarDoador(Nome, Email, Cpf, "hash", Agora);

        usuario.Papel.ShouldBe(Papel.Doador);
        usuario.Cpf.ShouldBe(Cpf);
        ConferirComuns(usuario);
    }

    [Fact]
    public void CriarGestor_QuandoDadosValidos_DeveDefinirPapelGestorSemCpf()
    {
        var usuario = Usuario.CriarGestor(Nome, Email, "hash", Agora);

        usuario.Papel.ShouldBe(Papel.GestorONG);
        usuario.Cpf.ShouldBeNull();
        ConferirComuns(usuario);
    }

    private static void ConferirComuns(Usuario usuario)
    {
        usuario.Id.Version.ShouldBe(7);
        usuario.NomeCompleto.ShouldBe(Nome);
        usuario.Email.ShouldBe(Email);
        usuario.SenhaHash.ShouldBe("hash");
        usuario.CriadoEm.ShouldBe(Agora);
    }
}
