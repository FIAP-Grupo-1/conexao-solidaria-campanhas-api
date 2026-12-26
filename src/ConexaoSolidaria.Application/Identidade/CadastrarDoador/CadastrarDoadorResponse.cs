using ConexaoSolidaria.Domain.Identidade;

namespace ConexaoSolidaria.Application.Identidade.CadastrarDoador;

public sealed record CadastrarDoadorResponse(Guid Id, string NomeCompleto, string Email, Papel Papel);
