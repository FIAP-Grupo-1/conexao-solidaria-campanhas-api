using ConexaoSolidaria.Domain.Compartilhado.Excecoes;

namespace ConexaoSolidaria.Domain.Campanhas.Excecoes;

public sealed class MetaFinanceiraInvalidaException() : ValidacaoException(
    "A meta financeira deve ser maior que zero, com até 2 casas decimais, e no máximo 9999999999999999.99.");
