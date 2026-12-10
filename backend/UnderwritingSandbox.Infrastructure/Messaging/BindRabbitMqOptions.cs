namespace UnderwritingSandbox.Infrastructure.Messaging;

public sealed class BindRabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    public string HostName { get; init; } = "127.0.0.1";
    public int Port { get; init; } = 5672;
    public string UserName { get; init; } = "underwriting";
    public string Password { get; init; } = "";
    public bool EnableDeadLetterReplay { get; init; }
}
