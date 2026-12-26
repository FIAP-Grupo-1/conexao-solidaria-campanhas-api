using System.Security.Cryptography;
using ConexaoSolidaria.Application.Identidade.Abstracoes;

namespace ConexaoSolidaria.Infrastructure.Identidade.Seguranca;

internal sealed class BCryptServicoDeSenha : IServicoDeSenha
{
    // Fixo no código: um custo menor por configuração seria um risco sem ganho.
    private const int Custo = 12;

    public BCryptServicoDeSenha()
        : this(BCrypt.Net.BCrypt.HashPassword(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)), Custo))
    {
    }

    // Para os testes provarem, sem cronômetro, que o hash de descarte entra na comparação.
    internal BCryptServicoDeSenha(string hashDeDescarte) => HashDeDescarte = hashDeDescarte;

    internal string HashDeDescarte { get; }

    public string GerarHash(string senha) => BCrypt.Net.BCrypt.HashPassword(senha, Custo);

    public bool Verificar(string senha, string? hash)
    {
        // A comparação roda sempre, antes de olhar se o hash veio nulo.
        var confere = BCrypt.Net.BCrypt.Verify(senha, hash ?? HashDeDescarte);
        return confere && hash is not null;
    }
}
