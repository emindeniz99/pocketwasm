// What it takes to pass values between C# and a plugin in ten ways, for formats.sh: a number, a text, and a list of ten records each way.
// The guests are formats.c and formats/. The C# side of each format is what a generator would write for these four functions: no tree of values, no reflection, one buffer for all calls. The libraries for C# are larger, see formats.sh.
// Each side reads every field, and both compare what they saw.
// A define for each part, for the sizes: WITH_JSON, WITH_MESSAGEPACK, WITH_CBOR, WITH_PROTOBUF, WITH_FLATBUFFERS, WITH_BYTES, WITH_HANDLES.
using System;
using System.Buffers.Binary;
using System.Buffers.Text;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using PocketWasm;

[Guest]
public partial struct Row
{
    public string Name;
    public int Price;
    public double Weight;
}

[Guest("b")]
public sealed partial class Border
{
    public readonly Row[] Ten = new Row[10];

    public Border()
    {
        for (int i = 0; i < 10; i++)
            Ten[i] = new Row
            {
                Name = "thing " + i,
                Price = i * 100,
                Weight = i + 0.5,
            };
    }

    public double Add(double a, double b) => a + b;

    public string Say(string text) => text;

    public Row[] Rows() => Ten;

    public int Count(Row[] rows)
    {
        if (rows[9].Name != "hello w" || rows[9].Price != 900 || rows[9].Weight != 9.5)
            throw new Exception("another row came");
        return rows.Length;
    }
}

[Guest]
public partial struct Spot
{
    public float X,
        Y,
        Z;
}

[GuestExports("places")]
public sealed partial class Places
{
    public partial Spot[] All(int frame);
}

// The bytes of an answer.
sealed class Out
{
    public readonly byte[] B = new byte[4096];
    public int At;

    public void Byte(int x)
    {
        B[At++] = (byte)x;
    }

    public void Text(string s)
    {
        At += Encoding.UTF8.GetBytes(s, 0, s.Length, B, At);
    }

    public void Int(int x)
    {
        BinaryPrimitives.WriteInt32LittleEndian(B.AsSpan(At), x);
        At += 4;
    }

    public void Double(double x)
    {
        BinaryPrimitives.WriteInt64LittleEndian(B.AsSpan(At), BitConverter.DoubleToInt64Bits(x));
        At += 8;
    }

    public void BigDouble(double x)
    {
        BinaryPrimitives.WriteInt64BigEndian(B.AsSpan(At), BitConverter.DoubleToInt64Bits(x));
        At += 8;
    }
}

// The bytes of a question.
ref struct In
{
    public ReadOnlySpan<byte> B;
    public int At;

    public int Byte()
    {
        return B[At++];
    }

    public int Int()
    {
        At += 4;
        return BinaryPrimitives.ReadInt32LittleEndian(B.Slice(At - 4));
    }

    public double Double()
    {
        At += 8;
        return BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(B.Slice(At - 8)));
    }

    public double BigDouble()
    {
        At += 8;
        return BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64BigEndian(B.Slice(At - 8)));
    }

    public string Text(int length)
    {
        At += length;
        return Encoding.UTF8.GetString(B.Slice(At - length, length));
    }

    public ReadOnlySpan<byte> Part(int length)
    {
        At += length;
        return B.Slice(At - length, length);
    }

    public static bool Same(ReadOnlySpan<byte> a, string name)
    {
        if (a.Length != name.Length)
            return false;
        for (int i = 0; i < name.Length; i++)
            if (a[i] != name[i])
                return false;
        return true;
    }
}

// One function for everything: a number for what is called, and bytes.
abstract class Door
{
    protected readonly Border border = new Border();
    protected readonly Out o = new Out();

    public Imports Imports()
    {
        return new Imports().Add(
            "game",
            "call",
            "iiiii:i",
            c =>
            {
                o.At = 0;
                var i = new In { B = c.Memory.Read(c.Int(1), c.Int(2)) };
                Called(c.Int(0), ref i);
                if (o.At > c.Int(4))
                    throw new WasmTrap(TrapKind.Trap, "too long");
                c.Memory.Write(c.Int(3), new ReadOnlySpan<byte>(o.B, 0, o.At));
                return o.At;
            }
        );
    }

