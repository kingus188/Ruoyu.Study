using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Xml.Linq;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.AddConsole();

var port = builder.Configuration.GetValue<int>("Port", 5544);
var dataRoot = builder.Configuration["DataRoot"] ?? "data/db";

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenAnyIP(port);
});

var app = builder.Build();
var storage = new DbStorage(dataRoot, app.Logger);

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapGet("/", (HttpContext ctx) =>
{
    var response = new
    {
        server = "MockDbServer",
        version = "1.0.0",
        databases = storage.ListDatabases()
    };
    ctx.Response.ContentType = "application/json";
    return ctx.Response.WriteAsync(JsonSerializer.Serialize(response));
});

app.MapGet("/databases", () => Results.Ok(storage.ListDatabases()));

app.MapGet("/databases/{db}/tables", (string db) =>
{
    var tables = storage.ListTables(db);
    if (tables == null) return Results.NotFound(new { error = $"Database '{db}' not found" });
    return Results.Ok(tables);
});

app.MapPost("/databases/{db}/reset", (string db) =>
{
    if (!storage.DatabaseExists(db)) return Results.NotFound();
    storage.ResetDatabase(db);
    return Results.Ok(new { message = $"Database '{db}' reset" });
});

app.MapPost("/reset-all", () =>
{
    storage.ResetAll();
    return Results.Ok(new { message = "All databases reset" });
});

app.MapPost("/databases/{db}/seed", async (string db, HttpRequest request) =>
{
    if (!storage.DatabaseExists(db)) return Results.NotFound();
    using var reader = new StreamReader(request.Body);
    var json = await reader.ReadToEndAsync();
    storage.SeedFromJson(db, json);
    return Results.Ok(new { message = $"Database '{db}' seeded" });
});

app.MapPost("/databases/{db}/exec", async (string db, HttpRequest request) =>
{
    if (!storage.DatabaseExists(db)) return Results.NotFound();
    using var reader = new StreamReader(request.Body);
    var body = await reader.ReadToEndAsync();
    var req = JsonSerializer.Deserialize<ExecRequest>(body, new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true
    });
    if (req == null || string.IsNullOrWhiteSpace(req.Sql))
    {
        return Results.BadRequest(new { error = "Missing 'sql' field" });
    }
    var result = storage.Execute(db, req.Sql);
    return Results.Ok(result);
});

app.MapPost("/databases/{db}/batch-exec", async (string db, HttpRequest request) =>
{
    if (!storage.DatabaseExists(db)) return Results.NotFound();
    using var reader = new StreamReader(request.Body);
    var body = await reader.ReadToEndAsync();
    var req = JsonSerializer.Deserialize<BatchExecRequest>(body, new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true
    });
    if (req == null || req.Statements == null)
    {
        return Results.BadRequest(new { error = "Missing 'statements' field" });
    }
    var results = new List<ExecResult>();
    foreach (var sql in req.Statements)
    {
        results.Add(storage.Execute(db, sql));
    }
    return Results.Ok(new { results });
});

app.MapGet("/databases/{db}/dump", (string db) =>
{
    var data = storage.DumpDatabase(db);
    if (data == null) return Results.NotFound();
    return Results.Ok(data);
});

app.MapMethods("/{db}", new[] { "PUT" }, (string db) =>
{
    storage.CreateDatabase(db);
    return Results.Ok(new { message = $"Database '{db}' created" });
});

app.MapMethods("/{db}", new[] { "HEAD" }, (string db) =>
{
    return storage.DatabaseExists(db) ? Results.Ok() : Results.NotFound();
});

app.MapMethods("/{db}", new[] { "DELETE" }, (string db) =>
{
    if (!storage.DatabaseExists(db)) return Results.NotFound();
    storage.DeleteDatabase(db);
    return Results.NoContent();
});

