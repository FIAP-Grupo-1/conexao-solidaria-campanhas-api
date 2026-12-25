using System.Collections.Concurrent;
using Serilog.Core;
using Serilog.Events;

namespace ConexaoSolidaria.IntegrationTests.Infra;

/// <summary>Sink do Serilog em memória, para os testes lerem o que a API registrou.</summary>
public sealed class LogsColetados : ILogEventSink
{
    private readonly ConcurrentQueue<LogEvent> _eventos = new();

    public IReadOnlyList<LogEvent> Eventos => [.. _eventos];

    public void Emit(LogEvent logEvent) => _eventos.Enqueue(logEvent);

    /// <summary>Eventos com o <c>CorrelationId</c> informado.</summary>
    public IReadOnlyList<LogEvent> DaRequisicao(string correlationId) =>
        [.. _eventos.Where(evento =>
            evento.Properties.TryGetValue("CorrelationId", out var valor)
            && valor is ScalarValue { Value: string texto }
            && texto == correlationId)];
}
