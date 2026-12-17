using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace UnderwritingSandbox.Infrastructure.Portfolio;

public sealed record BoundPolicyReadDocument(
    [property: BsonId] int PolicyId,
    [property: BsonElement("submissionId")] int SubmissionId,
    [property: BsonElement("quoteOptionId")] int QuoteOptionId,
    [property: BsonElement("region")] string Region,
    [property: BsonElement("classOfBusiness")] string ClassOfBusiness,
    [property: BsonElement("boundLimit"), BsonRepresentation(BsonType.Decimal128)] decimal BoundLimit);
