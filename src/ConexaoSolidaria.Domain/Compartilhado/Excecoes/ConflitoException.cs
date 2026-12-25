namespace ConexaoSolidaria.Domain.Compartilhado.Excecoes;

/// <summary>Conflito com o estado atual (HTTP 409).</summary>
public abstract class ConflitoException(string message) : DomainException(message);
