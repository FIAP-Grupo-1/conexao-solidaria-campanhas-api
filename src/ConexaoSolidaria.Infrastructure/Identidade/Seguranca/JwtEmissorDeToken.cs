using System.Text;
using ConexaoSolidaria.Application.Identidade.Abstracoes;
using ConexaoSolidaria.Domain.Identidade;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace ConexaoSolidaria.Infrastructure.Identidade.Seguranca;

/// <summary>Quem tem o token consegue lê-lo: só id e papel, sem nome, e-mail ou CPF.</summary>
internal sealed class JwtEmissorDeToken(IOptions<JwtOptions> opcoes, TimeProvider relogio) : IEmissorDeToken
{
    private readonly JsonWebTokenHandler _handler = new();

    private readonly SigningCredentials _credenciais = new(
        new SymmetricSecurityKey(Encoding.UTF8.GetBytes(opcoes.Value.Key)), SecurityAlgorithms.HmacSha256);

    public TokenDeAcesso Emitir(Usuario usuario)
    {
        var agora = relogio.GetUtcNow().UtcDateTime;
        var duracao = TimeSpan.FromMinutes(opcoes.Value.ExpirationMinutes);

        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = opcoes.Value.Issuer,
            Audience = opcoes.Value.Audience,
            IssuedAt = agora,
            NotBefore = agora,
            Expires = agora + duracao,
            Claims = new Dictionary<string, object>
            {
                [JwtRegisteredClaimNames.Sub] = usuario.Id.ToString(),
                ["role"] = usuario.Papel.ToString(),
                [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString(),
            },
            SigningCredentials = _credenciais,
        });

        return new TokenDeAcesso(token, (int)duracao.TotalSeconds);
    }
}