app.MapGet("/{db}", (string db) =>
{
    if (!storage.DatabaseExists(db)) return Results.NotFound();
    var response = new
    {
        database = db,
        tables = storage.ListTables(db),
        totalRows = storage.CountRows(db)
    };
    return Results.Ok(response);
});

app.MapGet("/{db}/__exec", (string db, string sql) =>
{
    if (!storage.DatabaseExists(db)) return Results.NotFound();
    if (string.IsNullOrWhiteSpace(sql)) return Results.BadRequest(new { error = "Missing 'sql' query parameter" });
    return Results.Ok(storage.Execute(db, sql));
});

app.MapGet("/{db}/{table}", (string db, string table, HttpContext ctx) =>
{
    if (!storage.DatabaseExists(db)) return Results.NotFound();
    var query = QueryParser.Parse(ctx.Request.Query);
    var rows = storage.Query(db, table, query);
    return Results.Ok(new
    {
        database = db,
        table,
        count = rows.Count,
        items = rows
    });
});

app.MapGet("/{db}/{table}/{**id}", (string db, string table, string id) =>
{
    if (!storage.DatabaseExists(db)) return Results.NotFound();
    var row = storage.GetById(db, table, id);
    if (row == null) return Results.NotFound();
    return Results.Ok(row);
});

app.MapPost("/{db}/{table}", async (string db, string table, HttpRequest request) =>
{
    if (!storage.DatabaseExists(db)) return Results.NotFound();
    using var reader = new StreamReader(request.Body);
    var body = await reader.ReadToEndAsync();
    var item = JsonSerializer.Deserialize<JsonElement>(body);
    var stored = storage.Insert(db, table, item);
    return Results.Ok(stored);
});

app.MapPut("/{db}/{table}/{**id}", async (string db, string table, string id, HttpRequest request) =>
{
    if (!storage.DatabaseExists(db)) return Results.NotFound();
    using var reader = new StreamReader(request.Body);
    var body = await reader.ReadToEndAsync();
    var item = JsonSerializer.Deserialize<JsonElement>(body);
    var stored = storage.Update(db, table, id, item);
    if (stored == null) return Results.NotFound();
    return Results.Ok(stored);
});

app.MapDelete("/{db}/{table}/{**id}", (string db, string table, string id) =>
{
    if (!storage.DatabaseExists(db)) return Results.NotFound();
    var deleted = storage.Delete(db, table, id);
    if (!deleted) return Results.NotFound();
    return Results.NoContent();
});

app.MapDelete("/{db}/{table}", (string db, string table) =>
{
    if (!storage.DatabaseExists(db)) return Results.NotFound();
    var count = storage.DeleteAll(db, table);
    return Results.Ok(new { deleted = count });
});

app.Lifetime.ApplicationStarted.Register(() =>
{
    var logger = app.Services.GetRequiredService<ILogger<Program>>();
    logger.LogInformation("MockDbServer started on http://0.0.0.0:{Port}", port);
    logger.LogInformation("Data root: {Root}", Path.GetFullPath(dataRoot));

    storage.CreateDatabase("ruoyu_study_student");
    storage.CreateDatabase("ruoyu_study_mistake");
    storage.CreateDatabase("ruoyu_study_admin");
    storage.EnsureDefaultTables("ruoyu_study_student");
    storage.EnsureDefaultTables("ruoyu_study_mistake");

    logger.LogInformation("Default databases and tables ready");
});

app.Run();

public class ExecRequest
{
    public string Sql { get; set; } = string.Empty;
}

public class BatchExecRequest
{
    public List<string> Statements { get; set; } = new();
}

public class ExecResult
{
    public bool Success { get; set; } = true;
    public string Operation { get; set; } = string.Empty;
    public int AffectedRows { get; set; }
    public List<Dictionary<string, object?>> Rows { get; set; } = new();
    public string? Error { get; set; }

    public static ExecResult ErrorResult(string op, string message) => new()
    {
        Success = false,
        Operation = op,
        Error = message
    };
}

