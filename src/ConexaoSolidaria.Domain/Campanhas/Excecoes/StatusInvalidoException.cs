using ConexaoSolidaria.Domain.Compartilhado.Excecoes;

namespace ConexaoSolidaria.Domain.Campanhas.Excecoes;

public sealed class StatusInvalidoException() : ValidacaoException(
    "O status deve ser Ativa, Concluida ou Cancelada.");
