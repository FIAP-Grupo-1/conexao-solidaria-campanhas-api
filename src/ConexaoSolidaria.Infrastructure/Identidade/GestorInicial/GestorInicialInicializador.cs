using ConexaoSolidaria.Application.Identidade.Abstracoes;
using ConexaoSolidaria.Domain.Identidade;
using ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ConexaoSolidaria.Infrastructure.Identidade.GestorInicial;

/// <summary>Garante a conta do gestor da configuração. Nos logs vai só o id, nunca o e-mail.</summary>
internal sealed partial class GestorInicialInicializador(
    IUsuarioRepository repositorio,
    IServicoDeSenha servicoDeSenha,
    TimeProvider relogio,
    IOptions<GestorInicialOptions> opcoes,
    ILogger<GestorInicialInicializador> logger) : IInicializadorDeDados
{
    private const string Nome = "Gestor da ONG";

    public async Task ExecutarAsync(CancellationToken ct)
    {
        var email = Email.Criar(opcoes.Value.GestorEmail);
        var senha = opcoes.Value.GestorPassword;

        var existente = await repositorio.ObterPorEmailAsync(email, ct);
        if (existente is null)
        {
            var gestor = Usuario.CriarGestor(
                NomeCompleto.Criar(Nome), email, servicoDeSenha.GerarHash(senha), relogio.GetUtcNow());
            if (await repositorio.TentarAdicionarAsync(gestor, ct))
            {
                LogGestorCriado(gestor.Id);
                return;
            }

            // Outra réplica gravou primeiro: segue como se a conta já existisse.
            existente = await repositorio.ObterPorEmailAsync(email, ct)
                ?? throw new InvalidOperationException("O gestor inicial não foi encontrado depois do conflito de e-mail.");
        }

        if (existente.Papel != Papel.GestorONG)
        {
            // Promover a conta seria elevação de privilégio silenciosa.
            LogEmailDeDoador(existente.Id);
            return;
        }

        if (servicoDeSenha.Verificar(senha, existente.SenhaHash))
            return;

        await repositorio.AtualizarSenhaAsync(existente.Id, servicoDeSenha.GerarHash(senha), ct);
        LogSenhaAtualizada(existente.Id);
    }

    [LoggerMessage(EventId = 1100, Level = LogLevel.Information, Message = "Gestor inicial criado: {UsuarioId}")]
    private partial void LogGestorCriado(Guid usuarioId);

    [LoggerMessage(EventId = 1101, Level = LogLevel.Information,
        Message = "Senha do gestor inicial atualizada pela configuração: {UsuarioId}")]
    private partial void LogSenhaAtualizada(Guid usuarioId);

    [LoggerMessage(EventId = 1102, Level = LogLevel.Error,
        Message = "O e-mail de Seed__GestorEmail já pertence a um doador ({UsuarioId}); o gestor inicial não foi criado")]
    private partial void LogEmailDeDoador(Guid usuarioId);
}