    protected abstract void Called(int function, ref In i);
}

#if WITH_BYTES
// Numbers as they are, a text after its length, a record after its length.
sealed class PlainBytes : Door
{
    protected override void Called(int function, ref In i)
    {
        if (function == 0)
            o.Double(border.Add(i.Double(), i.Double()));
        else if (function == 1)
            Put(border.Say(i.Text(i.Int())));
        else if (function == 2)
        {
            Row[] rows = border.Rows();
            o.Int(rows.Length);
            foreach (Row r in rows)
            {
                int from = o.At;
                o.At += 4;
                Put(r.Name);
                o.Int(r.Price);
                o.Double(r.Weight);
                BinaryPrimitives.WriteInt32LittleEndian(o.B.AsSpan(from), o.At - from - 4);
            }
        }
        else
        {
            var rows = new Row[Math.Min(i.Int(), i.B.Length)];
            for (int k = 0; k < rows.Length; k++)
            {
                int end = i.Int();
                end += i.At;
                rows[k].Name = i.Text(i.Int());
                rows[k].Price = i.Int();
                rows[k].Weight = i.Double();
                i.At = end;
            }
            o.Int(border.Count(rows));
        }
    }

    void Put(string s)
    {
        int from = o.At;
        o.At += 4;
        o.Text(s);
        BinaryPrimitives.WriteInt32LittleEndian(o.B.AsSpan(from), o.At - from - 4);
    }
}
#endif

#if WITH_JSON
sealed class Json : Door
{
    protected override void Called(int function, ref In i)
    {
        if (function == 0)
        {
            Need(ref i, '[');
            double a = Number(ref i);
            Need(ref i, ',');
            Put(border.Add(a, Number(ref i)));
        }
        else if (function == 1)
            Put(border.Say(Text(ref i)));
        else if (function == 2)
        {
            Row[] rows = border.Rows();
            o.Byte('[');
            for (int k = 0; k < rows.Length; k++)
            {
                o.Text(k == 0 ? "{\"name\":" : ",{\"name\":");
                Put(rows[k].Name);
                o.Text(",\"price\":");
                Utf8Formatter.TryFormat(rows[k].Price, o.B.AsSpan(o.At), out int n);
                o.At += n;
                o.Text(",\"weight\":");
                Put(rows[k].Weight);
                o.Byte('}');
            }
            o.Byte(']');
        }
        else
        {
            var rows = new Row[4];
            int count = 0;
            Need(ref i, '[');
            for (; !Is(ref i, ']'); Is(ref i, ','))
            {
                if (count == rows.Length)
                    Array.Resize(ref rows, count * 2);
                Need(ref i, '{');
                for (; !Is(ref i, '}'); Is(ref i, ','))
                {
                    Need(ref i, '"');
                    int from = i.At;
                    while (i.Byte() != '"') { }
                    ReadOnlySpan<byte> name = i.B.Slice(from, i.At - 1 - from);
                    Need(ref i, ':');
                    if (In.Same(name, "name"))
                        rows[count].Name = Text(ref i);
                    else if (In.Same(name, "price"))
                        rows[count].Price = (int)Number(ref i);
                    else if (In.Same(name, "weight"))
                        rows[count].Weight = Number(ref i);
                    else
                        throw new FormatException("a generator writes here how to skip a value");
                }
                count++;
            }
            Array.Resize(ref rows, count);
            Put(border.Count(rows));
        }
    }

    static bool Is(ref In i, char c)
    {
        if (i.B[i.At] != c)
            return false;
        i.At++;
        return true;
    }

    static void Need(ref In i, char c)
    {
        if (i.Byte() != c)
            throw new FormatException();
    }

    static double Number(ref In i)
    {
        if (!Utf8Parser.TryParse(i.B.Slice(i.At), out double x, out int used))
            throw new FormatException();
        i.At += used;
        return x;
    }

