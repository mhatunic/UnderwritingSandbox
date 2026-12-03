using MongoDB.Bson;
using MongoDB.Driver;

namespace UnderwritingSandbox.Infrastructure.Quotes;

public sealed class MongoQuoteReadModel(IMongoDatabase database)
{
    private readonly IMongoCollection<QuoteReadDocument> _quotes =
        database.GetCollection<QuoteReadDocument>("quotes");

    public Task PingAsync(CancellationToken cancellationToken) =>
        database.RunCommandAsync<BsonDocument>(new BsonDocument("ping", 1), cancellationToken: cancellationToken);

    public async Task EnsureIndexAsync(CancellationToken cancellationToken)
    {
        var keys = Builders<QuoteReadDocument>.IndexKeys
            .Ascending(quote => quote.SubmissionId)
            .Descending(quote => quote.Id);
        await _quotes.Indexes.CreateOneAsync(new CreateIndexModel<QuoteReadDocument>(keys),
            cancellationToken: cancellationToken);
    }

    public async Task<IReadOnlyList<QuoteReadDocument>> ListForSubmissionAsync(
        int submissionId, CancellationToken cancellationToken) =>
        await _quotes.Find(quote => quote.SubmissionId == submissionId)
            .SortByDescending(quote => quote.Id)
            .ToListAsync(cancellationToken);

    public async Task UpsertAsync(QuoteReadDocument quote, CancellationToken cancellationToken)
    {
        await _quotes.ReplaceOneAsync(
            existing => existing.Id == quote.Id, quote,
            new ReplaceOptions { IsUpsert = true }, cancellationToken);
    }
}
