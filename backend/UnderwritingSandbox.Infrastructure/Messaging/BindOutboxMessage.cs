namespace UnderwritingSandbox.Infrastructure.Messaging;

public sealed class BindOutboxMessage
{
    public const int MaxMessageIdLength = 255;

    public string MessageId { get; private set; } = null!;
    public int BindRequestId { get; private set; }
    public string Payload { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? PublishedAt { get; private set; }

    private BindOutboxMessage() { }

    public BindOutboxMessage(string messageId, int bindRequestId, string payload, DateTimeOffset createdAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(messageId.Length, MaxMessageIdLength, nameof(messageId));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(bindRequestId);
        ArgumentException.ThrowIfNullOrWhiteSpace(payload);

        MessageId = messageId;
        BindRequestId = bindRequestId;
        Payload = payload;
        CreatedAt = createdAt.ToUniversalTime();
    }

    public void MarkPublished(DateTimeOffset publishedAt) =>
        PublishedAt = publishedAt.ToUniversalTime();
}
