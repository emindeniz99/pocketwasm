// Libraries that a running program takes in, plugins/languages/SideModules.cs: languages libraries side-main.wasm side.wasm parser.wasm FOLDER, where FOLDER has grammars of tree-sitter as npm has them.
using System;
using System.IO;
using System.Text;
using WasmCore;
using WasmCore.Languages;

static class Libraries
{
    static int tests,
        wrong;

    static void Same(string got, string want, string what)
    {
        tests++;
        if (got == want)
            return;
        wrong++;
        Console.WriteLine("WRONG " + what + ": got " + got + ", want " + want);
    }

    static Instance Start(string file)
    {
        var module = new Module(File.ReadAllBytes(file));
        var program = new Instance(
            module,
            new Wasi().AddTo(new Imports(), module),
            new Store(new Limits { Fuel = 1000000000 })
        );
        if (program.Export("_initialize") != null)
            program.Call("_initialize");
        return program;
    }

    public static int Run(string[] a)
    {
        // rule(7) of side.c: list gives 8 + 7 + 14, score 5, bonus 100, ready 1000, calls 10,000 for each call, and 7 when the pointers to twice are one.
        Instance program = Start(a[1]);
        var sides = new SideModules(program);
        byte[] side = File.ReadAllBytes(a[2]);
        Instance one = sides.Load(side),
            two = sides.Load(side);
        int first = sides.Place(one.Function("rule")),
            second = sides.Place(two.Function("rule"));
        Same(program.Call("run", first, 7).ToString(), "11141", "the first call");
        Same(program.Call("run", first, 7).ToString(), "21141", "the second call");
        Same(program.Call("run", second, 7).ToString(), "11141", "another copy has its own variables");
        Same(
            (sides.Place(one.Function("rule")) == first && first != second).ToString(),
            "True",
            "one pointer for a function"
        );

        // The program changes its variable, the library sees it.
        program.Memory.WriteInt((int)((Global)program.Export("score")).Value, 50);
        Same(program.Call("run", first, 7).ToString(), "31186", "a variable of the program");

        program = Start(a[3]);
        sides = new SideModules(program) { Others = null };
        string Parse(string language, string text)
        {
            Instance grammar = sides.Load(File.ReadAllBytes(Path.Combine(a[4], "tree-sitter-" + language + ".wasm")));
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            int at = (int)program.Call("malloc", bytes.Length);
            program.Memory.Write(at, bytes);
            int said =
                    (int)
                        program.Call(
                            "parse",
                            sides.Place(grammar.Function("tree_sitter_" + language)),
                            at,
                            bytes.Length
                        ),
                length = 0;
            while (said != 0 && program.Memory[said + length] != 0)
                length++;
            return said == 0 ? "the language is too old" : program.Memory.Text(said, length);
        }
        Same(
            Parse("json", "[1, {\"a\": null}]"),
            "(document (array (number) (object (pair key: (string (string_content)) value: (null)))))",
            "tree-sitter with JSON"
        );
        Same(
            Parse("python", "def f(x):\n  return x\n"),
            "(module (function_definition name: (identifier) parameters: (parameters (identifier)) body: (block (return_statement (identifier)))))",
            "tree-sitter with Python"
        );
        Same(
            Parse("lua", "local x = 'a'"),
            "(chunk (local_variable_declaration (variable_list (variable name: (identifier))) (expression_list value: (string))))",
            "tree-sitter with Lua"
        );

        // Damaged libraries end in a WasmTrap.
        var random = new Random(1);
        for (int round = 0; round < 2000; round++)
        {
            var damaged = (byte[])side.Clone();
            for (int k = 0; k < 1 + round % 3; k++)
                damaged[random.Next(8, damaged.Length)] = (byte)random.Next(256);
            tests++;
            try
            {
                if (round % 100 == 0)
                {
                    program = Start(a[1]);
                    sides = new SideModules(program);
                }
                Instance bad = sides.Load(damaged);
                if (bad.Export("rule") is Function f && f.Signature == "i:i")
                    program.Call("run", sides.Place(f), 1);
            }
            catch (WasmTrap) { }
            catch (Exception e)
            {
                wrong++;
                if (wrong < 10)
                    Console.WriteLine(
                        "WRONG a damaged library: " + e.GetType().Name + " " + e.Message + e.StackTrace.Split('\n')[1]
                    );
            }
        }
        Console.WriteLine("libraries: " + tests + " tests, " + wrong + " wrong");
        return wrong == 0 ? 0 : 1;
    }
}
