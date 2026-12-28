using ConexaoSolidaria.Domain.Compartilhado.Excecoes;

namespace ConexaoSolidaria.API.Configuration;

internal sealed class DataSemFusoException() : ValidacaoException(
    "Informe as datas com hora e fuso, como 2027-01-31T23:59:59-03:00 ou 2027-02-01T02:59:59Z.");
