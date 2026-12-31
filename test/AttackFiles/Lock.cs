// The sample's database in a file (samples/sqlite, Sqlite.OpenFile), and the app that is killed while it is open.
using System.IO;
using PocketWasm;
using PocketWasm.Samples;

static partial class Program
{
    static string Killed(Module sqlite, Module wasi)
    {
        string at = New();
        var s = For(at);
        var db = Sqlite.OpenFile(sqlite, wasi, s, "game.db");
        db.Run("create table item(name); insert into item values('sword')");
        // What the disk has when the system ends the app here.
        string killed = CopyOf(at);
        db.Dispose();
        s.Close();
        var next = For(killed);
        try
        {
            using (var again = Sqlite.OpenFile(sqlite, wasi, next, "game.db"))
                return (long)again.Rows("select count(*) from item")[0][0] == 1 ? null : "other rows";
        }
        catch (SqliteException e)
        {
            return "after the app was killed with the database open, each start says '"
                + e.Message
                + "'; files: "
                + string.Join(" ", next.FileNames());
        }
        finally
        {
            next.Close();
        }
    }
}
