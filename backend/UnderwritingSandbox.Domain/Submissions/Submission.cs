using UnderwritingSandbox.Domain.Brokers;
using UnderwritingSandbox.Domain.Insureds;

namespace UnderwritingSandbox.Domain.Submissions;

public sealed class Submission
{
    private readonly List<RiskLocation> _riskLocations = [];
    private readonly List<AdditionalParty> _additionalParties = [];

    public int Id { get; private set; }
    public int BrokerId { get; private set; }
    public Broker Broker { get; private set; } = null!;
    public int InsuredId { get; private set; }
    public Insured Insured { get; private set; } = null!;
    public string ClassOfBusiness { get; private set; } = "";
    public string? ProposedInsurerLegalEntityCode { get; private set; }
    public decimal Limit { get; private set; }
    public DateOnly InceptionDate { get; private set; }
    public string Status { get; private set; } = "Submitted";
    public int Version { get; private set; } = 1;
    public IReadOnlyList<RiskLocation> RiskLocations => _riskLocations.AsReadOnly();
    public IReadOnlyList<AdditionalParty> AdditionalParties => _additionalParties.AsReadOnly();

    public void AddAdditionalParty(string name) => _additionalParties.Add(new AdditionalParty(name));

    public void AddRiskLocation(string name, string countryCode)
    {
        _riskLocations.Add(new RiskLocation(name, countryCode));
    }

    public bool TryReplaceRiskLocations(IReadOnlyList<RiskLocationEdit> edits)
    {
        var retainedIds = new HashSet<int>();
        foreach (var edit in edits)
        {
            if (edit.Id is int id &&
                (id <= 0 || !retainedIds.Add(id) || !_riskLocations.Any(location => location.Id == id)))
                return false;
        }

        _riskLocations.RemoveAll(location => !retainedIds.Contains(location.Id));
        foreach (var edit in edits)
        {
            if (edit.Id is int id)
                _riskLocations.Single(location => location.Id == id).ChangeDetails(edit.Name, edit.CountryCode);
            else
                AddRiskLocation(edit.Name, edit.CountryCode);
        }

        Version = checked(Version + 1);
        return true;
    }

    public void AssignId(int id)
    {
        if (id <= 0)
            throw new ArgumentOutOfRangeException(nameof(id));
        if (Id != 0)
            throw new InvalidOperationException("Submission already has an ID.");
        Id = id;
    }

    private Submission() { }

    public Submission(Broker broker, Insured insured, string classOfBusiness,
        decimal limit, DateOnly inceptionDate, string? proposedInsurerLegalEntityCode = null)
    {
        ArgumentNullException.ThrowIfNull(broker);
        ArgumentNullException.ThrowIfNull(insured);
        Broker = broker;
        BrokerId = broker.Id;
        Insured = insured;
        InsuredId = insured.Id;
        ClassOfBusiness = classOfBusiness;
        ProposedInsurerLegalEntityCode = proposedInsurerLegalEntityCode;
        Limit = limit;
        InceptionDate = inceptionDate;
    }
}
