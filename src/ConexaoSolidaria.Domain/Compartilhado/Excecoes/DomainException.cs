namespace ConexaoSolidaria.Domain.Compartilhado.Excecoes;

/// <summary>Base das falhas de negócio. A mensagem chega ao cliente: nunca incluir dado pessoal.</summary>
public abstract class DomainException(string message) : Exception(message);
