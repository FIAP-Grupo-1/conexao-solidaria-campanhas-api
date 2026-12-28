using ConexaoSolidaria.Domain.Compartilhado.Excecoes;

namespace ConexaoSolidaria.Domain.Campanhas.Excecoes;

public sealed class TituloInvalidoException() : ValidacaoException(
    "O título deve ter de 3 a 150 caracteres, sem caracteres de controle.");
