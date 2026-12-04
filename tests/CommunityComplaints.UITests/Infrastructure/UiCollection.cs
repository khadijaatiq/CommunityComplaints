namespace CommunityComplaints.UITests.Infrastructure;

/// <summary>All UI tests share one running app and database, and run one at a time.</summary>
[CollectionDefinition(Name)]
public sealed class UiCollection : ICollectionFixture<UiAppFactory>
{
    public const string Name = "UI";
}
