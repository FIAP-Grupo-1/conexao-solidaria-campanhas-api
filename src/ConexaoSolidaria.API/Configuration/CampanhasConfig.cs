using ConexaoSolidaria.API.Campanhas;
using ConexaoSolidaria.Application.Campanhas.CriarCampanha;
using ConexaoSolidaria.Application.Campanhas.EditarCampanha;
using ConexaoSolidaria.Application.Campanhas.ListarCampanhas;
using ConexaoSolidaria.Application.Campanhas.ListarPainel;
using ConexaoSolidaria.Application.Campanhas.ObterCampanha;
using ConexaoSolidaria.Application.Campanhas.RegistrarDoacao;

namespace ConexaoSolidaria.API.Configuration;

public static class CampanhasConfig
{
    /// <summary>Os casos de uso são registrados aqui porque a Application não tem pacotes.</summary>
    public static IServiceCollection AddCampanhas(this IServiceCollection services) =>
        services
            .AddScoped<CriarCampanhaUseCase>()
            .AddScoped<EditarCampanhaUseCase>()
            .AddScoped<ObterCampanhaUseCase>()
            .AddScoped<ListarCampanhasUseCase>()
            .AddScoped<ListarPainelUseCase>()
            .AddScoped<RegistrarDoacaoUseCase>()
            .AddSingleton<RegistroDeCampanhas>()
            .AddSingleton<RegistroDeDoacoes>();
}
