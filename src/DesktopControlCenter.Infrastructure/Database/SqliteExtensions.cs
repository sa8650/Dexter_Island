using System.Globalization;
using Microsoft.Data.Sqlite;

namespace DesktopControlCenter.Infrastructure.Database;

/// <summary>Small helpers that keep SQLite mapping consistent across repositories.</summary>
internal static class SqliteExtensions
{
    /// <summary>Stores a <see cref="DateTimeOffset"/> as a round-trippable ISO-8601 UTC string.</summary>
    internal static string ToDb(this DateTimeOffset value) =>
        value.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

    /// <summary>Stores a nullable <see cref="DateTimeOffset"/>.</summary>
    internal static object ToDb(this DateTimeOffset? value) =>
        value is null ? DBNull.Value : value.Value.ToDb();

    /// <summary>Reads a UTC timestamp written by <see cref="ToDb(DateTimeOffset)"/>.</summary>
    internal static DateTimeOffset GetDateTimeOffset(this SqliteDataReader reader, int ordinal) =>
        DateTimeOffset.Parse(
            reader.GetString(ordinal),
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind);

    /// <summary>Reads a nullable UTC timestamp.</summary>
    internal static DateTimeOffset? GetNullableDateTimeOffset(this SqliteDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetDateTimeOffset(ordinal);

    /// <summary>Adds a parameter with a value, mapping null to <see cref="DBNull"/>.</summary>
    internal static SqliteCommand With(this SqliteCommand command, string name, object? value)
    {
        command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return command;
    }
}
