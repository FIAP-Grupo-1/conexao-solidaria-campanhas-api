using ConexaoSolidaria.Domain.Compartilhado.Excecoes;

namespace ConexaoSolidaria.Domain.Campanhas.Excecoes;

public sealed class DataFimNoPassadoException() : ValidacaoException(
    "A data de término não pode estar no passado.");
