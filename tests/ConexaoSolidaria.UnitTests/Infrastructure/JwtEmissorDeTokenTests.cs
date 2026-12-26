using ConexaoSolidaria.Domain.Identidade;
using ConexaoSolidaria.Infrastructure.Identidade.Seguranca;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ConexaoSolidaria.UnitTests.Infrastructure;

public sealed class JwtEmissorDeTokenTests
{
    private static readonly DateTimeOffset Agora = new(2027, 1, 10, 12, 0, 0, TimeSpan.Zero);

    private static readonly Usuario Doador = Usuario.CriarDoador(
        NomeCompleto.Criar("Maria Exemplo"),
        Email.Criar("maria@example.com"),
        Cpf.Criar("52998224725"),
        "hash",
        Agora);

    private readonly JwtEmissorDeToken _emissor = new(
        Options.Create(new JwtOptions { Key = new string('k', 32), ExpirationMinutes = 15 }),
        new RelogioFixo(Agora));

    [Fact]
    public void Emitir_QuandoUsuarioRecebido_DeveConterExatamenteAsOitoClaims()
    {
        var token = new JsonWebToken(_emissor.Emitir(Doador).Valor);

        token.Claims.Select(claim => claim.Type)
            .ShouldBe(["sub", "role", "jti", "iat", "nbf", "exp", "iss", "aud"], ignoreOrder: true);
        token.Subject.ShouldBe(Doador.Id.ToString());
        token.GetClaim("role").Value.ShouldBe("Doador");
        Guid.TryParse(token.Id, out _).ShouldBeTrue();
        token.Issuer.ShouldBe("conexao-solidaria");
        token.Audiences.ShouldBe(["conexao-solidaria-api"]);
        token.Alg.ShouldBe("HS256");
    }

    [Fact]
    public void Emitir_QuandoDuracaoConfigurada_DeveExpirarNoPrazo()
    {
        var emitido = _emissor.Emitir(Doador);
        var token = new JsonWebToken(emitido.Valor);

        emitido.ExpiraEmSegundos.ShouldBe(900);
        token.IssuedAt.ShouldBe(Agora.UtcDateTime);
        token.ValidFrom.ShouldBe(Agora.UtcDateTime);
        (token.ValidTo - token.IssuedAt).ShouldBe(TimeSpan.FromMinutes(15));
    }

    [Fact]
    public void Emitir_QuandoChamadoDuasVezes_DeveMudarOJti() =>
        new JsonWebToken(_emissor.Emitir(Doador).Valor).Id
            .ShouldNotBe(new JsonWebToken(_emissor.Emitir(Doador).Valor).Id);

    private sealed class RelogioFixo(DateTimeOffset agora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => agora;
    }
}