    static string Text(ref In i)
    {
        Need(ref i, '"');
        int from = i.At;
        while (i.B[i.At] != '"')
            if (i.Byte() == '\\')
                throw new FormatException("a generator writes here how to read an escape");
        i.At++;
        return Encoding.UTF8.GetString(i.B.Slice(from, i.At - 1 - from));
    }

    void Put(double x)
    {
        if (!Utf8Formatter.TryFormat(x, o.B.AsSpan(o.At), out int n))
            throw new FormatException();
        o.At += n;
    }

    void Put(string s)
    {
        o.Byte('"');
        foreach (char c in s)
            if (c == '"' || c == '\\' || c < ' ')
            {
                o.Text("\\u00");
                o.Byte("0123456789abcdef"[c >> 4]);
                o.Byte("0123456789abcdef"[c & 15]);
            }
            else if (c < 128)
                o.Byte(c);
            else
                throw new FormatException("a generator writes here UTF-8");
        o.Byte('"');
    }
}
#endif

#if WITH_MESSAGEPACK
sealed class MessagePack : Door
{
    protected override void Called(int function, ref In i)
    {
        if (function == 0)
        {
            Need(i.Byte() == 0x92);
            Put(border.Add(Number(ref i), Number(ref i)));
        }
        else if (function == 1)
            Put(border.Say(Encoding.UTF8.GetString(Text(ref i))));
        else if (function == 2)
        {
            Row[] rows = border.Rows();
            List(rows.Length, 0x90, 0xdc);
            foreach (Row r in rows)
            {
                List(3, 0x80, 0xde);
                Put("name");
                Put(r.Name);
                Put("price");
                Put(r.Price);
                Put("weight");
                Put(r.Weight);
            }
        }
        else
        {
            var rows = new Row[Math.Min(List(ref i, 0x90, 0xdc), i.B.Length)];
            for (int k = 0; k < rows.Length; k++)
                for (int fields = List(ref i, 0x80, 0xde); fields > 0; fields--)
                {
                    ReadOnlySpan<byte> name = Text(ref i);
                    if (In.Same(name, "name"))
                        rows[k].Name = Encoding.UTF8.GetString(Text(ref i));
                    else if (In.Same(name, "price"))
                        rows[k].Price = (int)Number(ref i);
                    else if (In.Same(name, "weight"))
                        rows[k].Weight = Number(ref i);
                    else
                        throw new FormatException("a generator writes here how to skip a value");
                }
            Put(border.Count(rows));
        }
    }

    static void Need(bool good)
    {
        if (!good)
            throw new FormatException();
    }

    static int Big(ref In i, int bytes)
    {
        int x = 0;
        for (; bytes > 0; bytes--)
            x = x << 8 | i.Byte();
        return x;
    }

    static int List(ref In i, int small, int large)
    {
        int c = i.Byte();
        if ((c & 0xf0) == small)
            return c & 15;
        Need(c == large);
        return Big(ref i, 2);
    }

    static ReadOnlySpan<byte> Text(ref In i)
    {
        int c = i.Byte();
        if ((c & 0xe0) == 0xa0)
            return i.Part(c & 31);
        Need(c >= 0xd9 && c <= 0xdb);
        return i.Part(Big(ref i, 1 << c - 0xd9));
    }

    static double Number(ref In i)
    {
        int c = i.Byte();
        if (c < 128 || c >= 0xe0)
            return (sbyte)c;
        switch (c)
        {
            case 0xca:
                return BitConverter.Int32BitsToSingle(Big(ref i, 4));
            case 0xcb:
                return i.BigDouble();
            case 0xcc:
                return Big(ref i, 1);
            case 0xcd:
                return Big(ref i, 2);
            case 0xce:
                return (uint)Big(ref i, 4);
            case 0xd0:
                return (sbyte)Big(ref i, 1);
            case 0xd1:
                return (short)Big(ref i, 2);
            case 0xd2:
                return Big(ref i, 4);
            default:
                throw new FormatException();
        }
    }

    void List(int count, int small, int large)
    {
        if (count < 16)
            o.Byte(small | count);
        else
            Big(large, count, 2);
    }

    void Big(int type, int x, int bytes)
    {
        o.Byte(type);
        while (--bytes >= 0)
            o.Byte(x >> 8 * bytes);
    }

