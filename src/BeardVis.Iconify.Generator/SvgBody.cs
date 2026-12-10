using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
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
/// other colours, opacity, transforms, masks) makes the icon unsupported rather than drawn wrong.
/// </summary>
internal static class SvgBody
{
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
        var problem = Walk(root, new Paint("currentColor", "nonzero"), paths, fillRules);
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

    private static string? Walk(XElement element, Paint inherited, List<string> paths, HashSet<string> fillRules)
    {
        foreach (var child in element.Elements())
        {
            var name = child.Name.LocalName;
            if (name is "title" or "desc")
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
                problem = Walk(child, paint, paths, fillRules);
                if (problem is not null)
                {
                    return problem;
                }

                continue;
            }

            var data = name switch
            {
                "path" => (string?)child.Attribute("d") ?? string.Empty,
                "circle" => Ellipse(child, "r", "r"),
                "ellipse" => Ellipse(child, "rx", "ry"),
                "rect" => Rect(child),
                "polygon" => Polygon(child),
                _ => null,
            };

            if (data is null)
            {
                return "it uses <" + name + ">";
            }

            if (paint.Fill == "none" || data.Trim().Length == 0)
            {
                continue;
            }

            if (data.IndexOf('|') >= 0)
            {
                return "its path data contains '|'";
            }

            paths.Add(data.Trim());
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
                    if (value != "none" && !value.Equals("currentColor", StringComparison.OrdinalIgnoreCase))
                    {
                        return "it has its own colours";
                    }

                    paint = new Paint(value == "none" ? "none" : "currentColor", paint.FillRule);
                    break;
                case "fill-rule":
                    paint = new Paint(paint.Fill, value == "evenodd" ? "evenodd" : "nonzero");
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

    private static string? Ellipse(XElement element, string rxName, string ryName)
    {
        var cx = Number(element, "cx");
        var cy = Number(element, "cy");
        var rx = Number(element, rxName);
        var ry = Number(element, ryName);
        if (rx <= 0 || ry <= 0)
        {
            return string.Empty;
        }

        return Format("M{0} {1}a{2} {3} 0 1 0 {4} 0a{2} {3} 0 1 0 {5} 0z", cx - rx, cy, rx, ry, 2 * rx, -2 * rx);
    }

    private static string? Rect(XElement element)
    {
        var x = Number(element, "x");
        var y = Number(element, "y");
        var width = Number(element, "width");
        var height = Number(element, "height");
        if (width <= 0 || height <= 0)
        {
            return string.Empty;
        }

        var hasRx = element.Attribute("rx") is not null;
        var hasRy = element.Attribute("ry") is not null;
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

    private static string? Polygon(XElement element)
    {
        var points = ((string?)element.Attribute("points") ?? string.Empty)
            .Split(new[] { ' ', ',', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
        if (points.Length < 4)
        {
            return string.Empty;
        }

        var builder = new StringBuilder("M");
        builder.Append(string.Join(" ", points.Take(points.Length - points.Length % 2)));
        builder.Append('z');
        return builder.ToString();
    }

    private static double Number(XElement element, string name)
    {
        var text = (string?)element.Attribute(name);
        return text is not null && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0;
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
