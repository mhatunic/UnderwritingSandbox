namespace UnderwritingSandbox.Application.Licensing;

public sealed record InsurerLegalEntity(string Code, string Name);

public interface IInsurerLegalEntityCatalog
{
    IReadOnlyList<InsurerLegalEntity> GetAll();

    InsurerLegalEntity? Find(string code);
}
