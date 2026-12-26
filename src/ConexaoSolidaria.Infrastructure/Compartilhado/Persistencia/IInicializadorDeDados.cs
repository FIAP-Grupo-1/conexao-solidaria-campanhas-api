namespace ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia;

/// <summary>Dados que um módulo precisa ter no banco antes de a API ficar pronta. Pode rodar em várias réplicas ao mesmo tempo.</summary>
public interface IInicializadorDeDados
{
    Task ExecutarAsync(CancellationToken ct);
}