    void Put(double x)
    {
        o.Byte(0xcb);
        o.BigDouble(x);
    }

    void Put(int x)
    {
        if (x >= -32 && x < 128)
            o.Byte(x);
        else if (x == (short)x)
            Big(0xd1, x, 2);
        else
            Big(0xd2, x, 4);
    }

    void Put(string s)
    {
        int n = Encoding.UTF8.GetByteCount(s);
        if (n < 32)
            o.Byte(0xa0 | n);
        else
            Big(0xda, n, 2);
        o.Text(s);
    }
}
#endif

#if WITH_CBOR
sealed class Cbor : Door
{
    protected override void Called(int function, ref In i)
    {
        if (function == 0)
        {
            Head(ref i, 4);
            Put(border.Add(Number(ref i), Number(ref i)));
        }
        else if (function == 1)
            Put(border.Say(i.Text(Head(ref i, 3))));
        else if (function == 2)
        {
            Row[] rows = border.Rows();
            Head(4, rows.Length);
            foreach (Row r in rows)
            {
                Head(5, 3);
                Put("name");
                Put(r.Name);
                Put("price");
                Put(r.Price);
                Put("weight");
                Put(r.Weight);
            }
        }
        else
        {
            var rows = new Row[Math.Min(Head(ref i, 4), i.B.Length)];
            for (int k = 0; k < rows.Length; k++)
                for (int fields = Head(ref i, 5); fields > 0; fields--)
                {
                    ReadOnlySpan<byte> name = i.Part(Head(ref i, 3));
                    if (In.Same(name, "name"))
                        rows[k].Name = i.Text(Head(ref i, 3));
                    else if (In.Same(name, "price"))
                        rows[k].Price = (int)Number(ref i);
                    else if (In.Same(name, "weight"))
                        rows[k].Weight = Number(ref i);
                    else
                        throw new FormatException("a generator writes here how to skip a value");
                }
            Put(border.Count(rows));
        }
    }

    static int Size(ref In i, int c)
    {
        c &= 31;
        if (c < 24)
            return c;
        if (c > 26)
            throw new FormatException();
        int x = 0;
        for (int n = 1 << c - 24; n > 0; n--)
            x = x << 8 | i.Byte();
        return x;
    }

    static int Head(ref In i, int major)
    {
        int c = i.Byte();
        if (c >> 5 != major)
            throw new FormatException();
        return Size(ref i, c);
    }

    static double Number(ref In i)
    {
        int c = i.Byte();
        if (c == 0xfb)
            return i.BigDouble();
        int x = Size(ref i, c);
        if (c == 0xfa)
            return BitConverter.Int32BitsToSingle(x);
        if (c == 0xf9)
        {
            int e = x >> 10 & 31;
            double v = e == 0 ? (x & 1023) * Math.Pow(2, -24) : e == 31 ? ((x & 1023) == 0 ? double.PositiveInfinity : double.NaN) : BitConverter.Int64BitsToDouble((long)(e + 1008) << 52 | (long)(x & 1023) << 42);
            return x >> 15 == 0 ? v : -v;
        }
        return c >> 5 == 0 ? (uint)x
            : c >> 5 == 1 ? -1.0 - (uint)x
            : throw new FormatException();
    }

    void Head(int major, int x)
    {
        int size = x < 24 ? 0 : x < 256 ? 1 : x < 65536 ? 2 : 4;
        o.Byte(major << 5 | (size == 0 ? x : size == 4 ? 26 : 23 + size));
        while (--size >= 0)
            o.Byte(x >> 8 * size);
    }

    void Put(double x)
    {
        o.Byte(0xfb);
        o.BigDouble(x);
    }

    void Put(int x)
    {
        if (x < 0)
            Head(1, ~x);
        else
            Head(0, x);
    }

    void Put(string s)
    {
        Head(3, Encoding.UTF8.GetByteCount(s));
        o.Text(s);
    }
}
#endif

