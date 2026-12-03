namespace UnderwritingSandbox.Infrastructure.Quotes;

public sealed class MongoQuoteReadModelOptions
{
    public const string SectionName = "MongoReadModel";

    public string ConnectionString { get; init; } = "";
    public string DatabaseName { get; init; } = "";
}
