namespace UnderwritingSandbox.Infrastructure.Messaging;

public sealed class InboxMessage
{
    public const int MaxMessageIdLength = 255;

    public string MessageId { get; private set; } = null!;
    public int BindRequestId { get; private set; }
    public DateTimeOffset ProcessedAt { get; private set; }

    private InboxMessage() { }

    public InboxMessage(string messageId, int bindRequestId, DateTimeOffset processedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(messageId.Length, MaxMessageIdLength, nameof(messageId));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(bindRequestId);

        MessageId = messageId;
        BindRequestId = bindRequestId;
        ProcessedAt = processedAt.ToUniversalTime();
    }
}
