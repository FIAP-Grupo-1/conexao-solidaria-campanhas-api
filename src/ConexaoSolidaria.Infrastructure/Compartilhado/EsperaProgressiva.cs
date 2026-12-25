namespace ConexaoSolidaria.Infrastructure.Compartilhado;

/// <summary>Espera entre tentativas: dobra a cada chamada, até o máximo.</summary>
public sealed class EsperaProgressiva(TimeSpan inicial, TimeSpan maxima)
{
    private TimeSpan? _proxima;

    public TimeSpan Proxima()
    {
        var atual = _proxima ?? inicial;
        var dobro = atual * 2;
        _proxima = dobro < maxima ? dobro : maxima;
        return atual;
    }

    public void Reiniciar() => _proxima = null;
}
