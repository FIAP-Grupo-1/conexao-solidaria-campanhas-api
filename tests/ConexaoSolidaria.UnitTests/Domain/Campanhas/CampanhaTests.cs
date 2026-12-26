using System.Globalization;
using ConexaoSolidaria.Domain.Campanhas;
using ConexaoSolidaria.Domain.Campanhas.Excecoes;
using ConexaoSolidaria.Domain.Compartilhado.Excecoes;

namespace ConexaoSolidaria.UnitTests.Domain.Campanhas;

public sealed class CampanhaTests
{
    private const string Titulo = "O título deve ter de 3 a 150 caracteres, sem caracteres de controle.";

    private const string Descricao =
        "A descrição deve ter de 1 a 2000 caracteres e, entre os de controle, só aceita quebra de linha e tabulação.";

    private const string Meta =
        "A meta financeira deve ser maior que zero, com até 2 casas decimais, e no máximo 9999999999999999.99.";

    private static readonly DateTimeOffset Agora = new(2027, 1, 15, 12, 0, 0, TimeSpan.Zero);

    private static readonly Dados Validos = new(
        "Campanha do Agasalho", "Cobertores e roupas.", Agora.AddDays(-5), Agora.AddDays(30), 15000m, StatusCampanha.Ativa);

    // Todos os campos diferentes de Validos: se a edição atribuísse algum antes de lançar, o teste veria.
    private static readonly Dados Outros = new(
        "Outro título", "Outra descrição", Agora.AddDays(-3), Agora.AddDays(60), 20m, StatusCampanha.Cancelada);

    // Cada caso muda um campo só em relação a dados válidos.
    private static readonly Dictionary<string, Caso> Invalidos = new()
    {
        ["título nulo"] = new(d => d with { Titulo = null }, typeof(TituloInvalidoException), Titulo),
        ["título curto depois do Trim"] = new(d => d with { Titulo = "  ab  " }, typeof(TituloInvalidoException), Titulo),
        ["título com 151"] = new(d => d with { Titulo = new string('a', 151) }, typeof(TituloInvalidoException), Titulo),
        ["título com quebra de linha"] = new(d => d with { Titulo = "abc\ndef" }, typeof(TituloInvalidoException), Titulo),
        ["descrição nula"] = new(d => d with { Descricao = null }, typeof(DescricaoInvalidaException), Descricao),
        ["descrição só com espaços"] = new(d => d with { Descricao = "   " }, typeof(DescricaoInvalidaException), Descricao),
        ["descrição com 2001"] =
            new(d => d with { Descricao = new string('a', 2001) }, typeof(DescricaoInvalidaException), Descricao),
        ["descrição com caractere nulo"] =
            new(d => d with { Descricao = "abc\0def" }, typeof(DescricaoInvalidaException), Descricao),
        ["início ausente"] = Ausente(d => d with { DataInicio = null }, "dataInicio"),
        ["término ausente"] = Ausente(d => d with { DataFim = null }, "dataFim"),
        ["meta ausente"] = Ausente(d => d with { Meta = null }, "metaFinanceira"),
        ["status ausente"] = Ausente(d => d with { Status = null }, "status"),
        ["status fora da lista"] = new(
            d => d with { Status = (StatusCampanha)3 },
            typeof(StatusInvalidoException),
            "O status deve ser Ativa, Concluida ou Cancelada."),
        ["término antes do início"] = new(
            d => d with { DataInicio = d.DataFim!.Value.AddSeconds(1) },
            typeof(PeriodoInvalidoException),
            "A data de término não pode ser anterior à data de início."),
        ["término 1 s antes de agora"] = new(
            d => d with { DataFim = Agora.AddSeconds(-1) },
            typeof(DataFimNoPassadoException),
            "A data de término não pode estar no passado."),
        ["meta zero"] = MetaInvalida(0m),
        ["meta negativa"] = MetaInvalida(-1m),
        ["meta com 3 casas"] = MetaInvalida(10.555m),
        ["meta acima do máximo"] = MetaInvalida(10000000000000000m),
    };

    public static TheoryData<string> CasosInvalidos => [.. Invalidos.Keys];

    public static TheoryData<StatusCampanha, StatusCampanha> MudancasDeStatus
    {
        get
        {
            var mudancas = new TheoryData<StatusCampanha, StatusCampanha>();
            foreach (var de in Enum.GetValues<StatusCampanha>())
            {
                foreach (var para in Enum.GetValues<StatusCampanha>())
                    mudancas.Add(de, para);
            }

            return mudancas;
        }
    }

