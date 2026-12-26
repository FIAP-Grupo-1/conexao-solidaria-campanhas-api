using ConexaoSolidaria.Domain.Compartilhado.Excecoes;

namespace ConexaoSolidaria.Domain.Campanhas.Excecoes;

public sealed class DescricaoInvalidaException() : ValidacaoException(
    "A descrição deve ter de 1 a 2000 caracteres e, entre os de controle, só aceita quebra de linha e tabulação.");
