#!/usr/bin/env python3
"""sizes.py NAME...: what each way to a connection adds to the download of a game that has PocketWasm as Tiny. WEB=js for WebGL; LEVELS, JOBS, BENCH as in tools/sizes.py, whose game and builds it takes.

Each name is built in two games: one that asks a server with UnityWebRequest, and one that asks none, where Tiny has no part for a server either. Names: see WAYS.
It writes nothing into the repository: the game of unity/Size/Program.cs with the files of this folder behind it lies in BENCH.
"""
import os
from pathlib import Path
import sys

here = Path(__file__).resolve().parent
project = here.parents[2]
sys.path.insert(0, str(project / "tools"))
import sizes  # noqa: E402

WAYS = {
    "base": "",
    "tcp": "SOCKETS",  # TCP to a server and names
    "sockets": "SOCKETS;ALL",  # with UDP, listening, addresses, options
    "libc": "LIBC",  # the same door over the functions of the system
    "client": "CLIENT",  # ClientWebSocket
    "own": "OWN",  # our own WebSocket without TLS
    "ownTls": "OWN;TLS",  # the same with SslStream
    "both": "SOCKETS;ALL;OWN;TLS",
    "bothClient": "SOCKETS;ALL;CLIENT",
    "browser": "BROWSER",  # WebGL only
    "pieces": "PIECES",  # an answer of UnityWebRequest in pieces
    "libcOwn": "LIBC;OWN",
    "libcDoor": "LIBC;NO_NAMES",
    "socketsDoor": "SOCKETS;ALL;NO_NAMES",  # without names to addresses
    "bareNames": "BARE_NAMES",  # the class Dns alone
    "bare": "BARE",  # the classes of .NET that "sockets" calls, and nothing of ours
    "bareClient": "BARE_CLIENT",
    "bareTls": "BARE_TLS",
}

# What the door's code is beside .NET: the same calls without it.
BARE = """
#if BARE || BARE_TLS || BARE_NAMES
namespace Connections { using System; using System.Net; using System.Net.Sockets; public static class Bare { public static void Use() {
#if BARE_NAMES
    foreach (IPAddress a in Dns.GetHostAddresses("a")) Console.WriteLine(a.GetAddressBytes().Length);
#elif BARE_TLS
    var t = new TcpClient("a", 1); var s = new System.Net.Security.SslStream(t.GetStream()); s.AuthenticateAsClient("a"); s.Write(new byte[1], 0, 1); Console.WriteLine(s.Read(new byte[1], 0, 1));
#else
    var s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp); s.Blocking = false; s.NoDelay = true; EndPoint at = new IPEndPoint(new IPAddress(new ReadOnlySpan<byte>(new byte[4])), 1);
    s.Connect(at); s.Bind(at); s.Listen(1); s.Accept().Close(); s.Poll(0, SelectMode.SelectRead); s.Shutdown(SocketShutdown.Send);
    s.Send(new byte[1], 0, 1, SocketFlags.None, out SocketError e); s.Receive(new byte[1], 0, 1, SocketFlags.None, out e); s.SendTo(new byte[1], 0, 1, SocketFlags.None, at); s.ReceiveFrom(new byte[1], 0, 1, SocketFlags.None, ref at);
    s.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, 1); Console.WriteLine(s.GetSocketOption(SocketOptionLevel.Socket, SocketOptionName.Error) + "" + s.LocalEndPoint + s.RemoteEndPoint);
    var r = Dns.BeginGetHostAddresses("a", null, null); Console.WriteLine(r.IsCompleted); foreach (IPAddress a in Dns.EndGetHostAddresses(r)) Console.WriteLine(a.GetAddressBytes().Length + a.ScopeId);
#endif
} } }
#elif BARE_CLIENT
namespace Connections { using System; using System.Net.WebSockets; using System.Threading; public static class Bare { public static void Use() {
    var s = new ClientWebSocket(); s.Options.AddSubProtocol("a"); s.Options.SetRequestHeader("a", "b"); var t = s.ConnectAsync(new Uri("ws://a"), CancellationToken.None); Console.WriteLine(t.IsCompleted + "" + t.Exception);
    t = s.SendAsync(new ArraySegment<byte>(new byte[1]), WebSocketMessageType.Text, true, CancellationToken.None); var r = s.ReceiveAsync(new ArraySegment<byte>(new byte[1]), CancellationToken.None); Console.WriteLine(r.Result.Count + s.SubProtocol);
    s.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None); s.Dispose();
} } }
#endif
"""
USE = """
            Imports connections = new Imports();
#if SOCKETS || LIBC
            new Connections.Sockets().AddTo(connections);
#endif
#if CLIENT || OWN || BROWSER
            new Connections.WebSockets().AddTo(connections);
#endif
#if PIECES
            Connections.Pieces.AddTo(connections);
#endif
#if BARE || BARE_TLS || BARE_CLIENT || BARE_NAMES
            Connections.Bare.Use();
#endif
            new Instance(new Module(new byte[8]), connections).Call("frame");
"""


class Project:
    """The repository, but for the game."""
    def __init__(self, game):
        self.game = game

    def __truediv__(self, name):
        return self.game if name == "unity/Size/Program.cs" else project / name

    def __str__(self):
        return str(project)


def main(names):
    bench = Path(os.environ["BENCH"])
    game = bench / "build/game.cs"
    text = (project / "unity/Size/Program.cs").read_text(encoding="utf-8")
    place = "            Use(new Module(new byte[8]), new Imports());\n"
    assert text.count(place) == 1
    game.write_text(text.replace(place, place + USE) + BARE + "".join((here / f).read_text() for f in ("Sockets.cs", "Libc.cs", "WebSockets.cs", "Pieces.cs")))
    sizes.project = Project(game)
    sizes.LEVELS = {level: sizes.LEVELS[level] for level in os.environ.get("LEVELS", "Minimal High").split()}
    if sizes.WEBGL:
        os.environ["LINK"] = ""
        was = sizes.bash
        sizes.bash = lambda script, *a: was(("export LINK=\"$LINK --js-library %s\"; " % (here / "WebSockets.jslib")) + script, *a)
    tiny = ";".join(p["Symbol"] for p in sizes.parts() if p["Symbol"].startswith("WASM_NO_") and not p["InTiny"] and not p["IsExtra"])
    quiet = tiny + ";WASM_NO_URL;WASM_NO_HTTP;NO_WEB"
    own = {}
    for name in ["base"] + names:
        for kind, ticks in ("asks", tiny), ("quiet", quiet):
            if name == "pieces" and kind == "quiet" or kind not in os.environ.get("KINDS", "asks quiet"):
                continue
            own[name + "-" + kind] = ticks + (";" + WAYS[name] if WAYS[name] else "")
    total = sizes.totals(list(own), own)
    for level in sizes.LEVELS:
        for one in own:
            base = total["base-" + one.split("-")[1], level]
            it = total[one, level]
            if sizes.WEBGL:
                print("%s %-18s gzip %7d, Brotli %7d" % (level, one, sum(it[3:6]) - sum(base[3:6]), sum(it[6:9]) - sum(base[6:9])))
            else:
                print("%s %-18s %7d, metadata %6d of it" % (level, one, sum(it) - (sum(base) if not one.startswith("base") else 0), it[1] - base[1]))


if __name__ == "__main__":
    if len(sys.argv) < 2 or any(a not in WAYS for a in sys.argv[1:]):
        sys.exit(__doc__ + "\n" + " ".join(WAYS))
    main(sys.argv[1:])
