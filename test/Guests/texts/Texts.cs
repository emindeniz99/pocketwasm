// texts FOLDER: comments that look like C#, for the files that the generator puts into the game as texts: run.sh builds this with them and without. In a game for players they stand behind an #if, and no line of theirs may end it.
using PocketWasm;

/// <summary>A list of words:
/// #endif
/// this is no C#, so it does not compile when it gets out
/// #if NEVER
/// </summary>
[Guest("game")]
public sealed partial class Game
{
    /// #else
    /// neither is this "one", or "this\n" @"one"
    public int Gold => 5;

    /// """""
    /// this is no Python
    /// #endif
    /// #error it got out""
    /// """a\
    public void Pay(string why = "a \"text\" \u2028\r\n#endif\n") { }
}

static class Program
{
    static void Main(string[] a)
    {
#if GUEST_FILES
        PocketWasm.Generated.GuestFiles.Write(a[0]);
#endif
    }
}
