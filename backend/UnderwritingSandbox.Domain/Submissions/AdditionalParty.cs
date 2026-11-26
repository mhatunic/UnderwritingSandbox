namespace UnderwritingSandbox.Domain.Submissions;

public sealed class AdditionalParty
{
    public int Id { get; private set; }
    public int SubmissionId { get; private set; }
    public string Name { get; private set; } = "";

    private AdditionalParty() { }

    internal AdditionalParty(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name.Trim();
    }
}
