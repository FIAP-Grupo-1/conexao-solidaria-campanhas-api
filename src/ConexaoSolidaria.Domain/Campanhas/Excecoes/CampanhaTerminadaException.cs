using ConexaoSolidaria.Domain.Compartilhado.Excecoes;

namespace ConexaoSolidaria.Domain.Campanhas.Excecoes;

public sealed class CampanhaTerminadaException() : RegraNegocioException("O prazo para doar a esta campanha já terminou.");