    [Theory]
    [MemberData(nameof(CasosInvalidos))]
    public void Criar_QuandoCampoForaDaRegra_DeveLancarComAMensagemDaRegra(string nome)
    {
        var caso = Invalidos[nome];

        var erro = Should.Throw<ValidacaoException>(() => Criar(caso.Alterar(Validos)));

        erro.ShouldBeOfType(caso.Tipo);
        erro.Message.ShouldBe(caso.Mensagem);
    }

    [Theory]
    [MemberData(nameof(CasosInvalidos))]
    public void Editar_QuandoCampoForaDaRegra_DeveLancarSemMudarNada(string nome)
    {
        var caso = Invalidos[nome];
        var campanha = Criar(Validos);
        var antes = LerTudo(campanha);

        var erro = Should.Throw<ValidacaoException>(() => Editar(campanha, caso.Alterar(Outros), Agora));

        erro.ShouldBeOfType(caso.Tipo);
        LerTudo(campanha).ShouldBe(antes);
    }

    [Fact]
    public void Criar_QuandoDadosValidos_DeveNormalizar()
    {
        var agora = Agora.AddTicks(1234567);

        var campanha = Criar(
            new(
                "  Campanha do Agasalho ",
                " linha 1\r\n\tlinha 2 ",
                new DateTimeOffset(2027, 1, 10, 21, 0, 0, 999, TimeSpan.FromHours(-3)),
                new DateTimeOffset(2027, 2, 10, 21, 0, 0, 999, TimeSpan.FromHours(-3)),
                10.5m,
                StatusCampanha.Ativa),
            agora);

        campanha.Id.Version.ShouldBe(7);
        campanha.CriadoEm.ShouldBe(agora);
        campanha.Titulo.ShouldBe("Campanha do Agasalho");
        campanha.Descricao.ShouldBe("linha 1\r\n\tlinha 2");
        campanha.DataInicio.EqualsExact(new(2027, 1, 11, 0, 0, 0, TimeSpan.Zero)).ShouldBeTrue();
        campanha.DataFim.EqualsExact(new(2027, 2, 11, 0, 0, 0, TimeSpan.Zero)).ShouldBeTrue();
        campanha.MetaFinanceira.ToString(CultureInfo.InvariantCulture).ShouldBe("10.50");
    }

    [Theory]
    [InlineData(Campanha.TituloMinimo, Campanha.DescricaoMinima, "0.01")]
    [InlineData(Campanha.TituloMaximo, Campanha.DescricaoMaxima, "9999999999999999.99")]
    public void Criar_QuandoTextosEMetaNoLimite_DeveAceitar(int titulo, int descricao, string meta)
    {
        var campanha = Criar(Validos with
        {
            Titulo = new string('a', titulo),
            Descricao = new string('b', descricao),
            Meta = decimal.Parse(meta, CultureInfo.InvariantCulture),
        });

        campanha.Titulo.Length.ShouldBe(titulo);
        campanha.Descricao.Length.ShouldBe(descricao);
        campanha.MetaFinanceira.ToString(CultureInfo.InvariantCulture).ShouldBe(meta);
    }

    // Separadores de linha e de parágrafo e os controles que invertem a direção do texto.
    [Theory]
    [InlineData(0x2028)]
    [InlineData(0x2029)]
    [InlineData(0x202A)]
    [InlineData(0x202B)]
    [InlineData(0x202C)]
    [InlineData(0x202D)]
    [InlineData(0x202E)]
    [InlineData(0x2066)]
    [InlineData(0x2067)]
    [InlineData(0x2068)]
    [InlineData(0x2069)]
    public void Criar_QuandoTituloQuebraLinhaOuMudaADirecao_DeveLancar(int codigo) =>
        Should.Throw<TituloInvalidoException>(() => Criar(Validos with { Titulo = $"abc{(char)codigo}def" }))
            .Message.ShouldBe(Titulo);

    // O emoji composto é unido pelo U+200D, que é da categoria de formatação.
    [Fact]
    public void Criar_QuandoTituloComEmojiComposto_DeveAceitar()
    {
        const string titulo = "Família \U0001F468\u200D\U0001F469\u200D\U0001F467 unida";

        Criar(Validos with { Titulo = titulo }).Titulo.ShouldBe(titulo);
    }

