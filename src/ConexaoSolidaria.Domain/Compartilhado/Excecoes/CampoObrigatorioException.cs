namespace ConexaoSolidaria.Domain.Compartilhado.Excecoes;

public sealed class CampoObrigatorioException(string campo) : ValidacaoException($"O campo {campo} é obrigatório.");
