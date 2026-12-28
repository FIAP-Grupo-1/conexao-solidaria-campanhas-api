using ConexaoSolidaria.Domain.Compartilhado.Excecoes;

namespace ConexaoSolidaria.Domain.Campanhas.Excecoes;

public sealed class CampanhaNaoIniciadaException() : RegraNegocioException("A campanha ainda não começou e não recebe doações.");
