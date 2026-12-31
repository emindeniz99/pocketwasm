#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PocketWasm.Samples.Games
{
    // Values of scripts as text, for a terminal and for the page.
    static class Json
    {
        public static string Of(object value)
        {
            var b = new StringBuilder();
            Write(b, value, 0);
            return b.ToString();
        }

        static void Write(StringBuilder b, object value, int deep)
        {
            if (deep > 20 || b.Length > 1000000)
                b.Append("\"...\"");
            else if (value == null)
                b.Append("null");
            else if (value is bool yes)
                b.Append(yes ? "true" : "false");
            else if (value is string text)
                Quote(b, text);
            else if (value is float f)
                b.Append(Math.Round(f, 2).ToString(CultureInfo.InvariantCulture));
            else if (value is double || value is long || value is int)
                b.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
            else if (value is IDictionary<string, object> named)
            {
                b.Append('{');
                bool isFirst = true;
                foreach (KeyValuePair<string, object> one in named)
                {
                    if (!isFirst)
                        b.Append(',');
                    isFirst = false;
                    Quote(b, one.Key);
                    b.Append(':');
                    Write(b, one.Value, deep + 1);
                }
                b.Append('}');
            }
            else if (value is Array list)
            {
                b.Append('[');
                for (int i = 0; i < list.Length; i++)
                {
                    if (i > 0)
                        b.Append(',');
                    Write(b, list.GetValue(i), deep + 1);
                }
                b.Append(']');
            }
            else
                Quote(b, value.ToString());
        }

        static void Quote(StringBuilder b, string text)
        {
            b.Append('"');
            foreach (char c in text)
                if (c == '"' || c == '\\')
                    b.Append('\\').Append(c);
                else if (c < ' ')
                    b.Append("\\u").Append(((int)c).ToString("x4"));
                else
                    b.Append(c);
            b.Append('"');
        }
    }
}
#endif
