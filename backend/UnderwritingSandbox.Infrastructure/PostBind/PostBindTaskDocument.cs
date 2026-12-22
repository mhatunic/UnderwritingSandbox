namespace UnderwritingSandbox.Infrastructure.PostBind;

public sealed class PostBindTaskDocument
{
    public int TaskId { get; private set; }
    public byte[] Content { get; private set; } = null!;

    private PostBindTaskDocument() { }

    public PostBindTaskDocument(int taskId, byte[] content)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(taskId);
        ArgumentNullException.ThrowIfNull(content);
        if (content.Length == 0)
            throw new ArgumentException("The document cannot be empty.", nameof(content));

        TaskId = taskId;
        Content = content;
    }
}
