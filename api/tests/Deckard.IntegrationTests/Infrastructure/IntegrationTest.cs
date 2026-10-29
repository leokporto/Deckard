namespace Deckard.IntegrationTests.Infrastructure;

/// <summary>
/// Clears every table before each test and exposes a fresh API factory.
/// </summary>
public abstract class IntegrationTest(SqlServerFixture database) : IAsyncLifetime
{
    protected SqlServerFixture Database { get; } = database;

    protected DeckardApiFactory Api { get; } = new(database.ConnectionString);

    protected TestData Data { get; } = new(database.ConnectionString);

    protected HttpClient AdminClient => Api.CreateClient("admin@spin", "Admin");

    protected HttpClient ViewerClient => Api.CreateClient("leitor@spin", "Viewer");

    public virtual async ValueTask InitializeAsync() => await Database.ResetAsync();

    public virtual async ValueTask DisposeAsync()
    {
        await Api.DisposeAsync();
        GC.SuppressFinalize(this);
    }
}
