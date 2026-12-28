using ConexaoSolidaria.Domain.Compartilhado.Excecoes;

namespace ConexaoSolidaria.Application.Compartilhado;

public sealed class PaginacaoInvalidaException() : ValidacaoException(
    "A pagina deve ser de 1 a 1000000 e o tamanhoPagina, de 1 a 100.");
