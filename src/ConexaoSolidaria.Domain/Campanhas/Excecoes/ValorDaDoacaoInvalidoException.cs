using ConexaoSolidaria.Domain.Compartilhado.Excecoes;

namespace ConexaoSolidaria.Domain.Campanhas.Excecoes;

public sealed class ValorDaDoacaoInvalidoException() : ValidacaoException(
    "O valor da doação deve ser maior que zero, com até 2 casas decimais, e no máximo 999999999.99.");