public class QuerySpec
{
    public Dictionary<string, string> EqualityFilters { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> OrderBy { get; } = new();
    public int? Limit { get; set; }
    public int? Offset { get; set; }
    public string? LikeField { get; set; }
    public string? LikePattern { get; set; }
}

public static class QueryParser
{
    public static QuerySpec Parse(IQueryCollection qs)
    {
        var spec = new QuerySpec();
        foreach (var key in qs.Keys)
        {
            if (string.IsNullOrEmpty(key)) continue;
            var value = qs[key].ToString();
            if (string.IsNullOrEmpty(value)) continue;
            if (key.Equals("limit", StringComparison.OrdinalIgnoreCase) && int.TryParse(value, out var lim))
                spec.Limit = lim;
            else if (key.Equals("offset", StringComparison.OrdinalIgnoreCase) && int.TryParse(value, out var off))
                spec.Offset = off;
            else if (key.Equals("orderBy", StringComparison.OrdinalIgnoreCase))
                spec.OrderBy.AddRange(value.Split(',', StringSplitOptions.RemoveEmptyEntries));
            else if (key.StartsWith("like_", StringComparison.OrdinalIgnoreCase))
            {
                spec.LikeField = key[5..];
                spec.LikePattern = value;
            }
            else
                spec.EqualityFilters[key] = value;
        }
        return spec;
    }
}

public class DbTable
{
    public string Name { get; set; } = string.Empty;
    public List<Dictionary<string, JsonElement>> Rows { get; set; } = new();
    public readonly object Lock = new();
}

public class DbInstance
{
    public string Name { get; set; } = string.Empty;
    public ConcurrentDictionary<string, DbTable> Tables { get; } = new(StringComparer.OrdinalIgnoreCase);
}

public class DbStorage
{
    private readonly ConcurrentDictionary<string, DbInstance> _databases = new(StringComparer.OrdinalIgnoreCase);
    private readonly string _dataRoot;
    private readonly ILogger _logger;
    private readonly string[] _defaultStudentTables = {
        "student_profile", "check_in", "check_in_item",
        "student_user_mapping", "student_open_subjects",
        "image_upload_record", "image_fingerprint"
    };
    private readonly string[] _defaultMistakeTables = {
        "mistake_item", "mistake_practice", "process_log"
    };

    public DbStorage(string dataRoot, ILogger logger)
    {
        _dataRoot = Path.GetFullPath(dataRoot);
        Directory.CreateDirectory(_dataRoot);
        _logger = logger;
        _logger.LogInformation("MockDbServer data root: {Root}", _dataRoot);
    }

    public List<string> ListDatabases() => _databases.Keys.ToList();

    public bool DatabaseExists(string db) => _databases.ContainsKey(db);

    public void CreateDatabase(string db)
    {
        var inst = _databases.GetOrAdd(db, name => new DbInstance { Name = name });
        Directory.CreateDirectory(Path.Combine(_dataRoot, db));
        _logger.LogInformation("Database created: {Db}", db);
    }

    public void DeleteDatabase(string db)
    {
        _databases.TryRemove(db, out _);
        var dir = Path.Combine(_dataRoot, db);
        if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        _logger.LogInformation("Database deleted: {Db}", db);
    }

    public void ResetDatabase(string db)
    {
        if (!_databases.TryGetValue(db, out var inst)) return;
        foreach (var t in inst.Tables.Values)
        {
            lock (t.Lock) t.Rows.Clear();
        }
        _logger.LogInformation("Database reset: {Db}", db);
    }

    public void ResetAll()
    {
        foreach (var db in _databases.Keys.ToList()) ResetDatabase(db);
    }

