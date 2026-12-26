using ConexaoSolidaria.Domain.Identidade;
using ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace ConexaoSolidaria.Infrastructure.Identidade.Persistencia;

internal sealed class UsuarioRepository(AppDbContext contexto) : IUsuarioRepository
{
    public Task<Usuario?> ObterPorEmailAsync(Email email, CancellationToken ct) =>
        contexto.Set<Usuario>().AsNoTracking().SingleOrDefaultAsync(usuario => usuario.Email == email, ct);

    // ON CONFLICT em vez de SaveChanges: a violação de unicidade gravaria o e-mail no log do PostgreSQL. Se outra transação
    // está gravando o mesmo e-mail, o INSERT espera por ela e devolve 0 linhas. Os valores interpolados viram parâmetros.
    public async Task<bool> TentarAdicionarAsync(Usuario usuario, CancellationToken ct)
    {
        var linhas = await contexto.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO identidade.usuarios (id, nome_completo, email, cpf, senha_hash, papel, criado_em)
            VALUES ({usuario.Id}, {usuario.NomeCompleto.Valor}, {usuario.Email.Valor}, {usuario.Cpf?.Valor},
                    {usuario.SenhaHash}, {usuario.Papel.ToString()}, {usuario.CriadoEm})
            ON CONFLICT (email) DO NOTHING
            """,
            ct);
        return linhas == 1;
    }

    public Task AtualizarSenhaAsync(Guid id, string senhaHash, CancellationToken ct) =>
        contexto.Set<Usuario>()
            .Where(usuario => usuario.Id == id)
            .ExecuteUpdateAsync(campos => campos.SetProperty(usuario => usuario.SenhaHash, senhaHash), ct);
}
