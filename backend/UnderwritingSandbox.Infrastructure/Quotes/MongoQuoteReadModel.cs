using MongoDB.Bson;
using MongoDB.Driver;

namespace UnderwritingSandbox.Infrastructure.Quotes;

public sealed class MongoQuoteReadModel(IMongoDatabase database)
{
    private readonly IMongoCollection<QuoteReadDocument> _quotes =
        database.GetCollection<QuoteReadDocument>("quotes");

    public Task PingAsync(CancellationToken cancellationToken) =>
        database.RunCommandAsync<BsonDocument>(new BsonDocument("ping", 1), cancellationToken: cancellationToken);

    public async Task UpsertAsync(QuoteReadDocument quote, CancellationToken cancellationToken)
    {
        await _quotes.ReplaceOneAsync(
            existing => existing.Id == quote.Id, quote,
            new ReplaceOptions { IsUpsert = true }, cancellationToken);
    }
}
