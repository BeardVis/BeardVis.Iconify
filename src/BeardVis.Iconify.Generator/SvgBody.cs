using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace BeardVis.Iconify.Generator;

internal sealed class ConvertedIcon
{
    private ConvertedIcon(IReadOnlyList<string> paths, bool evenOdd, string? problem)
    {
        Paths = paths;
        EvenOdd = evenOdd;
        Problem = problem;
    }

    public IReadOnlyList<string> Paths { get; }

    public bool EvenOdd { get; }

    /// <summary>Why the icon cannot be drawn as single-colour filled paths; null when it can.</summary>
    public string? Problem { get; }

    public static ConvertedIcon Drawn(IReadOnlyList<string> paths, bool evenOdd) => new(paths, evenOdd, null);

    public static ConvertedIcon Unsupported(string problem) => new(Array.Empty<string>(), false, problem);
}

/// <summary>
/// Turns an icon's SVG body into path data filled with the foreground colour. Only what such an icon needs is
/// supported: paths and basic shapes, groups, <c>currentColor</c> fills and one fill rule. Anything else (strokes,
/// other colours, opacity, transforms, masks, relative sizes) makes the icon unsupported rather than drawn wrong.
/// </summary>
internal static class SvgBody
{
    // Walk is recursive, and a stack overflow would take the whole compiler down.
    private const int MaxDepth = 64;

    public static ConvertedIcon Convert(string body)
    {
        XElement root;
        try
        {
            root = XElement.Parse("<svg>" + body + "</svg>", LoadOptions.None);
        }
        catch (XmlException exception)
        {
            return ConvertedIcon.Unsupported("its SVG cannot be read: " + exception.Message);
        }

        var paths = new List<string>();
        var fillRules = new HashSet<string>(StringComparer.Ordinal);
        var problem = Walk(root, new Paint("currentColor", "nonzero"), paths, fillRules, 0);
        if (problem is not null)
        {
            return ConvertedIcon.Unsupported(problem);
        }

        if (paths.Count == 0)
        {
            return ConvertedIcon.Unsupported("it draws nothing");
        }

        if (fillRules.Count > 1)
        {
            return ConvertedIcon.Unsupported("it mixes fill rules");
        }

        return ConvertedIcon.Drawn(paths, fillRules.Contains("evenodd"));
    }

    private static string? Walk(XElement element, Paint inherited, List<string> paths, HashSet<string> fillRules, int depth)
    {
        if (depth == MaxDepth)
        {
            return "its groups are nested too deeply";
        }

        foreach (var child in element.Elements())
        {
            var name = child.Name.LocalName;
            if (name is "title" or "desc" || ((string?)child.Attribute("display"))?.Trim() == "none")
            {
                continue;
            }

            var problem = CheckPaint(child, out var paint, inherited);
            if (problem is not null)
            {
                return problem;
            }

            if (name == "g")
            {
                problem = Walk(child, paint, paths, fillRules, depth + 1);
                if (problem is not null)
                {
                    return problem;
                }

                continue;
            }

            if (name is not ("path" or "circle" or "ellipse" or "rect" or "polygon"))
            {
                return "it uses <" + name + ">";
            }

            if (paint.Fill == "none")
            {
                continue;
            }

            problem = CheckLengths(child);
            if (problem is not null)
            {
                return problem;
            }

            var data = name switch
            {
                "circle" => Ellipse(child, "r", "r"),
                "ellipse" => Ellipse(child, "rx", "ry"),
                "rect" => Rect(child),
                "polygon" => Polygon(child),
                _ => (string?)child.Attribute("d") ?? string.Empty,
            };

            if (data is null)
            {
                return "its polygon points cannot be read";
            }

            data = data.Trim();
            if (data.Length == 0 || data == "none")
            {
                continue;
            }

            var readable = PathData.Normalize(data);
            if (readable is null)
            {
                return "its path data cannot be read";
            }

            paths.Add(readable);
            fillRules.Add(paint.FillRule);
        }

        return null;
    }

