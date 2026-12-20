using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BeardVis.Iconify.Generator;

/// <summary>
/// Reads JSON into dictionaries, lists, strings, doubles, booleans and nulls. The generator cannot ship
/// System.Text.Json into every compiler host, and Iconify files need nothing more.
/// </summary>
internal sealed class Json
{
    // An icon set nests a few levels. A stack overflow would take the whole compiler down, so depth is bounded.
    private const int MaxDepth = 64;

    private readonly string _text;
    private int _position;
    private int _depth;

    private Json(string text)
    {
        _text = text;
    }

    /// <exception cref="FormatException">The text is not valid JSON.</exception>
    public static object? Parse(string text)
    {
        var reader = new Json(text);
        reader.SkipWhitespace();
        var value = reader.ReadValue();
        reader.SkipWhitespace();
        if (reader._position != text.Length)
        {
            throw reader.Error("Unexpected text after the JSON value");
        }

        return value;
    }

    private object? ReadValue()
    {
        if (_position >= _text.Length)
        {
            throw Error("Unexpected end of JSON");
        }

        switch (_text[_position])
        {
            case '{':
            case '[':
                return ReadNested();
            case '"':
                return ReadString();
            case 't':
                Expect("true");
                return true;
            case 'f':
                Expect("false");
                return false;
            case 'n':
                Expect("null");
                return null;
            default:
                return ReadNumber();
        }
    }

    private object ReadNested()
    {
        if (_depth == MaxDepth)
        {
            throw Error("The JSON is nested too deeply");
        }

        _depth++;
        object value = _text[_position] == '{' ? ReadObject() : ReadArray();
        _depth--;
        return value;
    }

    private Dictionary<string, object?> ReadObject()
    {
        var result = new Dictionary<string, object?>(StringComparer.Ordinal);
        _position++;
        SkipWhitespace();
        if (Peek() == '}')
        {
            _position++;
            return result;
        }

        while (true)
        {
            SkipWhitespace();
            if (Peek() != '"')
            {
                throw Error("Expected a property name");
            }

            var name = ReadString();
            SkipWhitespace();
            if (Peek() != ':')
            {
                throw Error("Expected ':'");
            }

            _position++;
            SkipWhitespace();
            result[name] = ReadValue();
            SkipWhitespace();
            var next = Peek();
            _position++;
            if (next == '}')
            {
                return result;
            }

            if (next != ',')
            {
                throw Error("Expected ',' or '}'");
            }
        }
    }

    private List<object?> ReadArray()
    {
        var result = new List<object?>();
        _position++;
        SkipWhitespace();
        if (Peek() == ']')
        {
            _position++;
            return result;
        }

        while (true)
        {
            SkipWhitespace();
            result.Add(ReadValue());
            SkipWhitespace();
            var next = Peek();
            _position++;
            if (next == ']')
            {
                return result;
            }

            if (next != ',')
            {
                throw Error("Expected ',' or ']'");
            }
        }
    }

    private string ReadString()
    {
        _position++;
        var start = _position;
        var plainEnd = _text.IndexOf('"', start);
        if (plainEnd < 0)
        {
            throw Error("Unterminated string");
        }

        var escape = _text.IndexOf('\\', start, plainEnd - start);
        if (escape < 0)
        {
            _position = plainEnd + 1;
            return _text.Substring(start, plainEnd - start);
        }

        var builder = new StringBuilder();
        while (true)
        {
            if (_position >= _text.Length)
            {
                throw Error("Unterminated string");
            }

            var c = _text[_position++];
            if (c == '"')
            {
                return builder.ToString();
            }

            if (c != '\\')
            {
                builder.Append(c);
                continue;
            }

            if (_position >= _text.Length)
            {
                throw Error("Unterminated string");
            }

            var escaped = _text[_position++];
            switch (escaped)
            {
                case '"':
                case '\\':
                case '/':
                    builder.Append(escaped);
                    break;
                case 'b':
                    builder.Append('\b');
                    break;
                case 'f':
                    builder.Append('\f');
                    break;
                case 'n':
                    builder.Append('\n');
                    break;
                case 'r':
                    builder.Append('\r');
                    break;
                case 't':
                    builder.Append('\t');
                    break;
                case 'u':
                    if (_position + 4 > _text.Length)
                    {
                        throw Error("Bad \\u escape");
                    }

                    builder.Append((char)int.Parse(_text.Substring(_position, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                    _position += 4;
                    break;
                default:
                    throw Error("Bad escape");
            }
        }
    }

    private double ReadNumber()
    {
        var start = _position;
        while (_position < _text.Length && "+-0123456789.eE".IndexOf(_text[_position]) >= 0)
        {
            _position++;
        }

        if (start == _position
            || !double.TryParse(_text.Substring(start, _position - start), NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            throw Error("Expected a value");
        }

        return value;
    }

    private void Expect(string word)
    {
        if (string.CompareOrdinal(_text, _position, word, 0, word.Length) != 0)
        {
            throw Error("Expected a value");
        }

        _position += word.Length;
    }

    private char Peek() => _position < _text.Length ? _text[_position] : '\0';

    private void SkipWhitespace()
    {
        while (_position < _text.Length && char.IsWhiteSpace(_text[_position]))
        {
            _position++;
        }
    }

    private FormatException Error(string message) =>
        new FormatException(string.Format(CultureInfo.InvariantCulture, "{0} at character {1}.", message, _position));
}
