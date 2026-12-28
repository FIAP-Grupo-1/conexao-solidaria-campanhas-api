using ConexaoSolidaria.Domain.Compartilhado.Excecoes;

namespace ConexaoSolidaria.Domain.Campanhas.Excecoes;

public sealed class CampanhaNaoEncontradaException() : NaoEncontradoException("Campanha não encontrada.");