    public void EnsureDefaultTables(string db)
    {
        var tables = db.Contains("mistake", StringComparison.OrdinalIgnoreCase)
            ? _defaultMistakeTables
            : _defaultStudentTables;
        if (db.Contains("admin", StringComparison.OrdinalIgnoreCase))
            tables = new[] { "oss_audit_log" };
        var inst = _databases[db];
        foreach (var t in tables)
        {
            inst.Tables.GetOrAdd(t, _ => new DbTable { Name = t });
        }
    }

    public List<string> ListTables(string db)
    {
        if (!_databases.TryGetValue(db, out var inst)) return null!;
        return inst.Tables.Keys.OrderBy(k => k).ToList();
    }

    public int CountRows(string db)
    {
        if (!_databases.TryGetValue(db, out var inst)) return 0;
        return inst.Tables.Values.Sum(t => t.Rows.Count);
    }

    public void SeedFromJson(string db, string json)
    {
        if (!_databases.TryGetValue(db, out var inst))
        {
            CreateDatabase(db);
            inst = _databases[db];
        }
        var data = JsonSerializer.Deserialize<Dictionary<string, List<Dictionary<string, JsonElement>>>>(json);
        if (data == null) return;
        foreach (var (tableName, rows) in data)
        {
            var t = inst.Tables.GetOrAdd(tableName, _ => new DbTable { Name = tableName });
            lock (t.Lock) t.Rows.AddRange(rows);
        }
    }

    public Dictionary<string, List<Dictionary<string, object?>>>? DumpDatabase(string db)
    {
        if (!_databases.TryGetValue(db, out var inst)) return null;
        var dump = new Dictionary<string, List<Dictionary<string, object?>>>();
        foreach (var (name, table) in inst.Tables)
        {
            lock (table.Lock)
            {
                dump[name] = table.Rows
                    .Select(r => r.ToDictionary(kv => kv.Key, kv => JsonElementToObject(kv.Value)))
                    .ToList();
            }
        }
        return dump;
    }

    private static object? JsonElementToObject(JsonElement el)
    {
        return el.ValueKind switch
        {
            JsonValueKind.String => el.GetString(),
            JsonValueKind.Number => el.TryGetInt64(out var l) ? (object)l : el.GetDouble(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Null => null,
            _ => el.GetRawText()
        };
    }

    public List<Dictionary<string, object?>> Query(string db, string table, QuerySpec spec)
    {
        if (!_databases.TryGetValue(db, out var inst)) return new();
        if (!inst.Tables.TryGetValue(table, out var t)) return new();
        lock (t.Lock)
        {
            IEnumerable<Dictionary<string, JsonElement>> q = t.Rows;

            foreach (var (k, v) in spec.EqualityFilters)
            {
                q = q.Where(r => r.TryGetValue(k, out var rv) && MatchValue(rv, v));
            }

            if (!string.IsNullOrEmpty(spec.LikeField) && !string.IsNullOrEmpty(spec.LikePattern))
            {
                var pattern = spec.LikePattern.Replace("%", ".*");
                q = q.Where(r => r.TryGetValue(spec.LikeField, out var rv)
                    && rv.ValueKind == JsonValueKind.String
                    && System.Text.RegularExpressions.Regex.IsMatch(rv.GetString() ?? "", pattern));
            }

            if (spec.OrderBy.Count > 0)
            {
                IOrderedEnumerable<Dictionary<string, JsonElement>>? ordered = null;
                foreach (var ob in spec.OrderBy)
                {
                    var desc = ob.EndsWith(" desc", StringComparison.OrdinalIgnoreCase);
                    var field = desc ? ob[..^5].Trim() : ob.Trim();
                    if (desc) field = field.Replace(" desc", "", StringComparison.OrdinalIgnoreCase).Trim();
                    var keySelector = (Func<Dictionary<string, JsonElement>, object?>)(r =>
                        r.TryGetValue(field, out var v) ? JsonElementToObject(v) : null);
                    if (ordered == null)
                    {
                        ordered = desc
                            ? q.OrderByDescending(keySelector)
                            : q.OrderBy(keySelector);
                    }
                    else
                    {
                        ordered = desc
                            ? ordered.ThenByDescending(keySelector)
                            : ordered.ThenBy(keySelector);
                    }
                }
                if (ordered != null) q = ordered;
            }

            if (spec.Offset.HasValue) q = q.Skip(spec.Offset.Value);
            if (spec.Limit.HasValue) q = q.Take(spec.Limit.Value);

            return q.Select(r => r.ToDictionary(kv => kv.Key, kv => JsonElementToObject(kv.Value))).ToList();
        }
    }

