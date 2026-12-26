using ConexaoSolidaria.Application.Identidade.Abstracoes;
using ConexaoSolidaria.Domain.Identidade;
using ConexaoSolidaria.Domain.Identidade.Excecoes;

namespace ConexaoSolidaria.Application.Identidade.CadastrarDoador;

public sealed class CadastrarDoadorUseCase(
    IUsuarioRepository repositorio, IServicoDeSenha servicoDeSenha, TimeProvider relogio)
{
    public async Task<CadastrarDoadorResponse> ExecuteAsync(CadastrarDoadorRequest request, CancellationToken ct)
    {
        // Tudo é validado antes do hash, que é a parte cara.
        var nome = NomeCompleto.Criar(request.NomeCompleto);
        var email = Email.Criar(request.Email);
        var cpf = Cpf.Criar(request.Cpf);
        PoliticaDeSenha.Validar(request.Senha);

        var usuario = Usuario.CriarDoador(
            nome, email, cpf, servicoDeSenha.GerarHash(request.Senha!), relogio.GetUtcNow());

        if (!await repositorio.TentarAdicionarAsync(usuario, ct))
            throw new EmailJaCadastradoException();

        return new CadastrarDoadorResponse(
            usuario.Id, usuario.NomeCompleto.Valor, usuario.Email.Valor, usuario.Papel);
    }
}
