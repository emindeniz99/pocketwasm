//! Writes the C# between a game and a joined module: a class with a method for each function that the component gives, an interface for each one that it wants, and the types of both. The layout of a value is the canonical ABI of the standard; the same rules as in src/WasmCore.Components/Values.cs, but known when the game is built.
use crate::fail;
use std::collections::{BTreeMap, HashMap, HashSet};
use wasmtime_environ::component::{ComponentTypes, InterfaceType as T, TypeFuncIndex, VariantInfo};

pub struct Outside { pub interface: String, pub name: String, pub ty: TypeFuncIndex, pub letters: String, pub done: bool }

pub struct Writer<'a> { types: &'a ComponentTypes, names: HashMap<T, String>, declared: BTreeMap<String, String>, helpers: BTreeMap<String, String> }

fn pascal(s: &str) -> String { s.split(['-', '_', '.', ':', '/']).filter(|p| !p.is_empty()).map(|p| p[..1].to_uppercase() + &p[1..]).collect() }

fn camel(s: &str) -> String {
    let p = pascal(s);
    let c = p[..1].to_lowercase() + &p[1..];
    // A name of the interface can be a word of C#.
    const WORDS: &str = " abstract as base bool break byte case catch char checked class const continue decimal default delegate do double else enum event explicit extern false finally fixed float for foreach goto if implicit in int interface internal is lock long namespace new null object operator out override params private protected public readonly ref return sbyte sealed short sizeof stackalloc static string struct switch this throw true try typeof uint ulong unchecked unsafe ushort using virtual void volatile while ";
    if WORDS.contains(&format!(" {c} ")) { format!("@{c}") } else { c }
}

/// Our own variables have these names.
fn parameter(s: &str) -> String { let c = camel(s); if ["r", "at", "to", "v", "result", "memory", "realloc"].contains(&c.as_str()) { c + "_" } else { c } }

/// Whether a text calls the function, and not one whose name only ends so or one of another object.
fn calls(text: &str, name: &str) -> bool { text.match_indices(&format!("{name}(")).any(|(i, _)| !text[..i].ends_with(|c: char| c.is_alphanumeric() || c == '.' || c == '_')) }

/// The interface of game:shop/host@1.0.0 is Host.
fn short(interface: &str) -> String { let s = interface.split('@').next().unwrap(); pascal(s.rsplit('/').next().unwrap()) }

