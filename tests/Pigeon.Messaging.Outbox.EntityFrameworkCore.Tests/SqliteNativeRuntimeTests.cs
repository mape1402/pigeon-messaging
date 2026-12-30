using Microsoft.Data.Sqlite;

namespace Pigeon.Messaging.Outbox.EntityFrameworkCore.Tests;

/// <summary>
/// Verifies that SQLite-backed verification uses a native engine containing the required security fix.
/// </summary>
public class SqliteNativeRuntimeTests
{
    /// <summary>
    /// Loads the actual native provider and checks the minimum version fixing CVE-2025-6965.
    /// </summary>
    [Fact]
    public async Task NativeRuntime_ContainsTheRequiredSecurityFix()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT sqlite_version();";

        var version = Version.Parse(Assert.IsType<string>(await command.ExecuteScalarAsync()));

        Assert.True(version >= new Version(3, 50, 2), $"The loaded SQLite engine {version} predates the required security fix.");
    }
}
