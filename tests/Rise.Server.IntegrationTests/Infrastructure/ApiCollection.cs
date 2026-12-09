namespace Rise.Server.IntegrationTests.Infrastructure;

/// <summary>Groups the test classes that share one server and one postgres container.</summary>
// * one container for the whole run instead of one per class, the classes run one after the other
[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<RiseApiFactory>
{
    /// <summary>Name to put in the Collection attribute of a test class.</summary>
    public const string Name = "Api";
}