#if WITH_PROTOBUF
sealed class Protobuf : Door
{
    protected override void Called(int function, ref In i)
    {
        int tag;
        if (function == 0)
        {
            double a = 0,
                b = 0;
            while (i.At < i.B.Length)
                if ((tag = Number(ref i)) == 9)
                    a = i.Double();
                else if (tag == 17)
                    b = i.Double();
                else
                    Skip(ref i, tag);
            o.Byte(9);
            o.Double(border.Add(a, b));
        }
        else if (function == 1)
        {
            string text = "";
            while (i.At < i.B.Length)
                if ((tag = Number(ref i)) == 10)
                    text = i.Text(Number(ref i));
                else
                    Skip(ref i, tag);
            Put(10, border.Say(text));
        }
        else if (function == 2)
            foreach (Row r in border.Rows())
            {
                Number(10);
                Number(1 + Size(Encoding.UTF8.GetByteCount(r.Name)) + Encoding.UTF8.GetByteCount(r.Name) + 1 + Size(r.Price) + 9);
                Put(10, r.Name);
                Number(16);
                Number(r.Price);
                Number(25);
                o.Double(r.Weight);
            }
        else
        {
            var rows = new Row[4];
            int count = 0;
            while (i.At < i.B.Length)
                if ((tag = Number(ref i)) == 10)
                {
                    if (count == rows.Length)
                        Array.Resize(ref rows, count * 2);
                    var one = new In { B = i.Part(Number(ref i)) };
                    while (one.At < one.B.Length)
                        if ((tag = Number(ref one)) == 10)
                            rows[count].Name = one.Text(Number(ref one));
                        else if (tag == 16)
                            rows[count].Price = Number(ref one);
                        else if (tag == 25)
                            rows[count].Weight = one.Double();
                        else
                            Skip(ref one, tag);
                    count++;
                }
                else
                    Skip(ref i, tag);
            Array.Resize(ref rows, count);
            o.Byte(8);
            Number(border.Count(rows));
        }
    }

    static int Number(ref In i)
    {
        long x = 0;
        for (int shift = 0; ; shift += 7)
        {
            int b = i.Byte();
            x |= (long)(b & 127) << shift;
            if (b < 128)
                return (int)x;
        }
    }

    static void Skip(ref In i, int tag)
    {
        switch (tag & 7)
        {
            case 0:
                Number(ref i);
                break;
            case 1:
                i.Part(8);
                break;
            case 2:
                i.Part(Number(ref i));
                break;
            case 5:
                i.Part(4);
                break;
            default:
                throw new FormatException();
        }
    }

    static int Size(int x)
    {
        int n = 1;
        for (ulong v = (ulong)x; v > 127; v >>= 7)
            n++;
        return n;
    }

    void Number(int x)
    {
        ulong v = (ulong)x;
        for (; v > 127; v >>= 7)
            o.Byte((int)v | 128);
        o.Byte((int)v);
    }

    void Put(int tag, string s)
    {
        Number(tag);
        Number(Encoding.UTF8.GetByteCount(s));
        o.Text(s);
    }
}
#endif

#if WITH_FLATBUFFERS
// A place in the bytes, as the library has it. C# makes no copy of a list: it reads the fields where they are.
readonly ref struct Table
{
    readonly ReadOnlySpan<byte> b;
    readonly int at,
        types;

    public Table(ReadOnlySpan<byte> b, int at)
    {
        this.b = b;
        this.at = at;
        types = at - I(b, at);
    }

    static int I(ReadOnlySpan<byte> b, int at)
    {
        return BinaryPrimitives.ReadInt32LittleEndian(b.Slice(at));
    }

    public static Table Root(ReadOnlySpan<byte> b)
    {
        return new Table(b, I(b, 0));
    }

    int Field(int slot)
    {
        int o = slot < BinaryPrimitives.ReadUInt16LittleEndian(b.Slice(types)) ? BinaryPrimitives.ReadUInt16LittleEndian(b.Slice(types + slot)) : 0;
        return o == 0 ? 0 : at + o;
    }

    public double Double(int slot)
    {
        int f = Field(slot);
        return f == 0 ? 0 : BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(b.Slice(f)));
    }

    public int Int(int slot)
    {
        int f = Field(slot);
        return f == 0 ? 0 : I(b, f);
    }

    public ReadOnlySpan<byte> Text(int slot)
    {
        int f = Field(slot);
        if (f == 0)
            return default;
        f += I(b, f);
        return b.Slice(f + 4, I(b, f));
    }

    public int Length(int slot)
    {
        int f = Field(slot);
        return f == 0 ? 0 : I(b, f + I(b, f));
    }

    public Table Item(int slot, int i)
    {
        int f = Field(slot);
        f += I(b, f) + 4 + 4 * i;
        return new Table(b, f + I(b, f));
    }
}

