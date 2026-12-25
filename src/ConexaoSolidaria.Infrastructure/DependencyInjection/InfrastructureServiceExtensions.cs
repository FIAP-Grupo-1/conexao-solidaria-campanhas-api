using ConexaoSolidaria.Infrastructure.Campanhas.Mensageria;
using ConexaoSolidaria.Infrastructure.Compartilhado.Mensageria;
using ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ConexaoSolidaria.Infrastructure.DependencyInjection;

public static class InfrastructureServiceExtensions
{
    /// <summary>Valida a configuração obrigatória antes de registrar: sem ela, a API não sobe.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = ExigirConfiguracao(configuration, "ConnectionStrings:DefaultConnection");
        ExigirConfiguracao(configuration, "RabbitMq:Username");
        ExigirConfiguracao(configuration, "RabbitMq:Password");

        services.AddSingleton(TimeProvider.System);
        AdicionarPersistencia(services, connectionString);
        AdicionarMensageria(services, configuration);
        return services;
    }

    private static void AdicionarPersistencia(IServiceCollection services, string connectionString)
    {
        services.AddDbContext<AppDbContext>(options => AppDbContext.Configurar(options, connectionString));
        services.AddSingleton<EstadoMigracoes>();
        services.AddHostedService<MigracoesHostedService>();
    }

    private static void AdicionarMensageria(IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<RabbitMqOptions>(configuration.GetSection(RabbitMqOptions.SectionName));
        services.AddHostedService<TopologiaHostedService>();
    }

    private static string ExigirConfiguracao(IConfiguration configuration, string chave)
    {
        var valor = configuration[chave];
        return string.IsNullOrWhiteSpace(valor)
            ? throw new InvalidOperationException(
                $"Configuração obrigatória ausente: defina a variável de ambiente {chave.Replace(":", "__")}.")
            : valor;
    }
}
