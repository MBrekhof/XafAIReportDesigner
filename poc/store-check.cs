#:project ../XafAIReportDesigner/XafAIReportDesigner.Module/XafAIReportDesigner.Module.csproj
#:property PublishAot=false

// DB-backed self-check for ReportDataV2Store (RPT-010/011): create-only Insert, atomic
// SaveIfUnchanged, Delete guard. Needs the dev PostgreSQL (docker start xaf-postgres).
// Run:  dotnet run poc/store-check.cs        (from the repo root)

using XafAIReportDesigner.Module.Services;

const string Db = "Host=localhost;Port=5432;Database=xafaireportdesigner;Username=xaf;Password=xaf123";
var store = new ReportDataV2Store(Db);
var name = "zz-store-check-" + Guid.NewGuid().ToString("N")[..8];
byte[] v1 = [1, 2, 3], v2 = [4, 5, 6], v3 = [7, 8, 9];

try
{
    store.Insert(name, v1);
    Assert(store.Exists(name) && store.Load(name)!.SequenceEqual(v1), "Insert creates the row");
    Assert(Throws(() => store.Insert(name, v2)), "Insert on an existing name throws (unique index)");
    Assert(Throws(() => store.Insert("bad/name", v1)), "Insert rejects a name with a slash");

    Assert(store.SaveIfUnchanged(name, v2, expected: v1), "SaveIfUnchanged with the current bytes writes");
    Assert(store.Load(name)!.SequenceEqual(v2), "…and the row now holds the new bytes");
    Assert(!store.SaveIfUnchanged(name, v3, expected: v1), "SaveIfUnchanged with STALE bytes writes nothing");
    Assert(store.Load(name)!.SequenceEqual(v2), "…and the row is untouched");

    Assert(store.List().Any(r => r.Name == name && !r.IsPredefined), "List reports the row as not predefined");
    Assert(store.ListSummaries().Any(r => r.Name == name && !r.IsPredefined && !r.IsAi), "ListSummaries reports a plain layout as not AI");
    byte[] aiBytes = System.Text.Encoding.UTF8.GetBytes($"<XtraReportsLayoutSerializer><Extensions><Item1 Key=\"{ReportSpecTranslator.SpecExtensionKey}\" Value=\"{{}}\" /></Extensions></XtraReportsLayoutSerializer>");
    Assert(store.SaveIfUnchanged(name, aiBytes, expected: v2, dataTypeName: "Example.Type"), "SaveIfUnchanged accepts DataTypeName and writes AI layout");
    Assert(store.ListSummaries().Any(r => r.Name == name && !r.IsPredefined && r.IsAi), "ListSummaries detects AI spec without deserializing layout");
    Assert(Sql("SELECT \"DataTypeName\" FROM \"ReportDataV2\" WHERE \"DisplayName\" = @name") is "Example.Type", "…and stores the type");
    store.Save(name, aiBytes, "");
    Assert(Sql("SELECT \"DataTypeName\" FROM \"ReportDataV2\" WHERE \"DisplayName\" = @name") is "Example.Type", "Save with an empty type keeps the stored one");
    Sql("UPDATE \"ReportDataV2\" SET \"GCRecord\" = 1 WHERE \"DisplayName\" = @name");
    Assert(store.Exists(name) && store.Load(name) is null, "a soft-deleted row keeps its name taken, but does not load");
    Assert(!store.Delete(name), "Delete leaves a soft-deleted row alone");
    try { store.Save(name, v1); Assert(false, "Save under the name of a soft-deleted row is refused"); }
    catch (InvalidOperationException ex) { Assert(ex.Message.Contains("deleted report"), "Save under the name of a soft-deleted row is refused with a clear message"); }
    Sql("UPDATE \"ReportDataV2\" SET \"GCRecord\" = NULL WHERE \"DisplayName\" = @name");
    Assert(store.Delete(name), "Delete removes it");
    Assert(!store.Exists(name), "…and it is gone");
    Assert(!store.Delete(name), "Delete of a missing row returns false");
    Console.WriteLine("store-check: all assertions passed");
    return 0;
}
finally
{
    Sql("DELETE FROM \"ReportDataV2\" WHERE \"DisplayName\" = @name"); // also when soft-deleted
}

object? Sql(string text)
{
    using var conn = new Npgsql.NpgsqlConnection(Db);
    conn.Open();
    using var cmd = new Npgsql.NpgsqlCommand(text, conn);
    cmd.Parameters.AddWithValue("name", name);
    return cmd.ExecuteScalar();
}

static bool Throws(Action a) { try { a(); return false; } catch { return true; } }

static void Assert(bool ok, string what)
{
    Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}");
    if (!ok) throw new Exception("store-check failed: " + what); // throw, so the finally still deletes the row
}
