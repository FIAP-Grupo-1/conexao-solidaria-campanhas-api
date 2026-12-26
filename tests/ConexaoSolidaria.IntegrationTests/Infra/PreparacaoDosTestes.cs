using System.Reflection;
using ConexaoSolidaria.IntegrationTests.Infra;
using DotNet.Testcontainers.Configurations;
using DotNet.Testcontainers.Containers;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit.Abstractions;
using Xunit.Sdk;

[assembly: TestFramework(
    "ConexaoSolidaria.IntegrationTests.Infra." + nameof(PreparacaoDosTestes),
    "ConexaoSolidaria.IntegrationTests")]

namespace ConexaoSolidaria.IntegrationTests.Infra;

/// <summary>Sobe o Ryuk, que remove os containers órfãos, uma vez e antes do primeiro teste.</summary>
/// <remarks>
/// O Testcontainers espera o "Started" no log do Ryuk a partir da hora de criação do container. Se o relógio do Docker
/// volta nesse intervalo (comum no WSL 2), a linha fica com hora anterior e nunca é vista: o Ryuk se encerra após 60 s
/// sem conexão e derruba o primeiro teste. Um container novo, criado depois do ajuste do relógio, não tem o problema.
/// </remarks>
public sealed class PreparacaoDosTestes(IMessageSink mensagens) : XunitTestFramework(mensagens)
{
    protected override ITestFrameworkExecutor CreateExecutor(AssemblyName assemblyName) =>
        new Executor(assemblyName, SourceInformationProvider, DiagnosticMessageSink);

    private sealed class Executor(AssemblyName assembly, ISourceInformationProvider origem, IMessageSink mensagens)
        : XunitTestFrameworkExecutor(assembly, origem, mensagens)
    {
        private const int Tentativas = 3;
        private static readonly TimeSpan LimitePorTentativa = TimeSpan.FromSeconds(10);

        protected override void RunTestCases(
            IEnumerable<IXunitTestCase> testCases,
            IMessageSink executionMessageSink,
            ITestFrameworkExecutionOptions executionOptions)
        {
            Task.Run(SubirRyukAsync).GetAwaiter().GetResult();
            base.RunTestCases(testCases, executionMessageSink, executionOptions);
        }

        private async Task SubirRyukAsync()
        {
            for (var tentativa = 1; TestcontainersSettings.ResourceReaperEnabled && tentativa <= Tentativas; tentativa++)
            {
                using var limite = new CancellationTokenSource(LimitePorTentativa);
                try
                {
                    await ResourceReaper.GetAndStartDefaultAsync(
                        TestcontainersSettings.OS.DockerEndpointAuthConfig, NullLogger.Instance, ct: limite.Token);
                    return;
                }
                catch (Exception erro)
                {
                    // Sem Ryuk aqui, o primeiro container pedido por um teste tenta subi-lo e mostra o erro real.
                    DiagnosticMessageSink.OnMessage(new DiagnosticMessage(
                        $"Ryuk não subiu na tentativa {tentativa} de {Tentativas}: {erro.Message}"));
                    if (!limite.IsCancellationRequested)
                        return;
                }
            }
        }
    }
}
