using Microsoft.Data.Sqlite;
using System.Runtime.InteropServices;
using System.Text.Json;
using WinIcons.Core;

namespace WinIcons.Catalog;

internal sealed class Preferences
{
    public bool Light { get; set; }
    public bool WhiteInk { get; set; }
    public bool Wide { get; set; } = true;
    public int Size { get; set; } = 256;
    public string[] Favorites { get; set; } = [];
    public string[] Folders { get; set; } = [];
}

internal static class LocalData
{
    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinIcons");

    static LocalData() => SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());

    private static SqliteConnection Open()
    {
        Directory.CreateDirectory(Folder);
        var db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(Folder, "library.sqlite3"), DefaultTimeout = 5
        }.ToString());
        db.Open();
        return db;
    }

    private static SqliteCommand Command(SqliteConnection db, string sql, SqliteTransaction? tx = null)
    {
        var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        return cmd;
    }

    public static Preferences Initialize()
    {
        using var db = Open();
        using var schema = Command(db, """
            PRAGMA journal_mode=WAL;
            CREATE TABLE IF NOT EXISTS settings (id INTEGER PRIMARY KEY CHECK(id=1),
                light INTEGER, white_ink INTEGER, wide INTEGER, size INTEGER);
            CREATE TABLE IF NOT EXISTS favorites (key TEXT PRIMARY KEY);
            CREATE TABLE IF NOT EXISTS folders (path TEXT PRIMARY KEY);
            CREATE TABLE IF NOT EXISTS snapshot (id INTEGER PRIMARY KEY CHECK(id=1),
                files INTEGER, skipped INTEGER, last_error TEXT);
            CREATE TABLE IF NOT EXISTS marks (id INTEGER PRIMARY KEY, code TEXT, name TEXT,
                character TEXT, tags TEXT, resource_id INTEGER, resource_name TEXT, scalar INTEGER);
            CREATE TABLE IF NOT EXISTS sources (id INTEGER PRIMARY KEY, location TEXT, kind INTEGER,
                face TEXT, weight INTEGER, style INTEGER, stretch INTEGER, mark_ids BLOB NOT NULL);
            """);
        schema.ExecuteNonQuery();
        using var tx = db.BeginTransaction();
        using var cmd = Command(db, "SELECT light, white_ink, wide, size FROM settings", tx);
        Preferences? prefs = null;
        using (var row = cmd.ExecuteReader())
        {
            if (row.Read()) prefs = new()
            {
                Light = row.GetBoolean(0), WhiteInk = row.GetBoolean(1),
                Wide = row.GetBoolean(2), Size = row.GetInt32(3)
            };
        }
        if (prefs == null)
        {
            prefs = new();
            var legacy = Path.Combine(Folder, "settings.json");
            if (File.Exists(legacy))
            {
                try { prefs = JsonSerializer.Deserialize<Preferences>(File.ReadAllText(legacy)) ?? new(); }
                catch (JsonException) { /* Leave the original file intact. */ }
            }
            WriteSettings(db, tx, prefs);
            WriteStrings(db, tx, "INSERT OR IGNORE INTO favorites VALUES ($value)", prefs.Favorites ?? []);
            WriteStrings(db, tx, "INSERT OR IGNORE INTO folders VALUES ($value)", prefs.Folders ?? []);
        }
        else
        {
            prefs.Favorites = ReadStrings("SELECT key FROM favorites");
            prefs.Folders = ReadStrings("SELECT path FROM folders ORDER BY rowid");
        }
        tx.Commit();
        return prefs;

        string[] ReadStrings(string sql)
        {
            using var query = Command(db, sql, tx);
            using var rows = query.ExecuteReader();
            List<string> values = [];
            while (rows.Read()) values.Add(rows.GetString(0));
            return values.ToArray();
        }
    }

    public static void SetFavorite(string key, bool saved)
    {
        using var db = Open();
        using var cmd = Command(db, saved
            ? "INSERT OR IGNORE INTO favorites VALUES ($key)"
            : "DELETE FROM favorites WHERE key = $key");
        cmd.Parameters.AddWithValue("$key", key);
        cmd.ExecuteNonQuery();
    }

    public static void SaveFolders(string[] paths)
    {
        using var db = Open();
        using var tx = db.BeginTransaction();
        using var clear = Command(db, "DELETE FROM folders", tx);
        clear.ExecuteNonQuery();
        WriteStrings(db, tx, "INSERT OR IGNORE INTO folders VALUES ($value)", paths);
        tx.Commit();
    }

    public static void SaveSettings(Preferences prefs)
    {
        using var db = Open();
        using var tx = db.BeginTransaction();
        WriteSettings(db, tx, prefs);
        tx.Commit();
    }

    private static void WriteSettings(SqliteConnection db, SqliteTransaction tx, Preferences prefs)
    {
        using var cmd = Command(db, """
            INSERT OR REPLACE INTO settings VALUES (1,$light,$ink,$wide,$size);
            """, tx);
        cmd.Parameters.AddWithValue("$light", prefs.Light);
        cmd.Parameters.AddWithValue("$ink", prefs.WhiteInk);
        cmd.Parameters.AddWithValue("$wide", prefs.Wide);
        cmd.Parameters.AddWithValue("$size", prefs.Size);
        cmd.ExecuteNonQuery();
    }

    private static void WriteStrings(SqliteConnection db, SqliteTransaction tx, string sql, string[] values)
    {
        using var insert = Command(db, sql, tx);
        var parameter = insert.Parameters.Add("$value", SqliteType.Text);
        foreach (var value in values)
        {
            parameter.Value = value;
            insert.ExecuteNonQuery();
        }
    }

    public static Snapshot? LoadCatalog(CancellationToken token)
    {
        using var db = Open();
        using var tx = db.BeginTransaction(deferred: true);
        using var info = Command(db, "SELECT files, skipped, last_error FROM snapshot", tx);
        int files, skipped;
        string? error;
        using (var row = info.ExecuteReader())
        {
            if (!row.Read()) return null;
            files = row.GetInt32(0);
            skipped = row.GetInt32(1);
            error = row.IsDBNull(2) ? null : row.GetString(2);
        }
        List<Mark> marks = [];
        using var glyphs = Command(db, "SELECT * FROM marks ORDER BY id", tx);
        using (var row = glyphs.ExecuteReader())
        {
            while (row.Read())
            {
                token.ThrowIfCancellationRequested();
                if (row.GetInt32(0) != marks.Count) throw new InvalidDataException("Incomplete symbol table.");
                marks.Add(new(row.GetString(1), row.GetString(2), row.GetString(3), row.GetString(4),
                    row.IsDBNull(5) ? null : row.GetInt32(5), row.IsDBNull(6) ? null : row.GetString(6), row.GetInt32(7)));
            }
        }
        List<Group> groups = [];
        using var sources = Command(db, "SELECT * FROM sources ORDER BY id", tx);
        using (var row = sources.ExecuteReader())
        {
            while (row.Read())
            {
                token.ThrowIfCancellationRequested();
                var source = new Source(row.GetString(1), (Kind)row.GetInt32(2), row.GetString(3),
                    (ushort)row.GetInt32(4), row.GetInt32(5), row.GetInt32(6));
                var ids = MemoryMarshal.Cast<byte, int>(((byte[])row[7]).AsSpan());
                var items = new Mark[ids.Length];
                for (int i = 0; i < ids.Length; ++i) items[i] = marks[ids[i]];
                groups.Add(new(source, items));
            }
        }
        tx.Commit();
        return new(groups.ToArray(), files, skipped, error, true);
    }

    public static void ReplaceCatalog(Snapshot data, CancellationToken token)
    {
        using var db = Open();
        using var tx = db.BeginTransaction();
        using var clear = Command(db, "DELETE FROM sources; DELETE FROM marks; DELETE FROM snapshot;", tx);
        clear.ExecuteNonQuery();
        using var mark = Command(db, "INSERT INTO marks VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7)", tx);
        using var source = Command(db, "INSERT INTO sources VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7)", tx);
        Dictionary<Mark, int> ids = [];
        foreach (var group in data.Groups)
        {
            token.ThrowIfCancellationRequested();
            // A compact ordered list of 32-bit IDs per face preserves binary search
            // and shares repeated Unicode metadata across installed fonts.
            var membership = new int[group.Items.Length];
            for (int i = 0; i < membership.Length; ++i)
            {
                var m = group.Items[i];
                if (!ids.TryGetValue(m, out int id))
                {
                    id = ids.Count;
                    ids.Add(m, id);
                    Insert(mark, id, m.Code, m.Name, m.Character, m.Tags, m.ResourceId, m.ResourceName, m.Scalar);
                }
                membership[i] = id;
            }
            var s = group.Source;
            Insert(source, null, s.Location, (int)s.Kind, s.Face, (int)s.Weight, s.Style, s.Stretch,
                MemoryMarshal.AsBytes(membership.AsSpan()).ToArray());
        }
        using var info = Command(db, "INSERT INTO snapshot VALUES (1,$p0,$p1,$p2)", tx);
        Insert(info, data.Checked, data.Skipped, data.LastError);
        token.ThrowIfCancellationRequested();
        tx.Commit();

        static void Insert(SqliteCommand command, params object?[] values)
        {
            if (command.Parameters.Count == 0)
            {
                for (int i = 0; i < values.Length; i++)
                    command.Parameters.AddWithValue("$p" + i, values[i] ?? DBNull.Value);
            }
            else
                for (int i = 0; i < values.Length; i++)
                    command.Parameters[i].Value = values[i] ?? DBNull.Value;
            command.ExecuteNonQuery();
        }
    }
}
