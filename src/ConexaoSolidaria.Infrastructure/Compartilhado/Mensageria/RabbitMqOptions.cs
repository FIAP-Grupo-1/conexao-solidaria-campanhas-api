namespace ConexaoSolidaria.Infrastructure.Compartilhado.Mensageria;

public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    public string Host { get; init; } = "localhost";
    public int Port { get; init; } = 5672;
    public string VirtualHost { get; init; } = "/";
    public string Username { get; init; } = "";
    public string Password { get; init; } = "";
}
