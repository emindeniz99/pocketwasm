using System;
using System.Globalization;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

namespace PocketWasm.Languages
{
    /// <summary>Numbers as texts in the way of JavaScript, which other languages ask for.</summary>
    static class Numbers
    {
        static readonly CultureInfo Plain = CultureInfo.InvariantCulture;

        // The fewest digits that mean the number again, and the power of ten of the first one.
        static string Shortest(double x, out int power)
        {
            // Unity's Mono does not find them by itself.
            string s = null;
            for (int digits = Math.Abs(x) < 1e-307 ? 1 : 15; digits < 18; digits++)
            {
                s = Exponential(Math.Abs(x), digits - 1, true);
                if (Read(s, out double again) && again == Math.Abs(x))
                    break;
            }
            int e = s.IndexOf('e');
            power = int.Parse(s.Substring(e + 1), Plain);
            s = s.Substring(0, e).Replace(".", "").TrimEnd('0');
            return s.Length == 0 ? "0" : s;
        }

        // Unity says no to a number that is too large, where .NET gives infinity, and loses the sign of one that is too small. The same text with zeros tells the first from one that is no number.
        static bool Read(string text, out double x)
        {
            if (!double.TryParse(text, NumberStyles.Float, Plain, out x))
            {
                char[] zeros = text.ToCharArray();
                for (int i = 0; i < zeros.Length; i++)
                    if (zeros[i] >= '0' && zeros[i] <= '9')
                        zeros[i] = '0';
                if (!double.TryParse(new string(zeros), NumberStyles.Float, Plain, out x))
                    return false;
                x = text.IndexOf("e-", StringComparison.OrdinalIgnoreCase) >= 0 ? 0 : double.PositiveInfinity;
            }
            x = text[0] == '-' ? -Math.Abs(x) : Math.Abs(x);
            return true;
        }

        /// <summary>The shortest text that means the number again: 0.1, 1e+21, 100.</summary>
        public static string Text(double x)
        {
            if (double.IsNaN(x))
                return "NaN";
            if (double.IsInfinity(x))
                return x > 0 ? "Infinity" : "-Infinity";
            if (x == 0)
                return "0";
            string number = Shortest(x, out int power);
            string sign = x < 0 ? "-" : "";
            if (power >= 21 || power < -6)
                return sign
                    + number[0]
                    + (number.Length > 1 ? "." + number.Substring(1) : "")
                    + "e"
                    + (power < 0 ? "-" : "+")
                    + Math.Abs(power);
            if (power < 0)
                return sign + "0." + new string('0', -power - 1) + number;
            if (number.Length <= power + 1)
                return sign + number.PadRight(power + 1, '0');
            return sign + number.Substring(0, power + 1) + "." + number.Substring(power + 1);
        }

        /// <summary>A number to a base from 2 to 36.</summary>
        public static string Text(long x, int radix)
        {
            if (radix == 10)
                return x.ToString(Plain);
            if (radix < 2 || radix > 36)
                throw new WasmTrap(TrapKind.Trap, "no base of numbers");
            var r = new char[65];
            int at = r.Length;
            ulong rest = x < 0 ? (ulong)-x : (ulong)x;
            do r[--at] = "0123456789abcdefghijklmnopqrstuvwxyz"[(int)(rest % (ulong)radix)];
            while ((rest /= (ulong)radix) != 0);
            if (x < 0)
                r[--at] = '-';
            return new string(r, at, r.Length - at);
        }

        // All digits of a number that is not below 0, with a point: a double is a whole number times a power of two, so they end. .NET knows them too, Unity only the first 15.
        static string Exact(double x)
        {
            long bits = BitConverter.DoubleToInt64Bits(x),
                whole = bits & 0xFFFFFFFFFFFFF;
            int power = (int)(bits >> 52) & 0x7FF;
            if (power == 0)
                power++;
            else
                whole |= 1L << 52;
            power -= 1075;
            while (power < 0 && (whole & 1) == 0 && whole != 0)
            {
                whole >>= 1;
                power++;
            }
            // Nine digits in each. Times 2 for each power, or times 5 with one more digit behind the point.
            var parts = new int[90];
            int count = 0;
            for (; whole > 0; whole /= 1000000000)
                parts[count++] = (int)(whole % 1000000000);
            for (int i = Math.Abs(power); i > 0; i--)
            {
                long carry = 0;
                for (int k = 0; k < count; k++)
                {
                    carry += (long)parts[k] * (power < 0 ? 5 : 2);
                    parts[k] = (int)(carry % 1000000000);
                    carry /= 1000000000;
                }
                if (carry > 0)
                    parts[count++] = (int)carry;
            }
            var r = new System.Text.StringBuilder();
            for (int k = count - 1; k >= 0; k--)
                r.Append(parts[k].ToString("D9", Plain));
            int behind = power < 0 ? -power : 0;
            string digits = r.ToString().TrimStart('0').PadLeft(behind + 1, '0');
            return digits.Substring(0, digits.Length - behind) + "." + digits.Substring(digits.Length - behind);
        }

