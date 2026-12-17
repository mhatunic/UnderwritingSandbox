namespace UnderwritingSandbox.Infrastructure.Messaging;

public sealed class UnderwritingKafkaOptions
{
    public const string SectionName = "Kafka";

    public string BootstrapServers { get; init; } = "";
    public string Topic { get; init; } = "";
    public string AuditGroupId { get; init; } = "";
    public string PortfolioGroupId { get; init; } = "";
}
