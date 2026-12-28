using Microsoft.Data.Sqlite;

namespace CommerceLab.Infrastructure.Persistence;

public static class SqliteDatabasePath
{
    /// <summary>
    /// Places a relative database file under the user's local application data, so that every host of the solution
    /// opens the same file no matter which folder it was started from.
    /// </summary>
    public static string Resolve(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("The connection string 'CommerceLab' is missing.");
        }

        var builder = new SqliteConnectionStringBuilder(connectionString);
        bool isFile = builder.Mode != SqliteOpenMode.Memory && builder.DataSource != ":memory:";
        if (isFile && !Path.IsPathRooted(builder.DataSource))
        {
            string folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create),
                "CommerceLab");
            Directory.CreateDirectory(folder);
            builder.DataSource = Path.Combine(folder, builder.DataSource);
        }

        return builder.ConnectionString;
    }
}
