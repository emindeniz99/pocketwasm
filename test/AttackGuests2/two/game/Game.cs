// FOLDER KNOWN OUT: a game that uses the classes of another assembly, with scripts, and writes the files for guests to OUT.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lib;
using PocketWasm;

[Guest]
public partial class Hero : Unit
{
    public int Mana = 3;

    public override int Power()
    {
        return 3;
    }
}

public class Plain : Elite { }

[Guest("game")]
public partial class Game
{
    public Hero Ada = new Hero();

    public Unit Any()
    {
        return new Plain();
    }

    public Cell[] Cells(Cell c)
    {
        return new[]
        {
            c,
            new Cell
            {
                X = 1,
                Name = "n",
                Who = Ada,
            },
        };
    }

    public List<string> Names()
    {
        return new List<string> { "x" };
    }

    public Side Flip(Side s)
    {
        return s == Side.Left ? Side.Right : Side.Left;
    }

    public Unit Same(Unit u)
    {
        return u;
    }
}

static class Program
{
    static int Main(string[] a)
    {
        var tests = new Tests(a[1], "two");
        foreach (bool lua in new[] { false, true })
        {
            var module = new Module(File.ReadAllBytes(Path.Combine(a[0], lua ? "lua.wasm" : "quickjs.wasm")));
            var s = new ScriptHost().Add(new Game()).Add(new Root());
            Imports imports = s.AddTo(new Imports());
            if (!lua)
                new Wasi().AddTo(imports, module);
            var engine = new Instance(module, imports);
            if (module.ExportNames.Contains("_initialize"))
                engine.Call("_initialize");
            s.Start(engine);
            int number = 0;
            void Same(string js, string code, string want)
            {
                object got;
                try
                {
                    got = s.Run(lua ? "return " + code : js);
                }
                catch (Exception e)
                {
                    got = e.Message;
                }
                tests.Same((lua ? "lua " : "js ") + ++number, got, want);
            }
            Same(
                "[game.ada.mana, game.ada.hp, game.ada.power(), game.ada.twin().hp].join()",
                "table.concat({ game.ada.mana, game.ada.hp, game.ada:power(), game.ada:twin().hp }, ',')",
                "3,5,3,5"
            );
            Same(
                "[game.any().extra, game.any().power(), lib.get().hp, lib.all().length].join()",
                "table.concat({ game.any().extra, game.any():power(), lib.get().hp, #lib.all() }, ',')",
                "9,2,5,0"
            );
            Same(
                "const c = game.cells({ x: 4, name: 'q', who: game.ada }); c[0].x + c[0].name + c[1].who.mana + (c[0].who === game.ada)",
                "(function() local c = game.cells({ x = 4, name = 'q', who = game.ada }) return c[1].x .. c[1].name .. c[2].who.mana .. tostring(c[1].who == game.ada) end)()",
                "4q3true"
            );
            Same(
                "game.flip('left') + game.same(game.ada).mana + game.names()[0]",
                "game.flip('left') .. game.same(game.ada).mana .. game.names()[1]",
                "right3x"
            );
        }
        PocketWasm.Generated.GuestFiles.Write(a[2]);
        // run.sh asks wasm-tools about the file, and looks what the compiler said.
        string wit = File.ReadAllText(Path.Combine(a[2], "tools.txt")),
            said = File.ReadAllText(Path.Combine(a[2], "build.txt"));
        tests.Check(
            "a record of another assembly that this one gives",
            !File.ReadAllText(Path.Combine(a[2], "game.wit")).Contains("who: borrow<unit>"),
            "game.wit lends the unit in a record that is a result, which WIT does not have"
        );
        tests.Check("wasm-tools takes a file like that", wit == "", wit);
        string own = said.Split('\n').FirstOrDefault(l => l.Contains("GuestAdd") || l.Contains("GuestType")) ?? "";
        tests.Check("no warning about what the generator wrote", own == "", own);
        return tests.Done();
    }
}
