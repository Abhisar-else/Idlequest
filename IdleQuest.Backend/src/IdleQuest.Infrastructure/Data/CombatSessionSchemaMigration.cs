using IdleQuest.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace IdleQuest.Infrastructure.Data;

/// <summary>
/// Adds optional dungeon-wave state to existing combat-session tables.
/// Existing player and session data stays intact.
/// </summary>
internal static class CombatSessionSchemaMigration
{
    public static async Task ApplyAsync(IdleQuestDbContext db, CancellationToken ct)
    {
        if (!db.Database.IsSqlite())
            throw new InvalidOperationException("The combat-session schema migration currently supports SQLite only.");

        var entity = db.Model.FindEntityType(typeof(CombatSession))
            ?? throw new InvalidOperationException("The combat-session mapping is missing.");
        var table = entity.GetTableName()
            ?? throw new InvalidOperationException("The combat-session table mapping is missing.");
        var store = StoreObjectIdentifier.Table(table, entity.GetSchema());

        var connection = db.Database.GetDbConnection();
        var wasClosed = connection.State == System.Data.ConnectionState.Closed;
        if (wasClosed) await connection.OpenAsync(ct);
        try
        {
            await AddColumnIfMissing(connection, table,
                entity.FindProperty(nameof(CombatSession.DungeonId))!.GetColumnName(store)!, "TEXT NULL", ct);
            await AddColumnIfMissing(connection, table,
                entity.FindProperty(nameof(CombatSession.WaveNumber))!.GetColumnName(store)!, "INTEGER NOT NULL DEFAULT 0", ct);
            await AddColumnIfMissing(connection, table,
                entity.FindProperty(nameof(CombatSession.WaveCount))!.GetColumnName(store)!, "INTEGER NOT NULL DEFAULT 0", ct);
            await AddColumnIfMissing(connection, table,
                entity.FindProperty(nameof(CombatSession.IsBoss))!.GetColumnName(store)!, "INTEGER NOT NULL DEFAULT 0", ct);
        }
        finally
        {
            if (wasClosed) await connection.CloseAsync();
        }
    }

    private static async Task AddColumnIfMissing(
        System.Data.Common.DbConnection connection,
        string table,
        string column,
        string definition,
        CancellationToken ct)
    {
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = $"PRAGMA table_info({Quote(table)})";
            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct)) columns.Add(reader.GetString(1));
        }

        if (columns.Contains(column)) return;
        await using var alter = connection.CreateCommand();
        alter.CommandText = $"ALTER TABLE {Quote(table)} ADD COLUMN {Quote(column)} {definition}";
        await alter.ExecuteNonQueryAsync(ct);
    }

    private static string Quote(string identifier) =>
        $"\"{identifier.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
}
