using UnderwritingSandbox.Application.Licensing;

namespace UnderwritingSandbox.Infrastructure.Licensing;

public sealed class ConfiguredInsurerLegalEntityCatalog(LicensingOptions options) : IInsurerLegalEntityCatalog
{
    private readonly IReadOnlyList<InsurerLegalEntity> _entities = Array.AsReadOnly(
        options.LegalEntities.Select(entry => new InsurerLegalEntity(
            LicensingOptions.NormalizeIdentifier(entry!.Code!), entry.Name!.Trim())).ToArray());

    public IReadOnlyList<InsurerLegalEntity> GetAll() => _entities;

    public InsurerLegalEntity? Find(string code)
    {
        var normalizedCode = LicensingOptions.NormalizeIdentifier(code);
        return _entities.FirstOrDefault(entity => entity.Code == normalizedCode);
    }
}
