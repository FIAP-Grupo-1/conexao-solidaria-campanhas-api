using ConexaoSolidaria.Application.Identidade.Abstracoes;
using ConexaoSolidaria.Domain.Identidade;
using ConexaoSolidaria.Infrastructure.Campanhas.Mensageria;
using ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia;
using ConexaoSolidaria.Infrastructure.DependencyInjection;
using ConexaoSolidaria.Infrastructure.Identidade.GestorInicial;
using ConexaoSolidaria.Infrastructure.Identidade.Seguranca;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace ConexaoSolidaria.UnitTests.Infrastructure;

public sealed class ConfiguracaoObrigatoriaTests
{
    private static readonly Dictionary<string, string?> Completa = new()
    {
        ["ConnectionStrings:DefaultConnection"] = "Host=valor-do-banco",
        ["RabbitMq:Username"] = "valor-do-usuario",
        ["RabbitMq:Password"] = "valor-da-senha",
        ["Jwt:Key"] = new string('k', 32),
        ["Seed:GestorEmail"] = "gestor@example.com",
        ["Seed:GestorPassword"] = "senha de teste",
    };

    public static TheoryData<string, string, string?> Ausentes
    {
        get
        {
            var casos = new TheoryData<string, string, string?>();
            foreach (var valor in new[] { null, "", "   " })
            {
                casos.Add("ConnectionStrings:DefaultConnection", "ConnectionStrings__DefaultConnection", valor);
                casos.Add("RabbitMq:Username", "RabbitMq__Username", valor);
                casos.Add("RabbitMq:Password", "RabbitMq__Password", valor);
                casos.Add("Jwt:Key", "Jwt__Key", valor);
                casos.Add("Seed:GestorEmail", "Seed__GestorEmail", valor);
                casos.Add("Seed:GestorPassword", "Seed__GestorPassword", valor);
            }

            return casos;
        }
    }

    [Theory]
    [MemberData(nameof(Ausentes))]
    public void AddInfrastructure_QuandoFaltaConfiguracaoObrigatoria_DeveLancarCitandoSoAVariavel(
        string chave, string variavel, string? valor)
    {
        var configuracao = Montar(new Dictionary<string, string?>(Completa) { [chave] = valor });

        var erro = Should.Throw<InvalidOperationException>(() => new ServiceCollection().AddInfrastructure(configuracao));

        // Igualdade exata: prova também que nenhum valor de configuração aparece na mensagem.
        erro.Message.ShouldBe($"Configuração obrigatória ausente: defina a variável de ambiente {variavel}.");
    }

    [Fact]
    public void AddInfrastructure_QuandoConfiguracaoCompleta_NaoDeveLancar() =>
        Should.NotThrow(() => new ServiceCollection().AddInfrastructure(Montar(Completa)));

