using ConexaoSolidaria.Domain.Compartilhado.Excecoes;

namespace ConexaoSolidaria.Domain.Identidade.Excecoes;

/// <summary>A mesma para e-mail inexistente e senha errada: a resposta não revela quais e-mails existem.</summary>
public sealed class CredenciaisInvalidasException() : NaoAutenticadoException("E-mail ou senha inválidos.");
