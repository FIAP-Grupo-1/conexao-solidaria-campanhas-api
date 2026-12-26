namespace ConexaoSolidaria.Domain.Compartilhado.Excecoes;

/// <summary>Credencial recusada (HTTP 401).</summary>
public abstract class NaoAutenticadoException(string message) : DomainException(message);
