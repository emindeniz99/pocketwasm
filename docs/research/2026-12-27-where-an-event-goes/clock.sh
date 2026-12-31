#!/usr/bin/env bash
# clock.sh [NAME=FOLDER...]: the time of three days of an event by who works: the core that makes register code, the main loop, the functions of the game with their values and texts, the new instance, and the C# around the calls. As IL2CPP builds it for x64; a clock is put into a copy of the core and costs about 1 %. OPT: -O3 or -Os.
# It also says how often each works, and what the garbage collector takes meanwhile is with the one whose memory began it.
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; . "$here/../../../bench/common.sh"; "$bench/unity.sh"; modules="$("$here/../2026-12-26-is-our-fast-form-right/modules.sh")"
[ $# -gt 0 ] || set -- "today=$project"; export OPT="${OPT:--O3}"
for one in "$@"; do from="$(cd "${one#*=}" && pwd)"; copy="$(mktemp -d "$BENCH/build/clock.XXXX")"; mkdir -p "$copy/src"; cp -r "$from/src/PocketWasm" "$copy/src/"; mkdir -p "$copy/csharp"; cp "$from"/tools/scripts/csharp/{Script,JzScript,Utf8}.cs "$copy/csharp/"
  put() { python3 "$project/tools/find_code.py" "$copy/$1" "$2" "$3"; }
  put src/PocketWasm/Interpreter.cs "Compiler c = compiler ?? new Compiler(this);" "int was = Clock.To(1); Compiler c = compiler ?? new Compiler(this);"
  put src/PocketWasm/Interpreter.cs "if (!c.IsLarge) compiler = c;" "if (!c.IsLarge) compiler = c; Clock.To(was);"
  put src/PocketWasm/Store.cs "long r = f.Host(new Call(this, caller, f.Type, at));" "int before = Clock.To(2); long r = f.Host(new Call(this, caller, f.Type, at)); Clock.To(before);"
  put src/PocketWasm/Store.cs "else Turns(f, at); ended = true;" "else { int k = Clock.To(3); Turns(f, at); Clock.To(k); } ended = true;"
  put csharp/JzScript.cs "wasm = new Instance(module, imports, new Store(limits));" "int k = PocketWasm.Clock.To(4); wasm = new Instance(module, imports, new Store(limits)); PocketWasm.Clock.To(k);"
  cat > "$copy/src/PocketWasm/Clock.cs" <<'C'
namespace PocketWasm
{
    public static class Clock
    {
        public static readonly long[] Ticks = new long[5], Times = new long[5];
        static int now;
        static long since;
        public static int To(int who)
        {
            long t = System.Diagnostics.Stopwatch.GetTimestamp();
            Ticks[now] += t - since;
            since = t;
            int was = now;
            now = who;
            Times[who]++;
            return was;
        }
    }
}
C
  cat > "$copy/Main.cs" <<'C'
using System; using System.IO; using PocketWasm;
static class Program
{
    static void Main(string[] a)
    {
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        Work.File_ = name => File.ReadAllBytes(Path.Combine(a[0], name));
        Console.WriteLine("| µs, " + a[1] + " | making code | main loop | the game's functions | new instance | C# around | all | functions made | calls of the game | calls of the event |\n|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|");
        foreach (string n in Work.Events)
        {
            var m = Work.Read(n); double[] best = null; double least = 1e9; long[] times = null;
            // The whole run that was the fastest, not the fastest of each part.
            for (int i = 0; i < 200; i++)
            {
                Clock.To(0); Array.Clear(Clock.Ticks, 0, 5); Array.Clear(Clock.Times, 0, 5);
                Work.Event(m, n); Clock.To(0);
                double all = 0; var r = new double[5];
                for (int k = 0; k < 5; k++) all += r[k] = Clock.Ticks[k] * 1e6 / System.Diagnostics.Stopwatch.Frequency;
                if (all < least) { least = all; best = r; times = (long[])Clock.Times.Clone(); }
            }
            Console.WriteLine("| " + n + " | " + best[1].ToString("F0") + " | " + best[3].ToString("F0") + " | " + best[2].ToString("F0") + " | " + best[4].ToString("F0") + " | " + best[0].ToString("F0") + " | " + least.ToString("F0") + " | " + times[1] + " | " + times[2] + " | " + times[3] + " |");
        }
    }
}
C
  dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; (project="$copy"; mkdir -p "$copy/bench"; library "$dll" ""); printf '%s\n' "$copy/Main.cs" "$bench/programs/Work.cs" "$copy"/csharp/*.cs > "$dll/files.rsp"
  app="$(il2cpp "clock-${one%%=*}" "$dll" "@$dll/files.rsp" Minimal)"; (cd "$app" && taskset -c "${CPU:-$(($(nproc) - 1))}" ./app "$modules" "${one%%=*}")
done