        // Digits and a point, cut behind so many digits after the point; a half goes up, as in JavaScript, or to the even one.
        static string Cut(string number, int digits, bool even = false)
        {
            int end = number.IndexOf('.') + 1 + digits;
            number = number.PadRight(end + 1, '0');
            char[] r = ("0" + number.Substring(0, digits == 0 ? end - 1 : end)).ToCharArray();
            bool up = number[end] >= '5';
            if (even && number[end] == '5' && number.Substring(end + 1).Trim('0').Length == 0)
                up = (r[r.Length - 1] & 1) != 0;
            if (up)
                for (int i = r.Length - 1; ; i--)
                {
                    if (r[i] == '.')
                        continue;
                    if (r[i] != '9')
                    {
                        r[i]++;
                        break;
                    }
                    r[i] = '0';
                }
            return new string(r, r[0] == '0' ? 1 : 0, r[0] == '0' ? r.Length - 1 : r.Length);
        }

        /// <summary>toFixed.</summary>
        public static string Fixed(double x, int digits)
        {
            return Math.Abs(x) < 1e21 ? (x < 0 ? "-" : "") + Cut(Exact(Math.Abs(x)), digits) : Text(x);
        }

        /// <summary>toExponential with so many digits behind the point.</summary>
        public static string Exponential(double x, int digits, bool even = false)
        {
            if (double.IsNaN(x) || double.IsInfinity(x))
                return Text(x);
            string s = Exact(Math.Abs(x));
            int point = s.IndexOf('.'),
                first = 0;
            s = s.Remove(point, 1);
            while (first < s.Length && s[first] == '0')
                first++;
            if (first == s.Length)
                first = 0;
            int power = x == 0 ? 0 : point - 1 - first;
            s = Cut(s.Substring(first, 1) + "." + s.Substring(first + 1), digits, even);
            // 9.99 can become 10.0.
            if (s.Length > 1 && s[1] == '0' && (s.Length == 2 || s[2] == '.'))
            {
                power++;
                s = digits == 0 ? "1" : "1." + new string('0', digits);
            }
            return (x < 0 ? "-" : "") + s + (power < 0 ? "e-" : "e+") + Math.Abs(power);
        }

        /// <summary>toExponential with as many digits as the number needs.</summary>
        public static string Exponential(double x)
        {
            if (double.IsNaN(x) || double.IsInfinity(x))
                return Text(x);
            string number = Shortest(x, out int power);
            return (x < 0 ? "-" : "")
                + number[0]
                + (number.Length > 1 ? "." + number.Substring(1) : "")
                + (power < 0 ? "e-" : "e+")
                + Math.Abs(power);
        }

        /// <summary>toPrecision.</summary>
        public static string Precision(double x, int digits)
        {
            string s = Exponential(x, digits - 1);
            int e = s.IndexOf('e');
            if (e < 0)
                return s;
            int power = int.Parse(s.Substring(e + 1), Plain);
            return power < -6 || power >= digits ? s : Fixed(x, digits - 1 - power);
        }

        /// <summary>A number from a text, or null: digits, a point, an exponent, Infinity, NaN.</summary>
        public static double? Parse(string text)
        {
            text = text.Trim();
            string bare = text.TrimStart('+', '-');
            if (bare.Length < text.Length - 1)
                return null;
            if (bare == "Infinity")
                return text[0] == '-' ? double.NegativeInfinity : double.PositiveInfinity;
            if (bare == "NaN")
                return double.NaN;
            foreach (char c in bare)
                if (!(c >= '0' && c <= '9' || c == '.' || c == 'e' || c == 'E' || c == '+' || c == '-'))
                    return null;
            return Read(text, out double x) ? x : (double?)null;
        }
    }
}
