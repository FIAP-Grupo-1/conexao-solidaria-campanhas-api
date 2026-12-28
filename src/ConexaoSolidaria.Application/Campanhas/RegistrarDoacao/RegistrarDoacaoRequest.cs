namespace ConexaoSolidaria.Application.Campanhas.RegistrarDoacao;

/// <summary>Sem o doador: ele vem do token.</summary>
public sealed record RegistrarDoacaoRequest(Guid? IdCampanha, decimal? ValorDoacao);
