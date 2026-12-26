namespace ConexaoSolidaria.Application.Identidade.Abstracoes;

public sealed record TokenDeAcesso(string Valor, int ExpiraEmSegundos);
