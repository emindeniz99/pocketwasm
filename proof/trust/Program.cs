// trust: for trust.py. A line in is a module in hexadecimal and the arguments of its function; a line out is the cells that the compiler made, and the results or the trap. With the very DLL whose IL the proofs run.
using System;
using System.Linq;
using System.Reflection;
using PocketWasm;

FieldInfo code = typeof(Function).GetField("Code", BindingFlags.Instance | BindingFlags.NonPublic);
for (string line; (line = Console.ReadLine()) != null; )
{
    string[] w = line.Split(' ');
    string said;
    Function f = null;
    try
    {
        var i = new Instance(
            new PocketWasm.Module(Convert.FromHexString(w[0])),
            null,
            new Store(new Limits { Fuel = 1000000 })
        );
        f = i.Function("f");
        var results = new long[int.Parse(w[1])];
        try
        {
            f.Call(w.Skip(2).Select(x => (long)Convert.ToUInt64(x, 16)).ToArray(), results);
            said = "return " + string.Join(" ", results.Select(r => r.ToString("x16")));
        }
        catch (WasmTrap e)
        {
            said = e.Kind + " " + e.Message;
        }
    }
    catch (WasmTrap e)
    {
        said = "refused: " + e.Message;
    }
    Console.WriteLine(
        string.Join(",", ((long[])(f == null ? null : code.GetValue(f)) ?? new long[0]).Select(c => c.ToString("x16")))
            + ";"
            + said
    );
}
