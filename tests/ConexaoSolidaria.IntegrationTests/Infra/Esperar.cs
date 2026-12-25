using System.Diagnostics;

namespace ConexaoSolidaria.IntegrationTests.Infra;

public static class Esperar
{
    private static readonly TimeSpan Intervalo = TimeSpan.FromMilliseconds(100);

    /// <summary>Consulta a condição até ela valer; falha com mensagem ao estourar o limite.</summary>
    public static async Task AteAsync(Func<Task<bool>> condicao, TimeSpan limite)
    {
        var relogio = Stopwatch.StartNew();
        while (!await condicao())
        {
            if (relogio.Elapsed >= limite)
                throw new TimeoutException($"A condição esperada não foi atendida em {limite.TotalSeconds} s.");

            await Task.Delay(Intervalo);
        }
    }
}
