using IdleQuest.Domain.Aggregates;
using IdleQuest.Domain.Supporting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace IdleQuest.Infrastructure.Data;

/// <summary>
/// Adds stack metadata to existing SQLite databases without rebuilding or deleting
/// any player-owned inventory rows.
/// </summary>
internal static class InventorySchemaMigration
{
    public static async Task ApplyAsync(IdleQuestDbContext db, CancellationToken ct)
    {
        if (!db.Database.IsSqlite())
            throw new InvalidOperationException("The inventory schema migration currently supports SQLite only.");

        var inventory = db.Model.GetEntityTypes().Single(entity => entity.ClrType == typeof(InventoryEntry));
        var inventoryTable = inventory.GetTableName()
            ?? throw new InvalidOperationException("The inventory table mapping is missing.");
        var inventoryStore = StoreObjectIdentifier.Table(inventoryTable, inventory.GetSchema());
        var quantityColumn = inventory.FindProperty(nameof(InventoryEntry.Quantity))!.GetColumnName(inventoryStore)!;
        var typeColumn = inventory.FindProperty(nameof(InventoryEntry.ItemTypeId))!.GetColumnName(inventoryStore)!;

        var player = db.Model.FindEntityType(typeof(Player))!;
        var playerTable = player.GetTableName()!;
        var playerStore = StoreObjectIdentifier.Table(playerTable, player.GetSchema());
        var revisionColumn = player.FindProperty(nameof(Player.Revision))!.GetColumnName(playerStore)!;

        var connection = db.Database.GetDbConnection();
        var wasClosed = connection.State == System.Data.ConnectionState.Closed;
        if (wasClosed) await connection.OpenAsync(ct);
        try
        {
            await AddColumnIfMissing(connection, inventoryTable, quantityColumn, "INTEGER NOT NULL DEFAULT 1", ct);
            await AddColumnIfMissing(connection, inventoryTable, typeColumn, "TEXT NOT NULL DEFAULT ''", ct);
            await AddColumnIfMissing(connection, playerTable, revisionColumn, "INTEGER NOT NULL DEFAULT 0", ct);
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

    private static string Quote(string identifier) => $"\"{identifier.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
}
