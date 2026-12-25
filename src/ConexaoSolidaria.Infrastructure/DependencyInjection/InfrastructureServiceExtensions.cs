using System.Globalization;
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
        ValidarPorta(configuration, "RabbitMq:Port");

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

    // Sem isto, a falha só apareceria no serviço em segundo plano, que para o host com código 0.
    private static void ValidarPorta(IConfiguration configuration, string chave)
    {
        // Ausente usa o padrão de RabbitMqOptions.
        var valor = configuration[chave];
        if (valor is null)
            return;

        if (!int.TryParse(valor, CultureInfo.InvariantCulture, out var porta) || porta is < 1 or > 65535)
        {
            throw new InvalidOperationException(
                $"Configuração inválida: a variável de ambiente {chave.Replace(":", "__")} deve ser um número inteiro de 1 a 65535.");
        }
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