    private static bool MatchValue(JsonElement el, string v)
    {
        return el.ValueKind switch
        {
            JsonValueKind.String => string.Equals(el.GetString(), v, StringComparison.OrdinalIgnoreCase),
            JsonValueKind.Number => long.TryParse(v, out var lv) ? el.TryGetInt64(out var ev) && ev == lv
                                    : double.TryParse(v, out var dv) && el.TryGetDouble(out var dvv) && Math.Abs(dvv - dv) < 1e-9,
            JsonValueKind.True => v.Equals("true", StringComparison.OrdinalIgnoreCase),
            JsonValueKind.False => v.Equals("false", StringComparison.OrdinalIgnoreCase),
            JsonValueKind.Null => v.Equals("null", StringComparison.OrdinalIgnoreCase),
            _ => false
        };
    }

    public Dictionary<string, object?>? GetById(string db, string table, string id)
    {
        if (!_databases.TryGetValue(db, out var inst)) return null;
        if (!inst.Tables.TryGetValue(table, out var t)) return null;
        lock (t.Lock)
        {
            var row = t.Rows.FirstOrDefault(r =>
                r.TryGetValue("id", out var idv) && idv.ValueKind == JsonValueKind.String
                && string.Equals(idv.GetString(), id, StringComparison.OrdinalIgnoreCase));
            if (row == null) return null;
            return row.ToDictionary(kv => kv.Key, kv => JsonElementToObject(kv.Value));
        }
    }

    public Dictionary<string, object?> Insert(string db, string table, JsonElement item)
    {
        var inst = _databases[db];
        var t = inst.Tables.GetOrAdd(table, _ => new DbTable { Name = table });
        var dict = new Dictionary<string, JsonElement>();
        if (item.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in item.EnumerateObject())
            {
                dict[prop.Name] = prop.Value.Clone();
            }
        }
        lock (t.Lock) t.Rows.Add(dict);
        return dict.ToDictionary(kv => kv.Key, kv => JsonElementToObject(kv.Value));
    }

    public Dictionary<string, object?>? Update(string db, string table, string id, JsonElement item)
    {
        var inst = _databases[db];
        if (!inst.Tables.TryGetValue(table, out var t)) return null;
        lock (t.Lock)
        {
            var idx = t.Rows.FindIndex(r =>
                r.TryGetValue("id", out var idv) && idv.ValueKind == JsonValueKind.String
                && string.Equals(idv.GetString(), id, StringComparison.OrdinalIgnoreCase));
            if (idx < 0) return null;
            var existing = t.Rows[idx];
            if (item.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in item.EnumerateObject())
                {
                    existing[prop.Name] = prop.Value.Clone();
                }
            }
            return existing.ToDictionary(kv => kv.Key, kv => JsonElementToObject(kv.Value));
        }
    }

    public bool Delete(string db, string table, string id)
    {
        var inst = _databases[db];
        if (!inst.Tables.TryGetValue(table, out var t)) return false;
        lock (t.Lock)
        {
            return t.Rows.RemoveAll(r =>
                r.TryGetValue("id", out var idv) && idv.ValueKind == JsonValueKind.String
                && string.Equals(idv.GetString(), id, StringComparison.OrdinalIgnoreCase)) > 0;
        }
    }

