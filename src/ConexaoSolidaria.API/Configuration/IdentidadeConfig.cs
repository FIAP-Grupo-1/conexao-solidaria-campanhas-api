using ConexaoSolidaria.Application.Identidade.CadastrarDoador;
using ConexaoSolidaria.Application.Identidade.Login;

namespace ConexaoSolidaria.API.Configuration;

public static class IdentidadeConfig
{
    /// <summary>Os casos de uso são registrados aqui porque a Application não tem pacotes.</summary>
    public static IServiceCollection AddIdentidade(this IServiceCollection services) =>
        services
            .AddScoped<CadastrarDoadorUseCase>()
            .AddScoped<LoginUseCase>();
}
