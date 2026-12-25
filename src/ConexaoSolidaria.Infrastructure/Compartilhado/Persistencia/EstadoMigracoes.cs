namespace ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia;

/// <summary>Sinal compartilhado (singleton) entre quem aplica as migrations e o health check.</summary>
public sealed class EstadoMigracoes
{
    private volatile bool _concluidas;

    public bool Concluidas => _concluidas;

    public void MarcarConcluidas() => _concluidas = true;
}