    [Fact]
    public void AddInfrastructure_QuandoConfiguracaoCompleta_DeveRegistrarMigracoesETopologia()
    {
        var services = new ServiceCollection().AddInfrastructure(Montar(Completa));

        services.Where(servico => servico.ServiceType == typeof(IHostedService))
            .Select(servico => servico.ImplementationType)
            .ShouldBe([typeof(MigracoesHostedService), typeof(MensageriaHostedService)]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("porta-invalida")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("65536")]
    [InlineData("5672.5")]
    public void AddInfrastructure_QuandoPortaDoRabbitMqInvalida_DeveLancarCitandoSoAVariavel(string porta)
    {
        var configuracao = Montar(new Dictionary<string, string?>(Completa) { ["RabbitMq:Port"] = porta });

        var erro = Should.Throw<InvalidOperationException>(() => new ServiceCollection().AddInfrastructure(configuracao));

        erro.Message.ShouldBe(
            "Configuração inválida: a variável de ambiente RabbitMq__Port deve ser um número inteiro de 1 a 65535.");
    }

    [Theory]
    [InlineData("1")]
    [InlineData("5672")]
    [InlineData("65535")]
    public void AddInfrastructure_QuandoPortaDoRabbitMqValida_NaoDeveLancar(string porta) =>
        Should.NotThrow(() => new ServiceCollection().AddInfrastructure(
            Montar(new Dictionary<string, string?>(Completa) { ["RabbitMq:Port"] = porta })));

    // Igualdade exata: prova também que o valor recusado não aparece na mensagem.
    [Theory]
    [InlineData("Jwt:Key", "kkkkkkkkkkkkkkkkkkkkkkkkkkkkkkk", "Jwt__Key deve ter no mínimo 32 bytes em UTF-8.")]
    [InlineData("Jwt:Issuer", "", "Jwt__Issuer não pode ser vazia.")]
    [InlineData("Jwt:Issuer", "   ", "Jwt__Issuer não pode ser vazia.")]
    [InlineData("Jwt:Audience", "", "Jwt__Audience não pode ser vazia.")]
    [InlineData("Jwt:ExpirationMinutes", "0", "Jwt__ExpirationMinutes deve ser um número inteiro de 1 a 1440.")]
    [InlineData("Jwt:ExpirationMinutes", "1441", "Jwt__ExpirationMinutes deve ser um número inteiro de 1 a 1440.")]
    [InlineData("Jwt:ExpirationMinutes", "", "Jwt__ExpirationMinutes deve ser um número inteiro de 1 a 1440.")]
    [InlineData("Jwt:ExpirationMinutes", "1.5", "Jwt__ExpirationMinutes deve ser um número inteiro de 1 a 1440.")]
    [InlineData("Seed:GestorEmail", "malformado", "Seed__GestorEmail deve ser um e-mail válido.")]
    [InlineData(
        "Seed:GestorPassword",
        "curta",
        "Seed__GestorPassword deve ter no mínimo 8 caracteres e no máximo 72 bytes em UTF-8.")]
    public void AddInfrastructure_QuandoValorDeIdentidadeInvalido_DeveLancarSemCitarOValor(
        string chave, string valor, string mensagem)
    {
        var configuracao = Montar(new Dictionary<string, string?>(Completa) { [chave] = valor });

        var erro = Should.Throw<InvalidOperationException>(() => new ServiceCollection().AddInfrastructure(configuracao));

        erro.Message.ShouldBe($"Configuração inválida: a variável de ambiente {mensagem}");
        erro.InnerException.ShouldBeNull();
    }

    [Theory]
    [InlineData("1", 1)]
    [InlineData("1440", 1440)]
    [InlineData(null, 60)]
    public async Task AddInfrastructure_QuandoDuracaoDoTokenValida_DeveUsarNasOpcoes(string? valor, int esperada)
    {
        await using var provedor = new ServiceCollection()
            .AddInfrastructure(Montar(new Dictionary<string, string?>(Completa) { ["Jwt:ExpirationMinutes"] = valor }))
            .BuildServiceProvider();

        var opcoes = provedor.GetRequiredService<IOptions<JwtOptions>>().Value;

        opcoes.ExpirationMinutes.ShouldBe(esperada);
        opcoes.Issuer.ShouldBe("conexao-solidaria");
        opcoes.Audience.ShouldBe("conexao-solidaria-api");
    }

    // 16 letras de 2 bytes: a regra conta bytes, não caracteres.
    [Fact]
    public void AddInfrastructure_QuandoChaveTem32BytesEm16Caracteres_NaoDeveLancar() =>
        Should.NotThrow(() => new ServiceCollection().AddInfrastructure(
            Montar(new Dictionary<string, string?>(Completa) { ["Jwt:Key"] = new string('é', 16) })));

    [Fact]
    public async Task AddInfrastructure_QuandoEmissorEAudienciaConfigurados_DeveUsarNasOpcoes()
    {
        await using var provedor = new ServiceCollection()
            .AddInfrastructure(Montar(new Dictionary<string, string?>(Completa)
            {
                ["Jwt:Issuer"] = "outro-emissor",
                ["Jwt:Audience"] = "outra-audiencia",
            }))
            .BuildServiceProvider();

        var opcoes = provedor.GetRequiredService<IOptions<JwtOptions>>().Value;

        opcoes.Issuer.ShouldBe("outro-emissor");
        opcoes.Audience.ShouldBe("outra-audiencia");
    }

    [Fact]
    public void AddInfrastructure_QuandoSenhaDoGestorAusenteEEmailMalformado_DeveCitarAAusenciaPrimeiro()
    {
        var configuracao = Montar(new Dictionary<string, string?>(Completa)
        {
            ["Seed:GestorEmail"] = "malformado",
            ["Seed:GestorPassword"] = null,
        });

        Should.Throw<InvalidOperationException>(() => new ServiceCollection().AddInfrastructure(configuracao))
            .Message.ShouldBe("Configuração obrigatória ausente: defina a variável de ambiente Seed__GestorPassword.");
    }

    [Fact]
    public void AddInfrastructure_QuandoConfiguracaoCompleta_DeveRegistrarOsServicosDeIdentidade()
    {
        var services = new ServiceCollection().AddInfrastructure(Montar(Completa));

        DeveRegistrar<IServicoDeSenha, BCryptServicoDeSenha>(services, ServiceLifetime.Singleton);
        DeveRegistrar<IEmissorDeToken, JwtEmissorDeToken>(services, ServiceLifetime.Singleton);
        DeveRegistrar<IInicializadorDeDados, GestorInicialInicializador>(services, ServiceLifetime.Scoped);
        services.Single(servico => servico.ServiceType == typeof(IUsuarioRepository))
            .Lifetime.ShouldBe(ServiceLifetime.Scoped);
    }

    private static void DeveRegistrar<TServico, TImplementacao>(IServiceCollection services, ServiceLifetime duracao)
    {
        var registro = services.Single(servico => servico.ServiceType == typeof(TServico));
        registro.ImplementationType.ShouldBe(typeof(TImplementacao));
        registro.Lifetime.ShouldBe(duracao);
    }

    private static IConfiguration Montar(Dictionary<string, string?> valores) =>
        new ConfigurationBuilder().AddInMemoryCollection(valores).Build();
}
