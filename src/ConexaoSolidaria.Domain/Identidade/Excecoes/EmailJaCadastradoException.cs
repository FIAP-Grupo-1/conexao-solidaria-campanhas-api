using ConexaoSolidaria.Domain.Compartilhado.Excecoes;

namespace ConexaoSolidaria.Domain.Identidade.Excecoes;

public sealed class EmailJaCadastradoException() : ConflitoException("Já existe um cadastro com este e-mail.");
