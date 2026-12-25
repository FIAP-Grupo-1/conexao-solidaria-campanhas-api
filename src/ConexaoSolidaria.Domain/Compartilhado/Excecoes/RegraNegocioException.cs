namespace ConexaoSolidaria.Domain.Compartilhado.Excecoes;

/// <summary>Regra de negócio violada (HTTP 422).</summary>
public abstract class RegraNegocioException(string message) : DomainException(message);