    public int DeleteAll(string db, string table)
    {
        var inst = _databases[db];
        if (!inst.Tables.TryGetValue(table, out var t)) return 0;
        lock (t.Lock)
        {
            var n = t.Rows.Count;
            t.Rows.Clear();
            return n;
        }
    }

    public ExecResult Execute(string db, string sql)
    {
        if (!_databases.TryGetValue(db, out var inst))
        {
            return ExecResult.ErrorResult("unknown", $"Database '{db}' not found");
        }
        var trimmed = sql.Trim().TrimEnd(';').Trim();
        var upper = trimmed.ToUpperInvariant();

        if (upper.StartsWith("SELECT"))
        {
            return ExecuteSelect(inst, trimmed);
        }
        if (upper.StartsWith("INSERT"))
        {
            return ExecuteInsert(inst, trimmed);
        }
        if (upper.StartsWith("UPDATE"))
        {
            return ExecuteUpdate(inst, trimmed);
        }
        if (upper.StartsWith("DELETE"))
        {
            return ExecuteDelete(inst, trimmed);
        }
        if (upper.StartsWith("CREATE") || upper.StartsWith("ALTER") || upper.StartsWith("DROP"))
        {
            return new ExecResult { Success = true, Operation = "ddl", AffectedRows = 0 };
        }
        return ExecResult.ErrorResult("unknown", $"Unsupported SQL: {trimmed.Substring(0, Math.Min(50, trimmed.Length))}...");
    }

    private ExecResult ExecuteSelect(DbInstance inst, string sql)
    {
        try
        {
            var (tableName, filters, orderBy, limit) = ParseSelect(sql);
            if (string.IsNullOrEmpty(tableName))
            {
                return ExecResult.ErrorResult("select", "Could not parse table name");
            }
            if (!inst.Tables.TryGetValue(tableName, out var t))
            {
                return new ExecResult
                {
                    Success = true,
                    Operation = "select",
                    Rows = new()
                };
            }
            var selectClause = ExtractSelectClause(sql);
            IEnumerable<Dictionary<string, JsonElement>> filteredQ = t.Rows;
            foreach (var (k, v) in filters)
            {
                filteredQ = filteredQ.Where(r => r.TryGetValue(k, out var rv) && MatchValue(rv, v));
            }
            if (selectClause.Contains("COUNT(*)", StringComparison.OrdinalIgnoreCase) ||
                (selectClause.Contains("count(") && selectClause.Contains("*)")))
            {
                return new ExecResult
                {
                    Success = true,
                    Operation = "select",
                    Rows = new List<Dictionary<string, object?>>
                    {
                        new() { { "count", filteredQ.Count() } }
                    }
                };
            }
            var q = filteredQ;
            if (limit.HasValue) q = q.Take(limit.Value);
            return new ExecResult
            {
                Success = true,
                Operation = "select",
                Rows = q.Select(r => r.ToDictionary(kv => kv.Key, kv => JsonElementToObject(kv.Value))).ToList()
            };
        }
        catch (Exception ex)
        {
            return ExecResult.ErrorResult("select", ex.Message);
        }
    }

    private static string ExtractSelectClause(string sql)
    {
        var fromIdx = sql.IndexOf(" FROM ", StringComparison.OrdinalIgnoreCase);
        if (fromIdx < 0) fromIdx = sql.IndexOf("\nFROM ", StringComparison.OrdinalIgnoreCase);
        if (fromIdx < 0) return string.Empty;
        return sql[..fromIdx];
    }

    private ExecResult ExecuteInsert(DbInstance inst, string sql)
    {
        try
        {
            var (tableName, fields) = ParseInsert(sql);
            if (string.IsNullOrEmpty(tableName))
                return ExecResult.ErrorResult("insert", "Could not parse table name");
            var t = inst.Tables.GetOrAdd(tableName, _ => new DbTable { Name = tableName });
            var row = new Dictionary<string, JsonElement>();
            foreach (var (k, v) in fields)
            {
                row[k] = ToJsonElement(v);
            }
            lock (t.Lock) t.Rows.Add(row);
            return new ExecResult
            {
                Success = true,
                Operation = "insert",
                AffectedRows = 1
            };
        }
        catch (Exception ex)
        {
            return ExecResult.ErrorResult("insert", ex.Message);
        }
    }

