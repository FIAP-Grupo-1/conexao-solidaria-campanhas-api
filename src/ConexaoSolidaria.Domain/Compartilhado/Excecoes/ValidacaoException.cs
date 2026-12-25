namespace ConexaoSolidaria.Domain.Compartilhado.Excecoes;

/// <summary>Dado de entrada inválido (HTTP 400).</summary>
public abstract class ValidacaoException(string message) : DomainException(message);
