namespace ConexaoSolidaria.Application.Compartilhado;

public sealed record Paginacao
{
    private const int PaginaPadrao = 1;
    private const int TamanhoPadrao = 20;
    private const int PaginaMaxima = 1_000_000;
    private const int TamanhoMaximo = 100;

    private Paginacao(int pagina, int tamanhoPagina)
    {
        Pagina = pagina;
        TamanhoPagina = tamanhoPagina;
    }

    public int Pagina { get; }

    public int TamanhoPagina { get; }

    /// <summary>No máximo 99.999.900: os tetos garantem que a conta cabe em <see cref="int"/>.</summary>
    public int Pular => (Pagina - 1) * TamanhoPagina;

    public static Paginacao Criar(int? pagina, int? tamanhoPagina)
    {
        var (numero, tamanho) = (pagina ?? PaginaPadrao, tamanhoPagina ?? TamanhoPadrao);

        return numero is < 1 or > PaginaMaxima || tamanho is < 1 or > TamanhoMaximo
            ? throw new PaginacaoInvalidaException()
            : new Paginacao(numero, tamanho);
    }
}
