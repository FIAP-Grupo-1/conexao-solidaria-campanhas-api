using ConexaoSolidaria.Domain.Compartilhado.Excecoes;

namespace ConexaoSolidaria.Domain.Identidade.Excecoes;

public sealed class NomeCompletoInvalidoException() : ValidacaoException(
    "O nome completo deve ter de 3 a 150 caracteres, sem caracteres de controle.");