    [Fact]
    public void Criar_QuandoInicioETerminoSaoAgora_DeveAceitar() =>
        Criar(Validos with { DataInicio = Agora, DataFim = Agora }).DataFim.ShouldBe(Agora);

    [Fact]
    public void Criar_QuandoTerminoNoSegundoAtualComFracaoMenor_DeveAceitar() =>
        Criar(Validos with { DataFim = Agora.AddMilliseconds(100) }, Agora.AddMilliseconds(900)).DataFim.ShouldBe(Agora);

    [Fact]
    public void Criar_QuandoInicioFuturo_DeveAceitar() =>
        Criar(Validos with { DataInicio = Agora.AddDays(10) }).DataInicio.ShouldBe(Agora.AddDays(10));

    [Theory]
    [InlineData(StatusCampanha.Ativa)]
    [InlineData(StatusCampanha.Concluida)]
    [InlineData(StatusCampanha.Cancelada)]
    public void Criar_QuandoQualquerStatusDaLista_DeveAceitar(StatusCampanha status) =>
        Criar(Validos with { Status = status }).Status.ShouldBe(status);

    [Theory]
    [MemberData(nameof(MudancasDeStatus))]
    public void Editar_QuandoStatusMuda_DeveAceitarEmQualquerSentido(StatusCampanha de, StatusCampanha para)
    {
        var campanha = Criar(Validos with { Status = de });

        Editar(campanha, Validos with { Status = para }, Agora);

        campanha.Status.ShouldBe(para);
    }

    [Fact]
    public void Editar_QuandoDadosValidos_DeveTrocarOsSeisCamposEManterIdECriadoEm()
    {
        var campanha = Criar(Validos);
        var (id, criadoEm) = (campanha.Id, campanha.CriadoEm);

        Editar(campanha, Outros, Agora.AddDays(1));

        LerTudo(campanha).ShouldBe((id, criadoEm, Outros));
    }

    // O mesmo instante, escrito em outro fuso e com fração: é o que volta de um cliente que formata a data.
    [Fact]
    public void Editar_QuandoCampanhaVencidaSemMudarOTermino_DeveAceitar()
    {
        var campanha = Criar(Validos);
        var mesmoTermino = Validos.DataFim!.Value.ToOffset(TimeSpan.FromHours(-3)).AddMilliseconds(700);

        Editar(
            campanha, Validos with { DataFim = mesmoTermino, Status = StatusCampanha.Concluida }, Agora.AddYears(1));

        campanha.Status.ShouldBe(StatusCampanha.Concluida);
        campanha.DataFim.ShouldBe(Validos.DataFim.Value);
    }

    [Fact]
    public void Editar_QuandoCampanhaVencidaMudaOTerminoParaOPassado_DeveLancar()
    {
        var campanha = Criar(Validos);

        Should.Throw<DataFimNoPassadoException>(() => Editar(
            campanha, Validos with { DataFim = Validos.DataFim!.Value.AddSeconds(1) }, Agora.AddYears(1)));
    }

    private static Caso Ausente(Func<Dados, Dados> alterar, string campo) =>
        new(alterar, typeof(CampoObrigatorioException), $"O campo {campo} é obrigatório.");

    private static Caso MetaInvalida(decimal valor) =>
        new(d => d with { Meta = valor }, typeof(MetaFinanceiraInvalidaException), Meta);

    private static Campanha Criar(Dados dados, DateTimeOffset? agora = null) => Campanha.Criar(
        dados.Titulo, dados.Descricao, dados.DataInicio, dados.DataFim, dados.Meta, dados.Status, agora ?? Agora);

    private static void Editar(Campanha campanha, Dados dados, DateTimeOffset agora) => campanha.Editar(
        dados.Titulo, dados.Descricao, dados.DataInicio, dados.DataFim, dados.Meta, dados.Status, agora);

    private static (Guid Id, DateTimeOffset CriadoEm, Dados Dados) LerTudo(Campanha campanha) =>
        (campanha.Id, campanha.CriadoEm, new(
            campanha.Titulo,
            campanha.Descricao,
            campanha.DataInicio,
            campanha.DataFim,
            campanha.MetaFinanceira,
            campanha.Status));

    private sealed record Dados(
        string? Titulo,
        string? Descricao,
        DateTimeOffset? DataInicio,
        DateTimeOffset? DataFim,
        decimal? Meta,
        StatusCampanha? Status);

    private sealed record Caso(Func<Dados, Dados> Alterar, Type Tipo, string Mensagem);
}
