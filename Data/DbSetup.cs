using Npgsql;

namespace ChicksNDrip.Data;

public static class DbSetup
{
    public const string Postgres = "Postgres";
    public const string Sqlite = "Sqlite";

    /// <summary>
    /// Picks the database. A DATABASE_URL environment variable (what Render provides) always means PostgreSQL.
    /// Otherwise Database:Provider decides (default Sqlite, which needs no setup for local runs).
    /// </summary>
    public static (string Provider, string ConnectionString) Resolve(IConfiguration config)
    {
        var url = Environment.GetEnvironmentVariable("DATABASE_URL");
        if (!string.IsNullOrWhiteSpace(url)) return (Postgres, FromDatabaseUrl(url));

        var provider = config["Database:Provider"] ?? Sqlite;
        if (provider.Equals(Postgres, StringComparison.OrdinalIgnoreCase))
        {
            var cs = config.GetConnectionString("Postgres");
            if (string.IsNullOrWhiteSpace(cs))
                throw new InvalidOperationException("Database:Provider is Postgres but no ConnectionStrings:Postgres or DATABASE_URL was supplied.");
            return (Postgres, cs.Contains("://") ? FromDatabaseUrl(cs) : cs);
        }

        var sqlite = config.GetConnectionString("Sqlite");
        if (string.IsNullOrWhiteSpace(sqlite)) sqlite = "Data Source=App_Data/chicksndrip.db";
        return (Sqlite, sqlite);
    }

    // Converts postgres://user:password@host:port/dbname into an Npgsql connection string.
    private static string FromDatabaseUrl(string value)
    {
        if (!value.Contains("://")) return value; // already an Npgsql connection string

        var uri = new Uri(value);
        var userInfo = uri.UserInfo.Split(':', 2);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Username = Uri.UnescapeDataString(userInfo[0]),
            Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : "",
            Database = uri.AbsolutePath.TrimStart('/'),
            SslMode = SslMode.Prefer,
            TrustServerCertificate = true
        };
        return builder.ConnectionString;
    }
}
