using ConexaoSolidaria.Application.Identidade.Abstracoes;
using ConexaoSolidaria.Domain.Compartilhado.Excecoes;
using ConexaoSolidaria.Domain.Identidade;
using ConexaoSolidaria.Domain.Identidade.Excecoes;

namespace ConexaoSolidaria.Application.Identidade.Login;

public sealed class LoginUseCase(
    IUsuarioRepository repositorio, IServicoDeSenha servicoDeSenha, IEmissorDeToken emissorDeToken)
{
    public async Task<LoginResponse> ExecuteAsync(LoginRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Email))
            throw new CampoObrigatorioException("email");
        if (string.IsNullOrEmpty(request.Senha))
            throw new CampoObrigatorioException("senha");

        var usuario = await BuscarAsync(request.Email, request.Senha, ct);

        // A verificação roda sempre, uma vez, mesmo sem usuário: a resposta rápida revelaria quais e-mails existem.
        var senhaConfere = servicoDeSenha.Verificar(request.Senha, usuario?.SenhaHash);
        if (usuario is null || !senhaConfere)
            throw new CredenciaisInvalidasException();

        var token = emissorDeToken.Emitir(usuario);
        return new LoginResponse(token.Valor, "Bearer", token.ExpiraEmSegundos);
    }

    // Senha acima do limite do BCrypt nunca é comparada com o hash real: ele ignoraria o excesso e poderia aceitá-la.
    private async Task<Usuario?> BuscarAsync(string emailInformado, string senha, CancellationToken ct)
    {
        var email = Email.TentarCriar(emailInformado);
        return email is null || PoliticaDeSenha.ExcedeMaximo(senha)
            ? null
            : await repositorio.ObterPorEmailAsync(email, ct);
    }
}
