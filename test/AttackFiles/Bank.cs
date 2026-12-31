// SQLite on the device of Flash.cs: a bank that is cut at a change, and has to have what it said, and the same money.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using PocketWasm;

static partial class Program
{
    // From bank.c: null or what is wrong.
    static string Cut(Module bank, Module wasi, string journal, int seed, bool restarts, out int ends)
    {
        var random = new Random(seed);
        var flash = new Flash();
        ends = 0;
        // seen: what the check after the last end found, on a copy. It is sure when a start on the device itself came to its end: the page promises no more to an app that was killed.
        int sure = 0,
            seen = 0;
        string log = journal + " seed " + seed;
        for (int life = 0; life < 4; life++)
        {
            var said = new StringBuilder();
            var box = new Box(system, flash) { Said = (stream, b) => said.Append(Encoding.UTF8.GetString(b)) };
            flash.What = "kha"[random.Next(3)];
            flash.At = flash.Changes + random.Next(random.Next(3) == 0 ? 400 : 60);
            bool gone = false;
            try
            {
                if (box[".start", 0] < 0)
                    return log + ": no start";
                sure = seen;
                int code = box.Run(bank, wasi, "bank", "bank.db", journal, "8");
                if (code != 0)
                    return log + ": code " + code + " " + said;
                box[".flush", 0].ToString();
            }
            catch (Gone)
            {
                gone = true;
            }
            flash.At = long.MaxValue;
            ends++;
            foreach (string line in said.ToString().Split('\n'))
                if (line.StartsWith("ok ", StringComparison.Ordinal))
                    sure = int.Parse(line.Substring(3));
                else if (line.Length > 0)
                    return log + ": " + line;
            bool dies = !restarts || random.Next(2) == 0;
            log +=
                ", life "
                + life
                + (gone ? " cut" : " whole")
                + " after "
                + sure
                + (seen > sure ? ", seen " + seen : "")
                + (dies ? ", battery" : ", killed");
            if (dies)
                flash = flash.Dead(random);
            var looks = new StringBuilder();
            var check = new Box(system, flash.Copy())
            {
                Said = (stream, b) => looks.Append(Encoding.UTF8.GetString(b)),
            };
            int is_ = check.Run(bank, wasi, "bank", "bank.db", "check");
            string[] p = looks.ToString().Trim().Split(' ');
            if (
                is_ != 0
                || p.Length < 3
                || p[1] != "5000"
                || p[2] != "ok"
                || int.Parse(p[0]) < sure
                || int.Parse(p[0]) > Math.Max(sure, seen) + 1
            )
                return log + ": said " + sure + ", and there is " + looks;
            seen = int.Parse(p[0]);
            if (dies)
                sure = seen;
        }
        return null;
    }

    // The first that went wrong, or null.
    static string Bank(
        Module bank,
        Module wasi,
        string journal,
        int from,
        int rounds,
        bool restarts,
        out int ends,
        out int wrongs
    )
    {
        int all = 0,
            bad = 0;
        string first = null;
        var gate = new object();
        Parallel.For(from, from + rounds, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
        {
            string r;
            int n = 0;
            try
            {
                r = Cut(bank, wasi, journal, i, restarts, out n);
            }
            catch (Exception e)
            {
                r = journal + " seed " + i + ": " + e;
            }
            lock (gate)
            {
                all += n;
                if (r != null)
                    bad++;
                first = first ?? r;
            }
        });
        ends = all;
        wrongs = bad;
        return first;
    }
}