    private ExecResult ExecuteUpdate(DbInstance inst, string sql)
    {
        try
        {
            var (tableName, assignments, filters) = ParseUpdate(sql);
            if (string.IsNullOrEmpty(tableName))
                return ExecResult.ErrorResult("update", "Could not parse table name");
            if (!inst.Tables.TryGetValue(tableName, out var t))
                return new ExecResult { Success = true, Operation = "update", AffectedRows = 0 };
            int affected = 0;
            lock (t.Lock)
            {
                foreach (var row in t.Rows)
                {
                    bool match = filters.All(f =>
                        row.TryGetValue(f.Key, out var rv) && MatchValue(rv, f.Value));
                    if (match)
                    {
                        foreach (var (k, v) in assignments) row[k] = ToJsonElement(v);
                        affected++;
                    }
                }
            }
            return new ExecResult { Success = true, Operation = "update", AffectedRows = affected };
        }
        catch (Exception ex)
        {
            return ExecResult.ErrorResult("update", ex.Message);
        }
    }

    private ExecResult ExecuteDelete(DbInstance inst, string sql)
    {
        try
        {
            var (tableName, filters) = ParseDelete(sql);
            if (string.IsNullOrEmpty(tableName))
                return ExecResult.ErrorResult("delete", "Could not parse table name");
            if (!inst.Tables.TryGetValue(tableName, out var t))
                return new ExecResult { Success = true, Operation = "delete", AffectedRows = 0 };
            int removed = 0;
            lock (t.Lock)
            {
                removed = t.Rows.RemoveAll(r =>
                {
                    if (!filters.Any()) return true;
                    return filters.All(f =>
                        r.TryGetValue(f.Key, out var rv) && MatchValue(rv, f.Value));
                });
            }
            return new ExecResult { Success = true, Operation = "delete", AffectedRows = removed };
        }
        catch (Exception ex)
        {
            return ExecResult.ErrorResult("delete", ex.Message);
        }
    }

