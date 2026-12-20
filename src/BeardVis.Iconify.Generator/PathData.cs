using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BeardVis.Iconify.Generator;

/// <summary>
/// Checks SVG path data while the icons are compiled in. Avalonia's parser throws on data it cannot read, and loops
/// forever on a number after <c>z</c>, both only once the icon is shown.
/// </summary>
internal sealed class PathData
{
    private readonly string _text;
    private int _position;

    private PathData(string text)
    {
        _text = text;
    }

    /// <summary>
    /// The path data, or null when it does not follow the SVG grammar. It is returned as it is, except for numbers that
    /// SVG allows and Avalonia does not read (<c>+5</c>, <c>1.</c> and <c>1e1</c>), and smooth curves that do not
    /// continue a curve of their kind.
    /// </summary>
    public static string? Normalize(string text) => new PathData(text).ReadPath();

    /// <summary>Numbers separated as in a <c>points</c> attribute; null when the text holds anything else.</summary>
    public static IReadOnlyList<string>? ReadNumbers(string text)
    {
        var reader = new PathData(text);
        var numbers = new List<string>();
        reader.SkipWhitespace();
        while (reader._position < text.Length)
        {
            if (numbers.Count > 0)
            {
                reader.SkipSeparator();
            }

            if (reader.ReadNumber() is not { } number)
            {
                return null;
            }

            numbers.Add(number);
            reader.SkipWhitespace();
        }

        return numbers;
    }

    private string? ReadPath()
    {
        var result = new StringBuilder(_text.Length);
        SkipWhitespace();
        if (_position >= _text.Length || _text[_position] is not ('M' or 'm'))
        {
            return null;
        }

        var previous = '\0';
        while (_position < _text.Length)
        {
            var command = _text[_position++];
            var parameters = ParameterCount(command);
            if (parameters < 0)
            {
                return null;
            }

            result.Append(EmptyCurveBefore(command, previous)).Append(command);
            previous = command;
            CopyWhitespace(result);
            if (parameters > 0 && !ReadParameters(result, command is 'A' or 'a', parameters))
            {
                return null;
            }
        }

        return result.ToString();
    }

    /// <summary>
    /// SVG starts a smooth curve at the current point unless it continues a curve of its kind. Avalonia reflects the
    /// control point of whatever curve came last, so a curve without length is put in between to reset it.
    /// </summary>
    private static string EmptyCurveBefore(char command, char previous) => command switch
    {
        'S' or 's' when previous is not ('C' or 'c' or 'S' or 's') => "c0 0 0 0 0 0",
        'T' or 't' when previous is not ('Q' or 'q' or 'T' or 't') => "q0 0 0 0",
        _ => string.Empty,
    };

    /// <summary>Reads one or more groups of parameters, up to the next command.</summary>
    private bool ReadParameters(StringBuilder result, bool arc, int count)
    {
        do
        {
            for (var i = 0; i < count; i++)
            {
                if (i > 0)
                {
                    CopySeparator(result);
                }

                if (!(arc && i is 3 or 4 ? CopyFlag(result) : CopyNumber(result)))
                {
                    return false;
                }
            }

            var comma = CopySeparator(result);
            if (_position >= _text.Length || IsAsciiLetter(_text[_position]))
            {
                return !comma;
            }
        }
        while (true);
    }

    private bool CopyFlag(StringBuilder result)
    {
        if (_position >= _text.Length || _text[_position] is not ('0' or '1'))
        {
            return false;
        }

        result.Append(_text[_position++]);
        return true;
    }

    private bool CopyNumber(StringBuilder result)
    {
        var start = _position;
        if (ReadNumber() is not { } number)
        {
            return false;
        }

        // A rewritten number may have lost the sign or point that kept it apart from its neighbours.
        if (string.CompareOrdinal(_text, start, number, 0, Math.Max(number.Length, _position - start)) == 0)
        {
            result.Append(number);
        }
        else
        {
            result.Append(' ').Append(number).Append(' ');
        }

        return true;
    }

    /// <summary>Reads one number and writes it the way Avalonia reads it; null when there is none.</summary>
    private string? ReadNumber()
    {
        var negative = false;
        if (_position < _text.Length && _text[_position] is '+' or '-')
        {
            negative = _text[_position++] == '-';
        }

        var whole = ReadDigits();
        var fraction = string.Empty;
        if (_position < _text.Length && _text[_position] == '.')
        {
            _position++;
            fraction = ReadDigits();
        }

        if (whole.Length == 0 && fraction.Length == 0)
        {
            return null;
        }

        var number = (negative ? "-" : string.Empty) + whole + (fraction.Length > 0 ? "." + fraction : string.Empty);
        if (_position < _text.Length && _text[_position] is 'e' or 'E')
        {
            number += _text[_position++];
            var sign = '+';
            if (_position < _text.Length && _text[_position] is '+' or '-')
            {
                sign = _text[_position++];
            }

            var exponent = ReadDigits();
            if (exponent.Length == 0)
            {
                return null;
            }

            number += sign + exponent;
        }

        return double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && Math.Abs(value) <= float.MaxValue
            ? number
            : null;
    }

    private string ReadDigits()
    {
        var start = _position;
        while (_position < _text.Length && _text[_position] is >= '0' and <= '9')
        {
            _position++;
        }

        return _text.Substring(start, _position - start);
    }

    private bool CopySeparator(StringBuilder result)
    {
        var start = _position;
        var comma = SkipSeparator();
        result.Append(_text, start, _position - start);
        return comma;
    }

    private void CopyWhitespace(StringBuilder result)
    {
        var start = _position;
        SkipWhitespace();
        result.Append(_text, start, _position - start);
    }

    /// <summary>Skips whitespace with at most one comma in it, and tells whether there was one.</summary>
    private bool SkipSeparator()
    {
        SkipWhitespace();
        if (_position >= _text.Length || _text[_position] != ',')
        {
            return false;
        }

        _position++;
        SkipWhitespace();
        return true;
    }

    private void SkipWhitespace()
    {
        while (_position < _text.Length && _text[_position] is ' ' or '\t' or '\n' or '\r' or '\f')
        {
            _position++;
        }
    }

    private static bool IsAsciiLetter(char c) => c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z');

    private static int ParameterCount(char command) => command switch
    {
        'Z' or 'z' => 0,
        'H' or 'h' or 'V' or 'v' => 1,
        'M' or 'm' or 'L' or 'l' or 'T' or 't' => 2,
        'S' or 's' or 'Q' or 'q' => 4,
        'C' or 'c' => 6,
        'A' or 'a' => 7,
        _ => -1,
    };
}
