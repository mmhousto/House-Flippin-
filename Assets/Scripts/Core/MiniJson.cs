using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace HouseFlippin.Core
{
    /// <summary>
    /// A tiny JSON reader and writer for save files: objects, arrays, strings, numbers,
    /// true/false/null. Values come back as Dictionary&lt;string, object&gt;, List&lt;object&gt;,
    /// string, double, bool or null. Save files can be edited by players, so the reader
    /// treats its input as untrusted: it limits size and nesting and never creates types
    /// from the data.
    /// </summary>
    public static class MiniJson
    {
        public const int MaxLength = 1 << 20;   // 1 MB is far more than any save needs
        public const int MaxDepth = 16;

        // ---------- Writing ----------

        public sealed class Writer
        {
            private readonly StringBuilder _sb = new StringBuilder();
            private bool _needComma;

            public Writer BeginObject() { Separator(); _sb.Append('{'); _needComma = false; return this; }
            public Writer EndObject() { _sb.Append('}'); _needComma = true; return this; }
            public Writer BeginArray(string name) { Key(name); _sb.Append('['); _needComma = false; return this; }
            public Writer EndArray() { _sb.Append(']'); _needComma = true; return this; }

            public Writer Field(string name, string value) { Key(name); WriteString(_sb, value); _needComma = true; return this; }
            public Writer Field(string name, double value) { Key(name); WriteNumber(value); _needComma = true; return this; }
            public Writer Field(string name, bool value) { Key(name); _sb.Append(value ? "true" : "false"); _needComma = true; return this; }

            public Writer Item(double value) { Separator(); WriteNumber(value); _needComma = true; return this; }
            public Writer Item(bool value) { Separator(); _sb.Append(value ? "true" : "false"); _needComma = true; return this; }
            public Writer Item(string value) { Separator(); WriteString(_sb, value); _needComma = true; return this; }

            public override string ToString() => _sb.ToString();

            private void Key(string name)
            {
                Separator();
                WriteString(_sb, name);
                _sb.Append(':');
                _needComma = false;
            }

            private void Separator()
            {
                if (_needComma) _sb.Append(',');
            }

            private void WriteNumber(double value)
            {
                if (double.IsNaN(value) || double.IsInfinity(value)) value = 0;
                _sb.Append(value.ToString("R", CultureInfo.InvariantCulture));
            }
        }

        private static void WriteString(StringBuilder sb, string value)
        {
            sb.Append('"');
            foreach (char c in value ?? string.Empty)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        // ---------- Reading ----------

        /// <summary>Parses JSON. Returns false (and null) for anything malformed, too big or too deep.</summary>
        public static bool TryParse(string json, out object value)
        {
            value = null;
            if (json == null || json.Length > MaxLength) return false;
            try
            {
                var parser = new Parser(json);
                value = parser.ParseValue(0);
                parser.SkipWhitespace();
                if (!parser.AtEnd) { value = null; return false; }
                return true;
            }
            catch (FormatException)
            {
                value = null;
                return false;
            }
        }

        private sealed class Parser
        {
            private readonly string _s;
            private int _i;

            public Parser(string s) { _s = s; }

            public bool AtEnd => _i >= _s.Length;

            public object ParseValue(int depth)
            {
                if (depth > MaxDepth) throw new FormatException("Too deep.");
                SkipWhitespace();
                if (AtEnd) throw new FormatException("Unexpected end.");
                char c = _s[_i];
                switch (c)
                {
                    case '{': return ParseObject(depth);
                    case '[': return ParseArray(depth);
                    case '"': return ParseString();
                    case 't': Expect("true"); return true;
                    case 'f': Expect("false"); return false;
                    case 'n': Expect("null"); return null;
                    default:
                        if (c == '-' || (c >= '0' && c <= '9')) return ParseNumber();
                        throw new FormatException("Unexpected character.");
                }
            }

            private Dictionary<string, object> ParseObject(int depth)
            {
                var result = new Dictionary<string, object>(StringComparer.Ordinal);
                _i++;
                SkipWhitespace();
                if (Peek('}')) { _i++; return result; }
                while (true)
                {
                    SkipWhitespace();
                    if (AtEnd || _s[_i] != '"') throw new FormatException("Expected a key.");
                    string key = ParseString();
                    SkipWhitespace();
                    if (!Peek(':')) throw new FormatException("Expected ':'.");
                    _i++;
                    result[key] = ParseValue(depth + 1);
                    SkipWhitespace();
                    if (Peek(',')) { _i++; continue; }
                    if (Peek('}')) { _i++; return result; }
                    throw new FormatException("Expected ',' or '}'.");
                }
            }

            private List<object> ParseArray(int depth)
            {
                var result = new List<object>();
                _i++;
                SkipWhitespace();
                if (Peek(']')) { _i++; return result; }
                while (true)
                {
                    result.Add(ParseValue(depth + 1));
                    SkipWhitespace();
                    if (Peek(',')) { _i++; continue; }
                    if (Peek(']')) { _i++; return result; }
                    throw new FormatException("Expected ',' or ']'.");
                }
            }

            private string ParseString()
            {
                var sb = new StringBuilder();
                _i++;
                while (true)
                {
                    if (AtEnd) throw new FormatException("Unterminated string.");
                    char c = _s[_i++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    if (AtEnd) throw new FormatException("Bad escape.");
                    char e = _s[_i++];
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (_i + 4 > _s.Length ||
                                !int.TryParse(_s.Substring(_i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code))
                                throw new FormatException("Bad unicode escape.");
                            sb.Append((char)code);
                            _i += 4;
                            break;
                        default: throw new FormatException("Bad escape.");
                    }
                }
            }

            private double ParseNumber()
            {
                int start = _i;
                if (Peek('-')) _i++;
                while (!AtEnd && (char.IsDigit(_s[_i]) || _s[_i] == '.' || _s[_i] == 'e' || _s[_i] == 'E' || _s[_i] == '+' || _s[_i] == '-')) _i++;
                if (!double.TryParse(_s.Substring(start, _i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out double d)
                    || double.IsNaN(d) || double.IsInfinity(d))
                    throw new FormatException("Bad number.");
                return d;
            }

            private void Expect(string word)
            {
                if (string.CompareOrdinal(_s, _i, word, 0, word.Length) != 0) throw new FormatException("Unexpected word.");
                _i += word.Length;
            }

            private bool Peek(char c) => !AtEnd && _s[_i] == c;

            public void SkipWhitespace()
            {
                while (!AtEnd && (_s[_i] == ' ' || _s[_i] == '\t' || _s[_i] == '\n' || _s[_i] == '\r')) _i++;
            }
        }

        // ---------- Helpers for reading values safely ----------

        public static double Number(IReadOnlyDictionary<string, object> obj, string key, double fallback)
        {
            return obj != null && obj.TryGetValue(key, out var v) && v is double d ? d : fallback;
        }

        public static bool Bool(IReadOnlyDictionary<string, object> obj, string key, bool fallback)
        {
            return obj != null && obj.TryGetValue(key, out var v) && v is bool b ? b : fallback;
        }

        public static List<object> Array(IReadOnlyDictionary<string, object> obj, string key)
        {
            return obj != null && obj.TryGetValue(key, out var v) && v is List<object> list ? list : new List<object>();
        }
    }
}
