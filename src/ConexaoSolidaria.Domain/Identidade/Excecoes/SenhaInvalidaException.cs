using ConexaoSolidaria.Domain.Compartilhado.Excecoes;

namespace ConexaoSolidaria.Domain.Identidade.Excecoes;

public sealed class SenhaInvalidaException() : ValidacaoException(
    "A senha deve ter no mínimo 8 caracteres e no máximo 72 bytes em UTF-8, e não pode ser só espaços.");
