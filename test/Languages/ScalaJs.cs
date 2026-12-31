// What a program of Scala.js wants that was compiled to WebAssembly: values of JavaScript as objects of C#. Not a plugin: beside the fixed list here, "__scalaJSHelpers", each use of JavaScript in a program or its library
// is a function with a number, whose text in JavaScript stands in main.js. Those of words.scala are known here by their text.
#if !WASM_NO_GC && !WASM_NO_EXCEPTIONS
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using PocketWasm;
using PocketWasm.Languages;

static class ScalaJs
{
    static readonly object Undefined = new object(),
        Something = new object();

    public static void AddTo(Imports imports, Module module, Store store, string main, Action<string> print)
    {
        JsStrings.AddTo(imports, module, store, new Bridge(store), "");
        // JavaScript sees a whole number of 31 bits as a number, and gives one back as that. The core has it as an odd reference.
        object Value(Call c, int i)
        {
            return (c.Long(i) & 1) != 0 ? (double)((int)c.Long(i) >> 1) : store.Object(c.Long(i));
        }
        long Give(object x)
        {
            return x is double d && d == (int)d && Math.Abs(d) < 1 << 30 && !(d == 0 && 1 / d < 0)
                ? (int)d << 1 | 1
                : store.Reference(x);
        }
        string Text(object x)
        {
            return x == null ? "null"
                : x == Undefined ? "undefined"
                : x is bool b
                    ? b ? "true"
                        : "false"
                : x is double d ? Number(d)
                : x.ToString();
        }
        void Add(string name, HostFunction f)
        {
            imports.Add("__scalaJSHelpers", name, null, f);
        }

        imports.Add("__scalaJSHelpers", "JSTag", new Tag(store, "e:"));
        imports.Add("__scalaJSHelpers", "undef", new Global(store, 'a', store.Reference(Undefined)));
        imports.Add("__scalaJSHelpers", "bFalse", new Global(store, 'a', store.Reference(false)));
        imports.Add("__scalaJSHelpers", "bTrue", new Global(store, 'a', store.Reference(true)));
        imports.Add(
            "__scalaJSHelpers",
            "idHashCodeMap",
            new Global(store, 'e', store.Reference(new Dictionary<long, int>()))
        );
        Add("is", c => c.Long(0) == c.Long(1) || Equals(Value(c, 0), Value(c, 1)) && Value(c, 0) != null ? 1 : 0);
        Add("isUndef", c => Value(c, 0) == Undefined ? 1 : 0);
        Add("bIFallback", c => Give((double)c.Int(0)));
        Add("bF", c => Give((double)c.Float(0)));
        Add("bD", c => Give(c.Double(0)));
        Add("uZ", c => Value(c, 0) is bool b && b ? 1 : 0);
        Add("uIFallback", c => Value(c, 0) is double d ? (int)d : 0);
        Add("uF", c => Bits.Of(Value(c, 0) is double d ? (float)d : 0f));
        Add("uD", c => Bits.Of(Value(c, 0) is double d ? d : 0.0));
        Add("tZ", c => Value(c, 0) is bool ? 1 : 0);
        Add("tI", c => Value(c, 0) is double d && d == (int)d ? 1 : 0);
        Add("tF", c => Value(c, 0) is double d && (d == (float)d || double.IsNaN(d)) ? 1 : 0);
        Add("tD", c => Value(c, 0) is double ? 1 : 0);
        Add("jsValueToString", c => Give(Text(Value(c, 0))));
        Add("jsValueToStringCall", c => Give(Text(Value(c, 0))));
        Add("booleanToString", c => Give(c.Int(0) != 0 ? "true" : "false"));
        Add("intToString", c => Give(c.Int(0).ToString(System.Globalization.CultureInfo.InvariantCulture)));
        Add("longToString", c => Give(c.Long(0).ToString()));
        Add("doubleToString", c => Give(Number(c.Double(0))));
        Add("jsValueType", c =>
            Value(c, 0) switch
            {
                bool b => b ? 1 : 0,
                string _ => 2,
                double _ => 3,
                object x when x == Undefined => 4,
                _ => 7,
            }
        );
        Add("idHashCodeGet", c => ((Dictionary<long, int>)Value(c, 0)).TryGetValue(c.Long(1), out int h) ? h : 0);
        Add("idHashCodeSet", c =>
        {
            ((Dictionary<long, int>)Value(c, 0))[c.Long(1)] = c.Int(2);
            return 0;
        });

        foreach (Match one in Regex.Matches(File.ReadAllText(main), "\"(\\d+)\": \\((.*)\\),?\\r?\\n"))
        {
            string source = one.Groups[2].Value;
            HostFunction f = source switch
            {
                "(x) => console.log(x)" => c =>
                {
                    print(Text(Value(c, 0)));
                    return 0;
                },
                "(x) => console.error(x)" => c =>
                {
                    print(Text(Value(c, 0)));
                    return 0;
                },
                "() => (typeof console)" => c => Give("object"),
                "(x, x1) => (x === x1)" => c => Equals(Value(c, 0), Value(c, 1)) ? 1 : 0,
                "(x) => (!x)" => c => Value(c, 0) is object x && x != Undefined && !Equals(x, false) ? 0 : 1,
                "(x) => x.indexOf(\"\\n\")" => c => ((string)Value(c, 0)).IndexOf('\n'),
                "() => console.error" => c => Give(Something),
                "() => Object.prototype" => c => Give(Something),
                "(x) => x.toString" => c => Give(Something),
                "(x, x1) => x.call(x1)" => c => Give("[object Error]"),
                "() => Error.captureStackTrace" => c => Give(Undefined),
                "() => new Error()" => c => Give(Something),
                "(x) => Object.isSealed(x)" => c => 0,
                _ => c => throw new WasmTrap(TrapKind.Trap, "no C# for " + source),
            };
            imports.Add("__scalaJSCustomHelpers", one.Groups[1].Value, null, f);
        }
    }

    static string Number(double d)
    {
        return d == (long)d && Math.Abs(d) < 1e15 ? ((long)d).ToString() : d.ToString("R");
    }
}
#endif