    private static JsonElement ToJsonElement(string raw)
    {
        try
        {
            using var doc = JsonDocument.Parse(raw);
            return doc.RootElement.Clone();
        }
        catch
        {
            return JsonDocument.Parse($"\"{raw.Replace("\"", "\\\"")}\"").RootElement.Clone();
        }
    }

    private static string NormalizeLiteral(string literal)
    {
        var s = literal.Trim();
        if (s.Length >= 2 && s[0] == '\'' && s[^1] == '\'') return s[1..^1];
        return s;
    }

    private static (string table, Dictionary<string, string> filters, List<string> orderBy, int? limit) ParseSelect(string sql)
    {
        var filters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var orderBy = new List<string>();
        int? limit = null;
        var noParen = sql;
        var fromIdx = noParen.IndexOf(" FROM ", StringComparison.OrdinalIgnoreCase);
        if (fromIdx < 0) fromIdx = noParen.IndexOf("\nFROM ", StringComparison.OrdinalIgnoreCase);
        if (fromIdx < 0) return (string.Empty, filters, orderBy, null);
        var after = noParen[(fromIdx + 6)..].Trim();
        var parts = after.Split(new[] { " WHERE ", " ORDER BY ", " LIMIT " }, StringSplitOptions.RemoveEmptyEntries);
        var tableName = parts[0].Trim();
        if (parts.Length > 1)
        {
            var where = parts[1].Trim();
            foreach (var f in where.Split(" AND ", StringSplitOptions.RemoveEmptyEntries))
            {
                var eq = f.IndexOf('=');
                if (eq < 0) continue;
                var k = f[..eq].Trim();
                var v = NormalizeLiteral(f[(eq + 1)..].Trim());
                filters[k] = v;
            }
        }
        if (parts.Length > 2)
        {
            orderBy.AddRange(parts[2].Split(',', StringSplitOptions.RemoveEmptyEntries));
        }
        if (parts.Length > 3 && int.TryParse(parts[3].Trim(), out var l)) limit = l;
        return (tableName, filters, orderBy, limit);
    }

    private static (string table, Dictionary<string, string> fields) ParseInsert(string sql)
    {
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var m = System.Text.RegularExpressions.Regex.Match(sql, @"INSERT\s+INTO\s+(\w+)\s*\(([^)]+)\)\s*VALUES\s*\((.+)\)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (!m.Success) return (string.Empty, fields);
        var tableName = m.Groups[1].Value;
        var colList = m.Groups[2].Value.Split(',').Select(s => s.Trim()).ToList();
        var valList = SplitSqlValues(m.Groups[3].Value);
        for (int i = 0; i < colList.Count && i < valList.Count; i++)
        {
            fields[colList[i]] = NormalizeLiteral(valList[i]);
        }
        return (tableName, fields);
    }

    private static List<string> SplitSqlValues(string s)
    {
        var result = new List<string>();
        var sb = new StringBuilder();
        bool inQuote = false;
        foreach (var c in s)
        {
            if (c == '\'')
            {
                sb.Append(c);
                inQuote = !inQuote;
            }
            else if (c == ',' && !inQuote)
            {
                result.Add(sb.ToString());
                sb.Clear();
            }
            else
            {
                sb.Append(c);
            }
        }
        if (sb.Length > 0) result.Add(sb.ToString());
        return result;
    }

    private static (string table, Dictionary<string, string> assignments, Dictionary<string, string> filters) ParseUpdate(string sql)
    {
        var assignments = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var filters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var m = System.Text.RegularExpressions.Regex.Match(sql, @"UPDATE\s+(\w+)\s+SET\s+(.+?)(?:\s+WHERE\s+(.+))?$",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (!m.Success) return (string.Empty, assignments, filters);
        var tableName = m.Groups[1].Value;
        var setClause = m.Groups[2].Value;
        var whereClause = m.Groups[3].Success ? m.Groups[3].Value : string.Empty;
        foreach (var part in setClause.Split(','))
        {
            var eq = part.IndexOf('=');
            if (eq < 0) continue;
            var k = part[..eq].Trim();
            var v = NormalizeLiteral(part[(eq + 1)..].Trim());
            assignments[k] = v;
        }
        if (!string.IsNullOrEmpty(whereClause))
        {
            foreach (var f in whereClause.Split(" AND ", StringSplitOptions.RemoveEmptyEntries))
            {
                var eq = f.IndexOf('=');
                if (eq < 0) continue;
                var k = f[..eq].Trim();
                var v = NormalizeLiteral(f[(eq + 1)..].Trim());
                filters[k] = v;
            }
        }
        return (tableName, assignments, filters);
    }

    private static (string table, Dictionary<string, string> filters) ParseDelete(string sql)
    {
        var filters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var m = System.Text.RegularExpressions.Regex.Match(sql, @"DELETE\s+FROM\s+(\w+)(?:\s+WHERE\s+(.+))?$",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (!m.Success) return (string.Empty, filters);
        var tableName = m.Groups[1].Value;
        var whereClause = m.Groups[2].Success ? m.Groups[2].Value : string.Empty;
        if (!string.IsNullOrEmpty(whereClause))
        {
            foreach (var f in whereClause.Split(" AND ", StringSplitOptions.RemoveEmptyEntries))
            {
                var eq = f.IndexOf('=');
                if (eq < 0) continue;
                var k = f[..eq].Trim();
                var v = NormalizeLiteral(f[(eq + 1)..].Trim());
                filters[k] = v;
            }
        }
        return (tableName, filters);
    }
}