sealed class FlatBuffers : Door
{
    public bool InPlace;

    protected override void Called(int function, ref In i)
    {
        if (function == 0)
        {
            Table t = Table.Root(i.B);
            Start(6, 16, 8, 0);
            o.Double(border.Add(t.Double(4), t.Double(6)));
        }
        else if (function == 1)
        {
            string s = border.Say(Encoding.UTF8.GetString(Table.Root(i.B).Text(4)));
            Start(6, 8, 4, 0);
            o.Int(4);
            Text(s);
        }
        else if (function == 2)
        {
            Row[] rows = border.Rows();
            // The offset of the root, the types of a row and of the answer, the answer, its list.
            o.Int(20);
            Short(10);
            Short(24);
            Short(4);
            Short(8);
            Short(16);
            Short(6);
            Short(8);
            Short(4);
            o.Int(6);
            o.Int(4);
            o.Int(rows.Length);
            int list = o.At,
                first = list + 4 * rows.Length + 7 & ~7;
            for (int k = 0; k < rows.Length; k++)
                o.Int(first + 24 * k - o.At);
            o.At = first + 24 * rows.Length;
            for (int k = 0; k < rows.Length; k++)
            {
                int text = o.At,
                    row = first + 24 * k;
                Text(rows[k].Name);
                int end = o.At;
                o.At = row;
                o.Int(row - 4);
                o.Int(text - o.At);
                o.Int(rows[k].Price);
                o.At += 4;
                o.Double(rows[k].Weight);
                o.At = end;
            }
        }
        else
        {
            Table t = Table.Root(i.B);
            int count = t.Length(4);
            if (InPlace)
            {
                double sum = 0;
                for (int k = 0; k < count; k++)
                {
                    Table r = t.Item(4, k);
                    sum += r.Text(4).Length + r.Int(6) + r.Double(8);
                }
                if (sum != 4620)
                    throw new Exception("another row came");
            }
            else
            {
                var rows = new Row[Math.Min(count, i.B.Length)];
                for (int k = 0; k < count; k++)
                {
                    Table r = t.Item(4, k);
                    rows[k].Name = Encoding.UTF8.GetString(r.Text(4));
                    rows[k].Price = r.Int(6);
                    rows[k].Weight = r.Double(8);
                }
                count = border.Count(rows);
            }
            Start(6, 8, 4, 0);
            o.Int(count);
        }
    }

    void Short(int x)
    {
        o.Byte(x);
        o.Byte(x >> 8);
    }

    // A table with one field: the offset of the root, its types, and where the types are.
    void Start(int types, int size, int field, int _)
    {
        int table = field == 8 ? 16 : 12;
        o.Int(table);
        Short(types);
        Short(size);
        Short(field);
        while (o.At < table)
            o.Byte(0);
        o.Int(table - 4);
        while (o.At < table + field)
            o.Byte(0);
    }

    void Text(string s)
    {
        int from = o.At;
        o.At += 4;
        o.Text(s);
        int length = o.At - from - 4;
        do
            o.Byte(0);
        while ((o.At & 3) != 0);
        int end = o.At;
        o.At = from;
        o.Int(length);
        o.At = end;
    }
}
#endif

#if WITH_HANDLES
// A function for each thing that a guest asks for. A list stays here, and the guest has a number for it, or an externref that nobody has to give back.
sealed class Handles
{
    readonly Border border = new Border();
    readonly byte[] letters = new byte[4096];
    readonly List<object> lists = new List<object>();
    readonly Stack<int> free = new Stack<int>();
    readonly bool references;
    readonly Store store;