    private static string? CheckPaint(XElement element, out Paint paint, Paint inherited)
    {
        paint = inherited;
        foreach (var attribute in element.Attributes())
        {
            var value = attribute.Value.Trim();
            switch (attribute.Name.LocalName)
            {
                case "fill":
                    if (value == "inherit")
                    {
                        break;
                    }

                    if (value != "none" && !value.Equals("currentColor", StringComparison.OrdinalIgnoreCase))
                    {
                        return "it has its own colours";
                    }

                    paint = new Paint(value == "none" ? "none" : "currentColor", paint.FillRule);
                    break;
                case "fill-rule":
                    if (value is "evenodd" or "nonzero")
                    {
                        paint = new Paint(paint.Fill, value);
                    }

                    break;
                case "color":
                    if (value != "inherit" && !value.Equals("currentColor", StringComparison.OrdinalIgnoreCase))
                    {
                        return "it has its own colours";
                    }

                    break;
                case "visibility":
                    if (value is not ("visible" or "inherit"))
                    {
                        return "it uses visibility";
                    }

                    break;
                case "stroke":
                    if (value != "none")
                    {
                        return "it is drawn with strokes";
                    }

                    break;
                case "opacity":
                case "fill-opacity":
                    if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var opacity) || opacity != 1)
                    {
                        return "it uses opacity";
                    }

                    break;
                case "transform":
                case "mask":
                case "clip-path":
                case "filter":
                case "style":
                    return "it uses " + attribute.Name.LocalName;
            }
        }

        return null;
    }

    private static string Ellipse(XElement element, string rxName, string ryName)
    {
        var cx = Number(element, "cx");
        var cy = Number(element, "cy");
        var rx = Number(element, HasRadius(element, rxName) ? rxName : ryName);
        var ry = Number(element, HasRadius(element, ryName) ? ryName : rxName);
        if (rx <= 0 || ry <= 0)
        {
            return string.Empty;
        }

        return Format("M{0} {1}a{2} {3} 0 1 0 {4} 0a{2} {3} 0 1 0 {5} 0z", cx - rx, cy, rx, ry, 2 * rx, -2 * rx);
    }

    private static string Rect(XElement element)
    {
        var x = Number(element, "x");
        var y = Number(element, "y");
        var width = Number(element, "width");
        var height = Number(element, "height");
        if (width <= 0 || height <= 0)
        {
            return string.Empty;
        }

        var hasRx = HasRadius(element, "rx");
        var hasRy = HasRadius(element, "ry");
        var rx = hasRx ? Number(element, "rx") : hasRy ? Number(element, "ry") : 0;
        var ry = hasRy ? Number(element, "ry") : rx;
        rx = Math.Min(Math.Max(rx, 0), width / 2);
        ry = Math.Min(Math.Max(ry, 0), height / 2);
        if (rx == 0 || ry == 0)
        {
            return Format("M{0} {1}h{2}v{3}h{4}z", x, y, width, height, -width);
        }

        return Format(
            "M{0} {1}h{2}a{3} {4} 0 0 1 {3} {4}v{5}a{3} {4} 0 0 1 {6} {4}h{7}a{3} {4} 0 0 1 {6} {8}v{9}a{3} {4} 0 0 1 {3} {8}z",
            x + rx, y, width - 2 * rx, rx, ry, height - 2 * ry, -rx, -(width - 2 * rx), -ry, -(height - 2 * ry));
    }

    /// <summary>Null when the points are not a list of numbers.</summary>
    private static string? Polygon(XElement element)
    {
        var points = PathData.ReadNumbers(((string?)element.Attribute("points") ?? string.Empty).Trim());
        if (points is null)
        {
            return null;
        }

        return points.Count < 4
            ? string.Empty
            : "M" + string.Join(" ", points.Take(points.Count - points.Count % 2)) + "z";
    }

    /// <summary>Names a length that cannot be read, such as a percentage, so the shape is not drawn without it.</summary>
    private static string? CheckLengths(XElement element)
    {
        foreach (var attribute in element.Attributes())
        {
            var name = attribute.Name.LocalName;
            if (name is not ("x" or "y" or "width" or "height" or "cx" or "cy" or "r" or "rx" or "ry")
                || (name is "rx" or "ry" && !HasRadius(element, name)))
            {
                continue;
            }

            if (!TryLength(attribute.Value, out _))
            {
                return "it uses " + name + "=\"" + attribute.Value + "\"";
            }
        }

        return null;
    }

    private static bool HasRadius(XElement element, string name) =>
        element.Attribute(name) is { } attribute && attribute.Value.Trim() != "auto";

    private static double Number(XElement element, string name) =>
        TryLength((string?)element.Attribute(name), out var value) ? value : 0;

    /// <summary>Reads a length in user units, which is what <c>px</c> are too.</summary>
    private static bool TryLength(string? text, out double value)
    {
        value = 0;
        if (text is null)
        {
            return false;
        }

        text = text.Trim();
        if (text.EndsWith("px", StringComparison.OrdinalIgnoreCase))
        {
            text = text.Substring(0, text.Length - 2);
        }

        return double.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out value)
            && Math.Abs(value) <= float.MaxValue;
    }

    private static string Format(string format, params double[] values) =>
        string.Format(CultureInfo.InvariantCulture, format, values.Select(v => (object)v.ToString("R", CultureInfo.InvariantCulture)).ToArray());

    private readonly struct Paint
    {
        public Paint(string fill, string fillRule)
        {
            Fill = fill;
            FillRule = fillRule;
        }

        public string Fill { get; }

        public string FillRule { get; }
    }
}
