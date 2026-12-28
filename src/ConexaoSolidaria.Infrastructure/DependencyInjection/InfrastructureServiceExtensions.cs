using System.Globalization;
using System.Text;
using ConexaoSolidaria.Application.Campanhas;
using ConexaoSolidaria.Application.Campanhas.RegistrarDoacao;
using ConexaoSolidaria.Application.Identidade.Abstracoes;
using ConexaoSolidaria.Domain.Campanhas;
using ConexaoSolidaria.Domain.Identidade;
using ConexaoSolidaria.Domain.Identidade.Excecoes;
using ConexaoSolidaria.Infrastructure.Campanhas.Mensageria;
using ConexaoSolidaria.Infrastructure.Campanhas.Outbox;
using ConexaoSolidaria.Infrastructure.Campanhas.Persistencia;
using ConexaoSolidaria.Infrastructure.Compartilhado.Mensageria;
using ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia;
using ConexaoSolidaria.Infrastructure.Identidade.GestorInicial;
using ConexaoSolidaria.Infrastructure.Identidade.Persistencia;
using ConexaoSolidaria.Infrastructure.Identidade.Seguranca;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace ConexaoSolidaria.Infrastructure.DependencyInjection;

public static class InfrastructureServiceExtensions
{
    // 256 bits, o mínimo do HS256.
    private const int MinimoDeBytesDaChaveJwt = 32;

    /// <summary>Valida a configuração obrigatória antes de registrar: sem ela, a API não sobe.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = ExigirConfiguracao(configuration, "ConnectionStrings:DefaultConnection");
        ExigirConfiguracao(configuration, "RabbitMq:Username");
        ExigirConfiguracao(configuration, "RabbitMq:Password");
        ValidarPorta(configuration, "RabbitMq:Port");
        var jwt = LerJwt(configuration);
        var gestorInicial = LerGestorInicial(configuration);

        services.AddSingleton(TimeProvider.System);
        AdicionarPersistencia(services, connectionString);
        AdicionarMensageria(services, configuration);
        AdicionarIdentidade(services, jwt, gestorInicial);
        AdicionarCampanhas(services);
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
        services.AddSingleton<PublicadorDoOutbox>();
        services.AddHostedService<MensageriaHostedService>();
    }

    private static void AdicionarIdentidade(
        IServiceCollection services, JwtOptions jwt, GestorInicialOptions gestorInicial)
    {
        // Os objetos já validados, para não ler a configuração duas vezes.
        services.AddSingleton(Options.Create(jwt));
        services.AddSingleton(Options.Create(gestorInicial));
        services.AddSingleton<IServicoDeSenha, BCryptServicoDeSenha>();
        services.AddSingleton<IEmissorDeToken, JwtEmissorDeToken>();
        services.AddScoped<IUsuarioRepository, UsuarioRepository>();
        services.AddScoped<IInicializadorDeDados, GestorInicialInicializador>();
    }

    private static void AdicionarCampanhas(IServiceCollection services)
    {
        services.AddScoped<ICampanhaRepository, CampanhaRepository>();
        services.AddScoped<IConsultaDeCampanhas, ConsultaDeCampanhas>();
        services.AddScoped<IGravadorDeDoacoes, GravadorDeDoacoes>();
    }

    private static JwtOptions LerJwt(IConfiguration configuration)
    {
        var padrao = new JwtOptions();

        var chave = ExigirConfiguracao(configuration, "Jwt:Key");
        if (Encoding.UTF8.GetByteCount(chave) < MinimoDeBytesDaChaveJwt)
            throw ConfiguracaoInvalida("Jwt:Key", $"deve ter no mínimo {MinimoDeBytesDaChaveJwt} bytes em UTF-8");

        return new JwtOptions
        {
            Key = chave,
            Issuer = LerTexto(configuration, "Jwt:Issuer", padrao.Issuer),
            Audience = LerTexto(configuration, "Jwt:Audience", padrao.Audience),
            ExpirationMinutes = LerDuracao(configuration, "Jwt:ExpirationMinutes", padrao.ExpirationMinutes),
        };
    }

    private static GestorInicialOptions LerGestorInicial(IConfiguration configuration)
    {
        var email = ExigirConfiguracao(configuration, "Seed:GestorEmail");
        var senha = ExigirConfiguracao(configuration, "Seed:GestorPassword");

        if (Email.TentarCriar(email) is null)
            throw ConfiguracaoInvalida("Seed:GestorEmail", "deve ser um e-mail válido");

        try
        {
            PoliticaDeSenha.Validar(senha);
        }
        catch (SenhaInvalidaException)
        {
            throw ConfiguracaoInvalida(
                "Seed:GestorPassword", "deve ter no mínimo 8 caracteres e no máximo 72 bytes em UTF-8");
        }

        return new GestorInicialOptions { GestorEmail = email, GestorPassword = senha };
    }

    private static string LerTexto(IConfiguration configuration, string chave, string padrao)
    {
        var valor = configuration[chave] ?? padrao;
        return string.IsNullOrWhiteSpace(valor) ? throw ConfiguracaoInvalida(chave, "não pode ser vazia") : valor;
    }

    private static int LerDuracao(IConfiguration configuration, string chave, int padrao)
    {
        var valor = configuration[chave];
        if (valor is null)
            return padrao;

        // NumberStyles.None recusa sinal, espaço e decimal.
        return int.TryParse(valor, NumberStyles.None, CultureInfo.InvariantCulture, out var minutos) && minutos is >= 1 and <= 1440
            ? minutos
            : throw ConfiguracaoInvalida(chave, "deve ser um número inteiro de 1 a 1440");
    }

    private static InvalidOperationException ConfiguracaoInvalida(string chave, string regra) =>
        new($"Configuração inválida: a variável de ambiente {chave.Replace(":", "__")} {regra}.");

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
