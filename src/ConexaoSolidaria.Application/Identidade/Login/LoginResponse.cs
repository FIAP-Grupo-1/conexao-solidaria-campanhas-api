namespace ConexaoSolidaria.Application.Identidade.Login;

/// <param name="AccessToken">JWT assinado.</param>
/// <param name="TokenType">Sempre <c>Bearer</c>.</param>
/// <param name="ExpiresIn">Validade em segundos.</param>
public sealed record LoginResponse(string AccessToken, string TokenType, int ExpiresIn);
