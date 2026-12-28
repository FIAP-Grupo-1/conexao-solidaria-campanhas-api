using ConexaoSolidaria.Domain.Campanhas.Excecoes;
using ConexaoSolidaria.Domain.Compartilhado.Excecoes;

namespace ConexaoSolidaria.Domain.Campanhas;

/// <summary>Campanha de arrecadação. O total arrecadado não fica aqui: quem o grava é o Worker.</summary>
public sealed class Campanha
{
    public const int TituloMinimo = 3;
    public const int TituloMaximo = 150;
    public const int DescricaoMinima = 1;
    public const int DescricaoMaxima = 2000;
    public const decimal MetaMinima = 0.01m;
    public const decimal MetaMaxima = 9999999999999999.99m;

    private const int CasasDecimais = 2;

    private Campanha(Guid id, DateTimeOffset criadoEm)
    {
        Id = id;
        CriadoEm = criadoEm;
    }

    public Guid Id { get; private set; }
    public string Titulo { get; private set; } = "";
    public string Descricao { get; private set; } = "";
    public DateTimeOffset DataInicio { get; private set; }
    public DateTimeOffset DataFim { get; private set; }
    public decimal MetaFinanceira { get; private set; }
    public StatusCampanha Status { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; }

    public static Campanha Criar(
        string? titulo,
        string? descricao,
        DateTimeOffset? dataInicio,
        DateTimeOffset? dataFim,
        decimal? metaFinanceira,
        StatusCampanha? status,
        DateTimeOffset agora)
    {
        var campanha = new Campanha(Guid.CreateVersion7(agora), agora);
        campanha.Preencher(
            titulo, descricao, dataInicio, dataFim, metaFinanceira, status, agora, dataFimAtual: null);
        return campanha;
    }

    /// <summary>Só recusa término no passado se a data mudou: uma campanha vencida ainda pode ser concluída.</summary>
    public void Editar(
        string? titulo,
        string? descricao,
        DateTimeOffset? dataInicio,
        DateTimeOffset? dataFim,
        decimal? metaFinanceira,
        StatusCampanha? status,
        DateTimeOffset agora) =>
        Preencher(titulo, descricao, dataInicio, dataFim, metaFinanceira, status, agora, dataFimAtual: DataFim);

    /// <summary>
    /// Recebe só se estiver ativa e dentro do prazo. A campanha precisa ter sido lida com bloqueio, e a hora, depois dela.
    /// </summary>
    public Doacao ReceberDoacao(Guid doadorId, ValorDaDoacao valor, DateTimeOffset agora)
    {
        if (Status != StatusCampanha.Ativa)
            throw new CampanhaNaoAtivaException();

        var momento = CortarFracao(agora);
        if (momento < CortarFracao(DataInicio))
            throw new CampanhaNaoIniciadaException();
        if (momento > CortarFracao(DataFim))
            throw new CampanhaTerminadaException();

        return new Doacao(Guid.CreateVersion7(agora), Id, doadorId, valor.Valor, CortarEm(agora, TimeSpan.TicksPerMillisecond));
    }

    // Valida tudo antes de atribuir: se lançar, a campanha fica como estava.
    private void Preencher(
        string? titulo,
        string? descricao,
        DateTimeOffset? dataInicio,
        DateTimeOffset? dataFim,
        decimal? metaFinanceira,
        StatusCampanha? status,
        DateTimeOffset agora,
        DateTimeOffset? dataFimAtual)
    {
        var tituloValido = ValidarTitulo(titulo);
        var descricaoValida = ValidarDescricao(descricao);
        var inicio = CortarFracao(dataInicio ?? throw new CampoObrigatorioException("dataInicio"));
        var fim = CortarFracao(dataFim ?? throw new CampoObrigatorioException("dataFim"));
        var meta = ValidarMeta(metaFinanceira ?? throw new CampoObrigatorioException("metaFinanceira"));
        var statusValido = ValidarStatus(status ?? throw new CampoObrigatorioException("status"));

        if (fim < inicio)
            throw new PeriodoInvalidoException();

        var dataFimMudou = dataFimAtual is not { } atual || fim != CortarFracao(atual);
        if (dataFimMudou && fim < CortarFracao(agora))
            throw new DataFimNoPassadoException();

        Titulo = tituloValido;
        Descricao = descricaoValida;
        DataInicio = inicio;
        DataFim = fim;
        MetaFinanceira = meta;
        Status = statusValido;
    }

    private static string ValidarTitulo(string? valor)
    {
        var titulo = (valor ?? throw new CampoObrigatorioException("titulo")).Trim();
        return titulo.Length is < TituloMinimo or > TituloMaximo || titulo.Any(NaoCabeNoTitulo)
            ? throw new TituloInvalidoException()
            : titulo;
    }

    // Além dos de controle: separadores de linha e de parágrafo e os que mudam a direção do texto. A categoria de
    // formatação inteira não serve, porque os emojis compostos usam o U+200D.
    private static bool NaoCabeNoTitulo(char caractere) =>
        char.IsControl(caractere)
        || caractere is (>= '\u2028' and <= '\u202E') or (>= '\u2066' and <= '\u2069');

    private static string ValidarDescricao(string? valor)
    {
        var descricao = (valor ?? throw new CampoObrigatorioException("descricao")).Trim();
        return descricao.Length is < DescricaoMinima or > DescricaoMaxima
            || descricao.Any(caractere => char.IsControl(caractere) && caractere is not ('\r' or '\n' or '\t'))
            ? throw new DescricaoInvalidaException()
            : descricao;
    }

    // Somar 0.00 fixa as 2 casas: a resposta da criação fica igual à da consulta, que vem do banco.
    private static decimal ValidarMeta(decimal valor) =>
        valor is < MetaMinima or > MetaMaxima || decimal.Round(valor, CasasDecimais) != valor
            ? throw new MetaFinanceiraInvalidaException()
            : decimal.Round(valor, CasasDecimais) + 0.00m;

    private static StatusCampanha ValidarStatus(StatusCampanha valor) =>
        Enum.IsDefined(valor) ? valor : throw new StatusInvalidoException();

    // Em UTC e sem fração de segundo: a data devolvida pela consulta volta igual na edição.
    private static DateTimeOffset CortarFracao(DateTimeOffset valor) => CortarEm(valor, TimeSpan.TicksPerSecond);

    private static DateTimeOffset CortarEm(DateTimeOffset valor, long unidade) =>
        new(valor.UtcTicks - (valor.UtcTicks % unidade), TimeSpan.Zero);
}