impl<'a> Writer<'a> {
    pub fn new(types: &'a ComponentTypes, names: HashMap<T, String>) -> Self { Writer { types, names, declared: BTreeMap::new(), helpers: BTreeMap::new() } }

    fn size(&self, t: &T) -> u32 { self.types.canonical_abi(t).size32 }
    fn align(&self, t: &T) -> u32 { self.types.canonical_abi(t).align32 }
    fn flat(&self, t: &T) -> u32 { self.types.canonical_abi(t).flat_count(1000).unwrap_or(1000) as u32 }

    /// Offsets of the fields of a record, and its size.
    fn fields(&self, all: &[T]) -> (Vec<u32>, u32) {
        let (mut at, mut align, mut r) = (0u32, 1, vec![]);
        for t in all { let a = self.align(t); align = align.max(a); at = at.next_multiple_of(a); r.push(at); at += self.size(t); }
        (r, at.next_multiple_of(align))
    }

    fn is_value(&self, t: &T) -> bool { matches!(t, T::Bool | T::S8 | T::U8 | T::S16 | T::U16 | T::S32 | T::U32 | T::S64 | T::U64 | T::Float32 | T::Float64 | T::Char | T::Enum(_) | T::Flags(_)) }

    /// Whether it has a text or a list in it, whose length the module chooses.
    fn is_long(&self, t: &T) -> bool {
        let types = self.types;
        match *t {
            T::String | T::List(_) => true,
            T::Record(i) => types[i].fields.iter().any(|f| self.is_long(&f.ty)), T::Tuple(i) => types[i].types.iter().any(|t| self.is_long(t)),
            T::Variant(i) => types[i].cases.values().flatten().any(|t| self.is_long(t)), T::Option(i) => self.is_long(&types[i].ty),
            T::Result(i) => types[i].ok.iter().chain(&types[i].err).any(|t| self.is_long(t)),
            _ => false,
        }
    }

    /// The type in C#. Declares it when it has parts.
    fn name(&mut self, t: &T) -> String {
        let types = self.types;
        let given = |w: &Self, what: &str| pascal(w.names.get(t).unwrap_or_else(|| fail(&format!("a {what} without a name"))));
        match *t {
            T::Bool => "bool".into(), T::S8 => "sbyte".into(), T::U8 => "byte".into(), T::S16 => "short".into(), T::U16 => "ushort".into(), T::S32 | T::Char => "int".into(), T::U32 => "uint".into(),
            T::S64 => "long".into(), T::U64 => "ulong".into(), T::Float32 => "float".into(), T::Float64 => "double".into(), T::String => "string".into(),
            T::List(l) => { let n = self.name(&types[l].element); match n.find('[') { Some(i) => format!("{}[]{}", &n[..i], &n[i..]), None => n + "[]" } }
            T::Option(o) => { let its = types[o].ty; if let T::Option(_) = its { fail("an option in an option, which C# cannot tell apart") } let n = self.name(&its); if self.is_value(&its) { n + "?" } else { n } }
            T::Record(i) => { let n = given(self, "record"); let f: Vec<_> = types[i].fields.iter().map(|f| (pascal(&f.name), f.ty)).collect(); self.class(&n, f, ""); n }
            T::Tuple(i) => {
                let f: Vec<_> = types[i].types.iter().enumerate().map(|(i, t)| (format!("Item{}", i + 1), *t)).collect();
                let n = "TupleOf".to_string() + &f.iter().map(|(_, t)| self.word(t)).collect::<Vec<_>>().join("And");
                self.class(&n, f, ""); n
            }
            T::Variant(i) => {
                let n = given(self, "variant");
                let cases: Vec<_> = types[i].cases.iter().map(|(n, t)| (pascal(n), *t)).collect();
                let all = cases.iter().map(|c| c.0.clone()).collect::<Vec<_>>().join(", ");
                self.class(&n, cases.into_iter().filter_map(|(n, t)| t.map(|t| (n, t))).collect(), &format!("        public enum Cases {{ {all} }}\n\n        /// <summary>Which one it is. Only the field of the same name counts.</summary>\n        public Cases Case;\n"));
                n
            }
            T::Result(i) => {
                let n = format!("ResultOf{}Or{}", types[i].ok.map_or("Nothing".into(), |t| self.word(&t)), types[i].err.map_or("Nothing".into(), |t| self.word(&t)));
                self.class(&n, [("Ok", types[i].ok), ("Error", types[i].err)].into_iter().filter_map(|(n, t)| t.map(|t| (n.to_string(), t))).collect(), "        public bool IsOk;\n"); n
            }
            T::Enum(i) => { let n = given(self, "enum"); let all = types[i].names.iter().map(|n| pascal(n)).collect::<Vec<_>>().join(", "); self.declared.entry(n.clone()).or_insert(format!("    public enum {n} {{ {all} }}\n")); n }
            T::Flags(i) => {
                let n = given(self, "set of flags");
                let all = types[i].names.iter().enumerate().map(|(i, n)| format!("{} = 1u << {i}", pascal(n))).collect::<Vec<_>>().join(", ");
                self.declared.entry(n.clone()).or_insert(format!("    [Flags]\n    public enum {n} : uint {{ {all} }}\n")); n
            }
            T::Own(_) | T::Borrow(_) => fail("a resource between the game and the component"),
            T::Map(_) | T::FixedLengthList(_) => fail("a map or a list of a fixed length between the game and the component"),
            T::Future(_) | T::Stream(_) | T::ErrorContext(_) => fail("a stream, a future or an error context: async"),
        }
    }

    /// The type as a part of a name.
    fn word(&mut self, t: &T) -> String { pascal(&self.name(t).replace("[]", "List").replace('?', "Option")) }

    fn class(&mut self, name: &str, fields: Vec<(String, T)>, first: &str) {
        if self.declared.contains_key(name) { return }
        self.declared.insert(name.into(), String::new());
        let lines: String = fields.iter().map(|(n, t)| format!("        public {} {n};\n", self.name(t))).collect();
        self.declared.insert(name.into(), format!("    public sealed class {name}\n    {{\n{first}{lines}    }}\n"));
    }

    fn helper(&mut self, name: String, make: impl FnOnce(&mut Self) -> String) -> String {
        if !self.helpers.contains_key(&name) { self.helpers.insert(name.clone(), String::new()); let text = make(self); self.helpers.insert(name.clone(), text); }
        name
    }

    fn which(info: &VariantInfo, at: &str) -> String { match info.size.byte_size() { 1 => format!("Byte({at})"), 2 => format!("Short({at})"), _ => format!("memory.ReadInt({at})") } }
    fn put_which(info: &VariantInfo, at: &str, v: &str) -> String { match info.size.byte_size() { 1 => format!("PutByte({at}, {v});"), 2 => format!("PutShort({at}, {v});"), _ => format!("memory.WriteInt({at}, {v});") } }

    fn list(&mut self, element: T) -> String {
        let (n, size) = (self.name(&element), self.size(&element));
        let word = self.word(&element);
        self.helper(format!("{word}List"), |w| {
            if element == T::U8 { return "        byte[] ByteList(int at, int count)\n        {\n            Take(count, 1);\n            return memory.Read(at, count).ToArray();\n        }\n".into() }
            // An array of arrays has the new length first.
            let new = match n.find('[') { Some(i) => format!("{}[count]{}", &n[..i], &n[i..]), None => format!("{n}[count]") };
            let read = w.read(&element, "at");
            format!("        {n}[] {word}List(int at, int count)\n        {{\n            Take(count, {size} + 32);\n            memory.Read(at, count * {size});\n            var r = new {new};\n            for (int i = 0; i < count; i++, at += {size})\n                r[i] = {read};\n            return r;\n        }}\n")
        })
    }

    fn place(&mut self, element: T) -> String {
        let (n, size, align) = (self.name(&element), self.size(&element), self.align(&element));
        let word = self.word(&element);
        self.helper(format!("Place{word}List"), |w| {
            if element == T::U8 { return "        int PlaceByteList(byte[] all)\n        {\n            int at = Allocate(all.Length, 1);\n            memory.Write(at, all);\n            return at;\n        }\n".into() }
            let write = w.write(&element, "to", "one");
            format!("        int Place{word}List({n}[] all)\n        {{\n            int at = Allocate(checked(all.Length * {size}), {align}),\n                to = at;\n            foreach ({n} one in all)\n            {{\n                {write}\n                to += {size};\n            }}\n            return at;\n        }}\n")
        })
    }

    /// What stands at a place in memory, as an expression.
    fn read(&mut self, t: &T, at: &str) -> String {
        let types = self.types;
        match *t {
            T::Bool => format!("Byte({at}) != 0"), T::S8 => format!("(sbyte)Byte({at})"), T::U8 => format!("Byte({at})"), T::S16 => format!("(short)Short({at})"), T::U16 => format!("(ushort)Short({at})"),
            T::S32 => format!("memory.ReadInt({at})"), T::U32 => format!("(uint)memory.ReadInt({at})"), T::S64 => format!("Long({at})"), T::U64 => format!("(ulong)Long({at})"),
            T::Float32 => format!("Bits.Float(memory.ReadInt({at}))"), T::Float64 => format!("Bits.Double(Long({at}))"),
            T::String => format!("Text(memory.ReadInt({at}), memory.ReadInt({at} + 4))"),
            T::List(l) => format!("{}(memory.ReadInt({at}), memory.ReadInt({at} + 4))", self.list(types[l].element)),
            T::Enum(i) => format!("({})Which({}, {})", self.name(t), Self::which(&types[i].info, at), types[i].names.len()),
            T::Char => format!("Char(memory.ReadInt({at}))"),
            T::Flags(_) => format!("({}){}", self.name(t), match self.size(t) { 1 => format!("Byte({at})"), 2 => format!("(ushort)Short({at})"), _ => format!("(uint)memory.ReadInt({at})") }),
            T::Option(o) => { let n = self.name(t); let its = self.read(&types[o].ty, &format!("{at} + {}", types[o].info.payload_offset32)); format!("Which(Byte({at}), 2) == 0 ? ({n})null : {its}") }
            _ => format!("{}({at})", self.parts(t, "Read")),
        }
    }

    fn write(&mut self, t: &T, at: &str, v: &str) -> String {
        let types = self.types;
        match *t {
            T::Bool => format!("PutByte({at}, {v} ? 1 : 0);"), T::S8 | T::U8 => format!("PutByte({at}, {v});"), T::S16 | T::U16 => format!("PutShort({at}, {v});"),
            T::S32 | T::U32 | T::Char => format!("memory.WriteInt({at}, (int){v});"), T::S64 | T::U64 => format!("PutLong({at}, (long){v});"),
            T::Float32 => format!("memory.WriteInt({at}, (int)Bits.Of({v}));"), T::Float64 => format!("PutLong({at}, Bits.Of({v}));"),
            T::String => format!("PutText({at}, {v});"),
            T::List(l) => { let p = self.place(types[l].element); format!("memory.WriteInt({at}, {p}({v})); memory.WriteInt({at} + 4, {v}.Length);") }
            T::Enum(i) => Self::put_which(&types[i].info, at, &format!("(int){v}")),
            T::Flags(_) => match self.size(t) { 1 => format!("PutByte({at}, (int){v});"), 2 => format!("PutShort({at}, (int){v});"), _ => format!("memory.WriteInt({at}, (int){v});") },
            T::Option(o) => {
                let its = types[o].ty;
                let inner = self.write(&its, &format!("{at} + {}", types[o].info.payload_offset32), &if self.is_value(&its) { format!("{v}.Value") } else { v.into() });
                format!("PutByte({at}, {v} == null ? 0 : 1); if ({v} != null) {{ {inner} }}")
            }
            _ => format!("{}({at}, {v});", self.parts(t, "Put")),
        }
    }

    /// The same for registers r, from number i on. A register of any type is a long here, so what the cases of a variant have in common needs no care.
    fn take(&mut self, t: &T, i: &str) -> String {
        let types = self.types;
        match *t {
            T::Bool => format!("(int)r[{i}] != 0"), T::S64 => format!("r[{i}]"), T::Float32 => format!("Bits.Float(r[{i}])"), T::Float64 => format!("Bits.Double(r[{i}])"),
            T::S8 | T::U8 | T::S16 | T::U16 | T::S32 | T::U32 | T::U64 | T::Flags(_) => format!("({})r[{i}]", self.name(t)),
            T::Char => format!("Char((int)r[{i}])"), T::Enum(e) => format!("({})Which((int)r[{i}], {})", self.name(t), types[e].names.len()),
            T::String => format!("Text((int)r[{i}], (int)r[{i} + 1])"),
            T::List(l) => format!("{}((int)r[{i}], (int)r[{i} + 1])", self.list(types[l].element)),
            T::Option(o) => { let n = self.name(t); let its = self.take(&types[o].ty, &format!("{i} + 1")); format!("Which((int)r[{i}], 2) == 0 ? ({n})null : {its}") }
            _ => format!("{}(r, {i})", self.parts(t, "Take")),
        }
    }

    fn give(&mut self, t: &T, i: &str, v: &str) -> String {
        let types = self.types;
        match *t {
            T::Bool => format!("r[{i}] = {v} ? 1 : 0;"), T::Float32 | T::Float64 => format!("r[{i}] = Bits.Of({v});"),
            T::S8 | T::U8 | T::S16 | T::U16 | T::S32 | T::U32 | T::S64 | T::Char => format!("r[{i}] = {v};"), T::U64 | T::Enum(_) | T::Flags(_) => format!("r[{i}] = (long){v};"),
            T::String => format!("r[{i}] = Place({v}, out int n{0}); r[{i} + 1] = n{0};", i.replace([' ', '+'], "_")),
            T::List(l) => { let p = self.place(types[l].element); format!("r[{i}] = {p}({v}); r[{i} + 1] = {v}.Length;") }
            T::Option(o) => { let its = types[o].ty; let inner = self.give(&its, &format!("{i} + 1"), &if self.is_value(&its) { format!("{v}.Value") } else { v.into() }); format!("r[{i}] = {v} == null ? 0 : 1; if ({v} != null) {{ {inner} }}") }
            _ => format!("{}(r, {i}, {v});", self.parts(t, "Give")),
        }
    }

    /// A function for a type with parts: Read, Put, Take or Give.
    fn parts(&mut self, t: &T, how: &str) -> String {
        let types = self.types;
        let n = self.name(t);
        let head = match how { "Read" => format!("{n} Read{n}(int at)"), "Put" => format!("void Put{n}(int at, {n} v)"), "Take" => format!("{n} Take{n}(long[] r, int i)"), _ => format!("void Give{n}(long[] r, int i, {n} v)") };
        let one = |w: &mut Self, t: &T, at: u32, reg: u32, field: &str| match how {
            "Read" => format!("v.{field} = {};", w.read(t, &format!("at + {at}"))), "Put" => w.write(t, &format!("at + {at}"), &format!("v.{field}")),
            "Take" => format!("v.{field} = {};", w.take(t, &format!("i + {reg}"))), _ => w.give(t, &format!("i + {reg}"), &format!("v.{field}")),
        };
        let reads = how == "Read" || how == "Take";
        self.helper(format!("{how}{n}"), |w| {
            let mut lines = vec![];
            if reads { lines.push(format!("var v = new {n}();")) }
            let record = match *t { T::Record(i) => Some(types[i].fields.iter().map(|f| (pascal(&f.name), f.ty)).collect::<Vec<_>>()), T::Tuple(i) => Some(types[i].types.iter().enumerate().map(|(i, t)| (format!("Item{}", i + 1), *t)).collect()), _ => None };
            if let Some(f) = record {
                let at = w.fields(&f.iter().map(|f| f.1).collect::<Vec<_>>()).0;
                let mut reg = 0;
                for (k, (field, t)) in f.iter().enumerate() { let l = one(w, t, at[k], reg, field); lines.push(l); reg += w.flat(t); }
            } else {
                let (info, cases, is_result) = match *t {
                    T::Variant(i) => (types[i].info.clone(), types[i].cases.iter().map(|(n, t)| (pascal(n), *t)).collect::<Vec<_>>(), false),
                    T::Result(i) => (types[i].info.clone(), vec![("Ok".into(), types[i].ok), ("Error".into(), types[i].err)], true),
                    _ => unreachable!(),
                };
                let number = if is_result { "v.IsOk ? 0 : 1".to_string() } else { "(int)v.Case".to_string() };
                match how {
                    "Read" | "Take" => { let from = if how == "Read" { Self::which(&info, "at") } else { "(int)r[i]".into() }; lines.push(if is_result { format!("v.IsOk = Which({from}, 2) == 0;") } else { format!("v.Case = ({n}.Cases)Which({from}, {});", cases.len()) }) }
                    "Put" => lines.push(Self::put_which(&info, "at", &number)),
                    _ => lines.push(format!("r[i] = {number};")),
                }
                for (field, t) in cases { if let Some(t) = t {
                    let l = one(w, &t, info.payload_offset32, 1, &field);
                    let is = if is_result { if field == "Ok" { "v.IsOk".to_string() } else { "!v.IsOk".to_string() } } else { format!("v.Case == {n}.Cases.{field}") };
                    lines.push(format!("if ({is}) {{ {l} }}"));
                } }
            }
            if reads { lines.push("return v;".into()) }
            format!("        {head}\n        {{\n{}        }}\n", lines.iter().map(|l| format!("            {l}\n")).collect::<String>())
        })
    }

    pub fn write_all(mut self, class: &str, source: &str, wants: &[Outside], gives: &[Outside]) -> String {
        let (mut fields, mut start, mut methods, mut interfaces) = (String::new(), String::new(), String::new(), BTreeMap::<String, String>::new());
        for f in wants {
            let i = format!("I{}", if f.interface.is_empty() { "Game".into() } else { short(&f.interface) });
            let t = &self.types[f.ty];
            if t.async_ { fail(&format!("{} is async", f.name)) }
            let params: Vec<T> = self.types[t.params].types.iter().copied().collect();
            let result = self.types[t.results].types.first().copied();
            let names: Vec<String> = t.param_names.iter().map(|n| parameter(n)).collect();
            let takes = params.iter().zip(&names).map(|(t, n)| format!("{} {n}", self.name(t))).collect::<Vec<_>>().join(", ");
            let gives_ = result.map_or("void".into(), |t| self.name(&t));
            *interfaces.entry(i.clone()).or_default() += &format!("        {gives_} {}({takes});\n", pascal(&f.name));
            let flats: u32 = params.iter().map(|t| self.flat(t)).sum();
            let (mut reg, at) = (0, self.fields(&params).0);
            let mut arguments = vec![];
            for (k, t) in params.iter().enumerate() { arguments.push(if flats <= 16 { self.take(t, &reg.to_string()) } else { self.read(t, &format!("(int)r[0] + {}", at[k])) }); reg += self.flat(t); }
            let count = f.letters.find(':').unwrap();
            let call = format!("{}.{}({})", camel(&i[1..]), pascal(&f.name), arguments.join(", "));
            let body = match result {
                None => format!("{call};\n                    return 0;"),
                Some(t) if self.flat(&t) <= 1 => format!("{gives_} v = {call};\n                    {}\n                    return r[0];", self.give(&t, "0", "v")),
                Some(t) => format!("{gives_} v = {call};\n                    {}\n                    return 0;", self.write(&t, &format!("(int)r[{}]", count - 1), "v")),
            };
            let begin = if params.iter().any(|t| self.is_long(t)) { "taken = 0;\n                    " } else { "" };
            start += &format!("                .Add(\"{}\", \"{}\", \"{}\", c =>\n                {{\n                    long[] r = Registers(c, {});\n                    {begin}{body}\n                }})\n", f.interface, f.name, f.letters, count);
        }
        let mut used = HashSet::new();
        let mut finds = String::new();
        for f in gives {
            let t = &self.types[f.ty];
            if t.async_ { fail(&format!("{} is async", f.name)) }
            let mut method = pascal(&f.name);
            if !used.insert(method.clone()) || method == class { method = short(&f.interface) + &method; used.insert(method.clone()); }
            let field = format!("f{method}");
            let export = if f.interface.is_empty() { f.name.clone() } else { format!("{}#{}", f.interface, f.name) };
            fields += &format!("        readonly Function {field}{};\n", if f.done { format!(", {field}Done") } else { String::new() });
            finds += &format!("            {field} = one.Function(\"{export}\");\n");
            if f.done { finds += &format!("            {field}Done = one.Function(\"cabi_post_{export}\");\n") }
            let params: Vec<T> = self.types[t.params].types.iter().copied().collect();
            let result = self.types[t.results].types.first().copied();
            let names: Vec<String> = t.param_names.iter().map(|n| parameter(n)).collect();
            let takes = params.iter().zip(&names).map(|(t, n)| format!("{} {n}", self.name(t))).collect::<Vec<_>>().join(", ");
            let gives_ = result.map_or("void".into(), |t| self.name(&t));
            let flats: u32 = params.iter().map(|t| self.flat(t)).sum();
            let (offsets, size) = self.fields(&params);
            let mut lines = vec![];
            if flats <= 16 {
                lines.push(format!("var r = new long[{flats}];"));
                let mut reg = 0;
                for (t, n) in params.iter().zip(&names) { let l = self.give(t, &reg.to_string(), n); lines.push(l); reg += self.flat(t); }
            } else {
                let align = params.iter().map(|t| self.align(t)).max().unwrap();
                lines.push(format!("int to = Allocate({size}, {align});"));
                for (k, (t, n)) in params.iter().zip(&names).enumerate() { let l = self.write(t, &format!("to + {}", offsets[k]), n); lines.push(l); }
                lines.push("var r = new long[] { to };".into());
            }
            match result {
                None => { lines.push(format!("{field}.Call(r);")); if f.done { lines.push(format!("{field}Done.Call();")) } }
                Some(t) => {
                    lines.push(format!("long result = {field}.Call(r);"));
                    if self.is_long(&t) { lines.push("taken = 0;".into()) }
                    let v = if self.flat(&t) <= 1 { lines.push("r = new[] { result };".into()); self.take(&t, "0") } else { lines.push("int at = (int)result;".into()); self.read(&t, "at") };
                    if f.done { lines.push(format!("{gives_} v = {v};")); lines.push(format!("{field}Done.Call(result);")); lines.push("return v;".into()) } else { lines.push(format!("return {v};")) }
                }
            }
            methods += &format!("\n        public {gives_} {method}({takes})\n        {{\n{}        }}\n", lines.iter().map(|l| format!("            {l}\n")).collect::<String>());
        }
        let hosts = interfaces.keys().map(|i| format!(", {i} {}", camel(&i[1..]))).collect::<String>();
        let interfaces: String = interfaces.iter().map(|(i, l)| format!("    /// <summary>What the module wants from the game.</summary>\n    public interface {i}\n    {{\n{l}    }}\n\n")).collect();
        let declared = self.declared.values().cloned().collect::<Vec<_>>().join("\n");
        // Only the small functions that something calls.
        let body: String = methods.clone() + &start + &self.helpers.values().cloned().collect::<Vec<_>>().join("\n");
        let mut small = String::new();
        let mut known = body.clone();
        for (name, text) in SMALL { if calls(&known, name) { small += "\n"; small += text; known += text; } }
        let helpers = self.helpers.values().map(|h| format!("\n{h}")).collect::<String>();
        let (realloc, find) = if calls(&known, "Allocate") { ("        Function realloc;\n", "            realloc = one.Function(\"cabi_realloc\");\n") } else { ("", "") };
        let taken = if calls(&known, "Take") { "        long taken;\n" } else { "" };
        let using = if known.contains("Encoding.") { "using System.Text;\n" } else { "" };
        let start = if start.is_empty() { String::new() } else { format!("            imports\n{};\n", start.trim_end()) };
        format!("// Made by tools/join-component from {source}. Do not change it: make it again.\nusing System;\n{using}using WasmCore;\n\nnamespace {class}Plugin\n{{\n{interfaces}{declared}\n    /// <summary>The module, for the game. After a <see cref=\"WasmTrap\"/> take a new one.</summary>\n    public sealed class {class}\n    {{\n        public readonly Instance Instance;\n        Memory memory;\n{realloc}{taken}{fields}\n        /// <param name=\"imports\">What else the module may use, such as what <see cref=\"Services.AddTo\"/> gives. This adds to it. Null: nothing.</param>\n        public {class}(byte[] file, Imports imports{hosts})\n        {{\n            imports = imports ?? new Imports();\n{start}            Instance one = Instance = new Instance(new Module(file), imports);\n            memory = one.Memory;\n{find}{finds}        }}\n{methods}{small}{helpers}    }}\n}}\n")
    }
}

const SMALL: [(&str, &str); 14] = [
    ("Registers", "        long[] Registers(Call c, int count)\n        {\n            memory = c.Memory;\n            var r = new long[Math.Max(1, count)];\n            for (int i = 0; i < count; i++)\n                r[i] = c.Long(i);\n            return r;\n        }\n"),
    ("PutText", "        void PutText(int at, string text)\n        {\n            memory.WriteInt(at, Place(text, out int length));\n            memory.WriteInt(at + 4, length);\n        }\n"),
    ("Place", "        int Place(string text, out int length)\n        {\n            byte[] bytes = Encoding.UTF8.GetBytes(text);\n            int at = Allocate(length = bytes.Length, 1);\n            memory.Write(at, bytes);\n            return at;\n        }\n"),
    ("Allocate", "        int Allocate(int size, int align)\n        {\n            realloc = realloc ?? Instance.Function(\"cabi_realloc\");\n            return (int)realloc.Call(0, 0, align, size);\n        }\n"),
    ("Text", "        string Text(int at, int length)\n        {\n            Take(length, 1);\n            return memory.Text(at, length);\n        }\n"),
    ("Take", "        // The module chooses lengths, and many lists can lie in the same place: 64 MB for one value.\n        void Take(int count, int size)\n        {\n            taken += (long)(uint)count * size;\n            if (taken > 64 << 20)\n                throw new WasmTrap(TrapKind.Limit, \"too much memory: a value of the module\");\n        }\n"),
    ("Which", "        static int Which(int v, int count)\n        {\n            if ((uint)v >= count)\n                throw new WasmTrap(TrapKind.Trap, \"a value of the module has no such case\");\n            return v;\n        }\n"),
    ("Char", "        static int Char(int v)\n        {\n            if ((uint)v > 0x10FFFF || v >> 11 == 0x1B)\n                throw new WasmTrap(TrapKind.Trap, \"a value of the module is no character\");\n            return v;\n        }\n"),
    ("Byte", "        byte Byte(int at)\n        {\n            return memory.Read(at, 1)[0];\n        }\n"),
    ("PutByte", "        void PutByte(int at, int v)\n        {\n            memory.Write(at, new[] { (byte)v });\n        }\n"),
    ("Short", "        int Short(int at)\n        {\n            ReadOnlySpan<byte> b = memory.Read(at, 2);\n            return b[0] | b[1] << 8;\n        }\n"),
    ("PutShort", "        void PutShort(int at, int v)\n        {\n            memory.Write(at, new[] { (byte)v, (byte)(v >> 8) });\n        }\n"),
    ("Long", "        long Long(int at)\n        {\n            return (uint)memory.ReadInt(at) | (long)memory.ReadInt(at + 4) << 32;\n        }\n"),
    ("PutLong", "        void PutLong(int at, long v)\n        {\n            memory.WriteInt(at, (int)v);\n            memory.WriteInt(at + 4, (int)(v >> 32));\n        }\n"),
];
