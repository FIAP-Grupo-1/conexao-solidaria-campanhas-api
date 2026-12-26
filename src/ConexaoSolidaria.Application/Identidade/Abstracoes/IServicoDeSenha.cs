namespace ConexaoSolidaria.Application.Identidade.Abstracoes;

public interface IServicoDeSenha
{
    string GerarHash(string senha);

    /// <summary>
    /// Com hash nulo, compara com um hash de descarte e devolve <c>false</c>: a resposta leva o mesmo tempo quando o
    /// usuário não existe.
    /// </summary>
    bool Verificar(string senha, string? hash);
}
