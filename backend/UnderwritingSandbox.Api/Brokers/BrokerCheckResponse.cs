namespace UnderwritingSandbox.Api.Brokers;

public sealed record BrokerCheckResponse(
    int BrokerId,
    string Region,
    string Stage,
    string Status,
    string Message);
