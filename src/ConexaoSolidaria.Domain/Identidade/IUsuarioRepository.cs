namespace ConexaoSolidaria.Domain.Identidade;

public interface IUsuarioRepository
{
    Task<Usuario?> ObterPorEmailAsync(Email email, CancellationToken ct);

    /// <summary>Devolve <c>false</c> se o e-mail já existe, inclusive quando outra transação o grava ao mesmo tempo.</summary>
    Task<bool> TentarAdicionarAsync(Usuario usuario, CancellationToken ct);

    Task AtualizarSenhaAsync(Guid id, string senhaHash, CancellationToken ct);
}
