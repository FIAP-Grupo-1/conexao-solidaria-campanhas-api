namespace ConexaoSolidaria.Domain.Compartilhado.Excecoes;

/// <summary>Recurso inexistente (HTTP 404).</summary>
public abstract class NaoEncontradoException(string message) : DomainException(message);
