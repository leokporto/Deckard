using Deckard.Infrastructure.Options;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;

namespace Deckard.Infrastructure.Data;

// Keep the default Min Pool Size (0): idle pooled connections must close so Azure SQL can auto-pause.
public sealed class SqlConnectionFactory(IOptions<DatabaseOptions> options)
{
    public SqlConnection Create() => new(options.Value.ConnectionString);
}
