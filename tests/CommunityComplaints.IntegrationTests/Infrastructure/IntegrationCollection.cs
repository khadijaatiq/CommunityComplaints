namespace CommunityComplaints.IntegrationTests.Infrastructure;

/// <summary>
/// Every test class marked [Collection(IntegrationCollection.Name)] shares one
/// <see cref="CommunityComplaintsAppFactory"/> (one app, one SQL Server container).
/// Tests in a collection run one after another, which they must, because they share the database.
/// </summary>
[CollectionDefinition(Name)]
public sealed class IntegrationCollection : ICollectionFixture<CommunityComplaintsAppFactory>
{
    public const string Name = "Integration";
}
