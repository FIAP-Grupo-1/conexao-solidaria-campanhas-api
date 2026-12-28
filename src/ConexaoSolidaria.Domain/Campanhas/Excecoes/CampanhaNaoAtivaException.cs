using ConexaoSolidaria.Domain.Compartilhado.Excecoes;

namespace ConexaoSolidaria.Domain.Campanhas.Excecoes;

public sealed class CampanhaNaoAtivaException() : RegraNegocioException("A campanha não está ativa e não recebe doações.");
