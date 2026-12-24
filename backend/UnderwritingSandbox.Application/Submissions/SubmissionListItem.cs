namespace UnderwritingSandbox.Application.Submissions;

public sealed record SubmissionListItem(int Id, string InsuredName, string Broker, string ClassOfBusiness,
    string Status, DateOnly InceptionDate);
