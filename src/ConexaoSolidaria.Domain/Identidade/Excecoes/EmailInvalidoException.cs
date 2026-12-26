using ConexaoSolidaria.Domain.Compartilhado.Excecoes;

namespace ConexaoSolidaria.Domain.Identidade.Excecoes;

public sealed class EmailInvalidoException() : ValidacaoException(
    "O e-mail informado não é válido.");