    public Handles(Store store, bool references)
    {
        this.store = store;
        this.references = references;
    }

    long Give(object x)
    {
        if (references)
            return store.Reference(x);
        if (free.Count == 0)
        {
            lists.Add(x);
            return lists.Count;
        }
        int i = free.Pop();
        lists[i] = x;
        return i + 1;
    }

    T Take<T>(Call c)
        where T : class
    {
        return (references ? store.Object(c.Long(0)) : lists[c.Int(0) - 1]) as T ?? throw new WasmTrap(TrapKind.Trap, "no such list");
    }

    Row Item(Call c)
    {
        return Take<Row[]>(c)[c.Int(1)];
    }

    long Text(Call c, string s, int to)
    {
        int n = Encoding.UTF8.GetBytes(s, 0, s.Length, letters, 0);
        if (n > c.Int(to + 1))
            throw new WasmTrap(TrapKind.Trap, "too long");
        c.Memory.Write(c.Int(to), new ReadOnlySpan<byte>(letters, 0, n));
        return n;
    }

    public Imports Imports()
    {
        string h = references ? "e" : "i";
        Imports r = new Imports()
            .Add("game", "add", "dd:d", c => Bits.Of(border.Add(c.Double(0), c.Double(1))))
            .Add("game", "say", "iiii:i", c => Text(c, border.Say(c.Text(0)), 2))
            .Add("game", "rows", ":" + h, c => Give(border.Rows()))
            .Add("game", "rows-new", ":" + h, c => Give(new List<Row>(10)))
            .Add("game", "rows-length", h + ":i", c => Take<Row[]>(c).Length)
            .Add("game", "row-name", h + "iii:i", c => Text(c, Item(c).Name, 2))
            .Add("game", "row-price", h + "i:i", c => Item(c).Price)
            .Add("game", "row-weight", h + "i:d", c => Bits.Of(Item(c).Weight))
            .Add(
                "game",
                "rows-add",
                h + "iiid:",
                c =>
                {
                    Take<List<Row>>(c).Add(
                        new Row
                        {
                            Name = c.Text(1),
                            Price = c.Int(3),
                            Weight = c.Double(4),
                        }
                    );
                    return 0;
                }
            )
            .Add("game", "count", h + ":i", c => border.Count(Take<List<Row>>(c).ToArray()));
        return references
            ? r
            : r.Add(
                "game",
                "drop",
                "i:",
                c =>
                {
                    Take<object>(c);
                    lists[c.Int(0) - 1] = null;
                    free.Push(c.Int(0) - 1);
                    return 0;
                }
            );
    }
}
#endif

static class Program
{
#if ENABLE_IL2CPP
    [DllImport("__Internal")]
    static extern void il2cpp_gc_disable();

    [DllImport("__Internal")]
    static extern void il2cpp_gc_enable();
#endif

    const int Calls = 500,
        Rounds = 40;

    static void Measure(string format, Module module, Imports imports, Store store)
    {
        var plugin = new Instance(module, imports, store);
        foreach (string name in new[] { "empty", "number", "text", "rows", "pass" })
        {
            Function f = plugin.Function(name);
            var n = new long[] { Calls };
            var r = new long[1];
            // 124750 is 0 + 1 to 499. A row has 7 letters, the first one is a t.
            double right =
                name == "empty" ? Calls - 1
                : name == "number" ? 124750 + 2 * Calls
                : name == "text" ? Calls * (11 + 'h')
                : name == "rows" ? Calls * (10 * (7 + 't') + 4500 + 50)
                : Calls * 10;
            double best = double.MaxValue;
            for (int i = 0; i < Rounds; i++)
            {
                var w = Stopwatch.StartNew();
                f.Call(n, r);
                best = Math.Min(best, w.Elapsed.TotalMilliseconds);
                if (Bits.Double(r[0]) != right)
                    throw new Exception(format + "." + name + ": " + Bits.Double(r[0]) + ", not " + right);
            }
#if ENABLE_IL2CPP
            GC.Collect();
            il2cpp_gc_disable();
            long before = GC.GetTotalMemory(false);
            f.Call(n, r);
            long bytes = GC.GetTotalMemory(false) - before;
            il2cpp_gc_enable();
#else
            long before = GC.GetAllocatedBytesForCurrentThread();
            f.Call(n, r);
            long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
#endif
            Console.WriteLine("{0}.{1} {2:F0} {3:F0}", format, name, best * 1e6 / Calls, bytes / (double)Calls);
        }
    }

