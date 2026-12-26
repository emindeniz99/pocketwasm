using System;
using System.Globalization;

namespace WasmCore.Languages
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
				s = Math.Abs(x).ToString("E" + (digits - 1), Plain);
				if (double.Parse(s, Plain) == Math.Abs(x))
					break;
			}
			int e = s.IndexOf('E');
			power = int.Parse(s.Substring(e + 1), Plain);
			s = s.Substring(0, e).Replace(".", "").TrimEnd('0');
			return s.Length == 0 ? "0" : s;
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

		// Digits and a point, cut behind so many digits after the point; a half goes up, as in JavaScript. .NET goes to the even one. 25 digits more show each half that a double can have.
		static string Cut(string number, int digits)
		{
			int end = number.IndexOf('.') + 1 + digits;
			char[] r = ("0" + number.Substring(0, digits == 0 ? end - 1 : end)).ToCharArray();
			if (number[end] >= '5')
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

		/// <summary>toFixed. Unity's Mono has 15 right digits, .NET all.</summary>
		public static string Fixed(double x, int digits)
		{
			return Math.Abs(x) < 1e21
				? (x < 0 ? "-" : "") + Cut(Math.Abs(x).ToString("F" + (digits + 25), Plain), digits)
				: Text(x);
		}

		/// <summary>toExponential with so many digits behind the point.</summary>
		public static string Exponential(double x, int digits)
		{
			if (double.IsNaN(x) || double.IsInfinity(x))
				return Text(x);
			string s = Math.Abs(x).ToString("E" + (digits + 25), Plain);
			int e = s.IndexOf('E'),
				power = int.Parse(s.Substring(e + 1), Plain);
			s = Cut(s.Substring(0, e), digits);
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
			return double.TryParse(text, NumberStyles.Float, Plain, out double x) ? x : (double?)null;
		}
	}
}
