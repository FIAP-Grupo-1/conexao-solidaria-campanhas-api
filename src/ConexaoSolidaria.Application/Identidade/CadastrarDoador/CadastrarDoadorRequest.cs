namespace ConexaoSolidaria.Application.Identidade.CadastrarDoador;

/// <summary>Sem papel: um campo a mais no corpo é ignorado. Campos anuláveis: a ausência vira 400 do domínio.</summary>
public sealed record CadastrarDoadorRequest(string? NomeCompleto, string? Email, string? Cpf, string? Senha);
