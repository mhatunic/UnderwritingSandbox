using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace UnderwritingSandbox.Infrastructure.Quotes;

public sealed record QuoteReadDocument(
    [property: BsonId] int Id,
    [property: BsonElement("submissionId")] int SubmissionId,
    [property: BsonElement("brokerId")] int BrokerId,
    [property: BsonElement("brokerName")] string BrokerName,
    [property: BsonElement("insuredName")] string InsuredName,
    [property: BsonElement("technicalPrice"), BsonRepresentation(BsonType.Decimal128)] decimal? TechnicalPrice,
    [property: BsonElement("benchmarkPrice"), BsonRepresentation(BsonType.Decimal128)] decimal? BenchmarkPrice,
    [property: BsonElement("isRenewal")] bool? IsRenewal,
    [property: BsonElement("expiringPremium"), BsonRepresentation(BsonType.Decimal128)] decimal? ExpiringPremium,
    [property: BsonElement("rateChangePercent"), BsonRepresentation(BsonType.Decimal128)] decimal? RateChangePercent,
    [property: BsonElement("rateChangeOverridePercent"), BsonRepresentation(BsonType.Decimal128)] decimal? RateChangeOverridePercent,
    [property: BsonElement("rateChangeOverrideComment")] string? RateChangeOverrideComment,
    [property: BsonElement("options")] QuoteOptionReadDocument[] Options);

public sealed record QuoteOptionReadDocument(
    [property: BsonElement("optionId")] int OptionId,
    [property: BsonElement("premium"), BsonRepresentation(BsonType.Decimal128)] decimal Premium,
    [property: BsonElement("limit"), BsonRepresentation(BsonType.Decimal128)] decimal Limit,
    [property: BsonElement("deductible"), BsonRepresentation(BsonType.Decimal128)] decimal Deductible);
