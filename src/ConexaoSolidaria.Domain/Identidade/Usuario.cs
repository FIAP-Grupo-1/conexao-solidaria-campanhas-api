namespace ConexaoSolidaria.Domain.Identidade;

/// <summary>Conta única para os dois papéis. O papel sai da fábrica, nunca da requisição.</summary>
public sealed class Usuario
{
    private Usuario(
        Guid id,
        NomeCompleto nomeCompleto,
        Email email,
        Cpf? cpf,
        string senhaHash,
        Papel papel,
        DateTimeOffset criadoEm)
    {
        Id = id;
        NomeCompleto = nomeCompleto;
        Email = email;
        Cpf = cpf;
        SenhaHash = senhaHash;
        Papel = papel;
        CriadoEm = criadoEm;
    }

    public Guid Id { get; private set; }
    public NomeCompleto NomeCompleto { get; private set; }
    public Email Email { get; private set; }

    /// <summary>Nulo só para gestor.</summary>
    public Cpf? Cpf { get; private set; }
    public string SenhaHash { get; private set; }
    public Papel Papel { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; }

    public static Usuario CriarDoador(
        NomeCompleto nomeCompleto, Email email, Cpf cpf, string senhaHash, DateTimeOffset criadoEm) =>
        new(Guid.CreateVersion7(criadoEm), nomeCompleto, email, cpf, senhaHash, Papel.Doador, criadoEm);

    public static Usuario CriarGestor(
        NomeCompleto nomeCompleto, Email email, string senhaHash, DateTimeOffset criadoEm) =>
        new(Guid.CreateVersion7(criadoEm), nomeCompleto, email, cpf: null, senhaHash, Papel.GestorONG, criadoEm);
}
