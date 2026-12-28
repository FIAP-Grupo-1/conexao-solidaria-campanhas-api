using ConexaoSolidaria.Domain.Compartilhado.Excecoes;

namespace ConexaoSolidaria.Domain.Campanhas.Excecoes;

public sealed class PeriodoInvalidoException() : ValidacaoException(
    "A data de término não pode ser anterior à data de início.");
