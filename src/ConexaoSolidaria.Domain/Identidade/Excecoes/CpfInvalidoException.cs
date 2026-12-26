using ConexaoSolidaria.Domain.Compartilhado.Excecoes;

namespace ConexaoSolidaria.Domain.Identidade.Excecoes;

public sealed class CpfInvalidoException() : ValidacaoException(
    "O CPF informado não é válido.");