    // How C# gets 1,000 places from a plugin in each frame.
    static void Spots(Module module, Imports imports)
    {
        var plugin = new Instance(module, imports, Free());
        var places = new Places(plugin);
        Frames("spots.list", frame => places.All(frame));
        // The same function without the generated class. The array stays, so nothing becomes garbage.
        Function all = plugin.Function("guest:places/places#all");
        var a = new long[1];
        var r = new long[1];
        var kept = new Spot[1000];
        Frames("spots.kept", frame =>
        {
            a[0] = frame;
            all.Call(a, r);
            Memory m = plugin.Memory;
            ReadOnlySpan<byte> b = m.Read(m.ReadInt((int)r[0]), 12 * kept.Length);
            for (int i = 0; i < kept.Length; i++)
            {
                kept[i].X = Float(b.Slice(12 * i));
                kept[i].Y = Float(b.Slice(12 * i + 4));
                kept[i].Z = Float(b.Slice(12 * i + 8));
            }
            return kept;
        });
    }

    static float Float(ReadOnlySpan<byte> b)
    {
        return BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(b));
    }

    static void Frames(string name, Func<int, Spot[]> read)
    {
        double best = double.MaxValue;
        for (int i = 0; i < 200; i++)
        {
            var w = Stopwatch.StartNew();
            Spot[] got = read(i);
            best = Math.Min(best, w.Elapsed.TotalMilliseconds);
            if (got.Length != 1000 || got[999].Z != 2999 + i || got[0].X != i)
                throw new Exception(name + ": other places came");
        }
#if ENABLE_IL2CPP
        GC.Collect();
        il2cpp_gc_disable();
        long before = GC.GetTotalMemory(false);
        read(1);
        long bytes = GC.GetTotalMemory(false) - before;
        il2cpp_gc_enable();
#else
        long before = GC.GetAllocatedBytesForCurrentThread();
        read(1);
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
#endif
        Console.WriteLine("{0} {1:F0} {2}", name, best * 1e6, bytes);
    }

    static Store Free()
    {
        return new Store(new Limits { Fuel = long.MaxValue });
    }

    static void Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        foreach (string file in a)
        {
            var module = new Module(File.ReadAllBytes(file));
            string format = Path.GetFileNameWithoutExtension(file);
            Store store = Free();
            switch (format)
            {
                case "wit":
                    Measure(format, module, new Border().AddTo(new Imports()), store);
                    Spots(module, new Border().AddTo(new Imports()));
                    break;
#if WITH_HANDLES
                case "handles":
                case "externref":
                    Measure(format, module, new Handles(store, format == "externref").Imports(), store);
                    break;
#endif
#if WITH_BYTES
                case "bytes":
                    Measure(format, module, new PlainBytes().Imports(), store);
                    break;
#endif
#if WITH_JSON
                case "json":
                    Measure(format, module, new Json().Imports(), store);
                    break;
#endif
#if WITH_MESSAGEPACK
                case "messagepack":
                    Measure(format, module, new MessagePack().Imports(), store);
                    break;
#endif
#if WITH_CBOR
                case "cbor":
                    Measure(format, module, new Cbor().Imports(), store);
                    break;
#endif
#if WITH_PROTOBUF
                case "protobuf":
                    Measure(format, module, new Protobuf().Imports(), store);
                    break;
#endif
#if WITH_FLATBUFFERS
                case "flatbuffers":
                    Measure(format, module, new FlatBuffers().Imports(), store);
                    break;
                case "unchecked":
                    Measure("flatbuffers-in-place", module, new FlatBuffers { InPlace = true }.Imports(), Free());
                    break;
#endif
            }
        }
    }
}
