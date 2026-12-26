using ConexaoSolidaria.Domain.Identidade;

namespace ConexaoSolidaria.Application.Identidade.Abstracoes;

public interface IEmissorDeToken
{
    TokenDeAcesso Emitir(Usuario usuario);
}
