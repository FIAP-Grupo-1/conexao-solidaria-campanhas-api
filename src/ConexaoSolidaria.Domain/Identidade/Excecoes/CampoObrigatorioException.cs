using ConexaoSolidaria.Domain.Compartilhado.Excecoes;

namespace ConexaoSolidaria.Domain.Identidade.Excecoes;

public sealed class CampoObrigatorioException(string campo) : ValidacaoException($"O campo {campo} é obrigatório.");
