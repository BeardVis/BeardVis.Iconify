using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace BeardVis.Iconify;

/// <summary>
/// Base class of the icon sources the generator writes. The icons are packed into constant data compiled into the
/// assembly, and an icon is decoded only when it is first looked up.
/// </summary>
/// <remarks>
/// Not meant to be used directly; its layout may change with the generator. An entry is one drawing; several keys may
/// point at it (aliases). Entry <c>i</c> spans <c>PathData[EntryStarts[i]..EntryStarts[i + 1]]</c>, its paths separated
/// by <c>'|'</c>, and its box is <c>EntryBoxes[4 * i .. 4 * i + 4]</c> (left, top, width, height).
/// </remarks>
[EditorBrowsable(EditorBrowsableState.Never)]
public abstract class IconifyPackedIconSource : IIconifyIconSource
{
    /// <summary>Separates the paths of one entry in <see cref="PathData"/>.</summary>
    public const byte PathSeparator = (byte)'|';

    /// <summary>Set in <see cref="EntryFlags"/> when the entry uses the even-odd fill rule.</summary>
    public const byte EvenOddFlag = 1;

    private Dictionary<string, int>? _index;
    private IconifyIconData?[]? _decoded;

    /// <inheritdoc />
    public IReadOnlyCollection<string> Keys => KeyNames;

    /// <summary>Path data of every entry, UTF-8.</summary>
    protected abstract ReadOnlySpan<byte> PathData { get; }

    /// <summary>Start of each entry in <see cref="PathData"/>, plus the end of the last one.</summary>
    protected abstract ReadOnlySpan<int> EntryStarts { get; }

    /// <summary>Box of each entry: left, top, width, height.</summary>
    protected abstract ReadOnlySpan<float> EntryBoxes { get; }

    /// <summary>Flags of each entry, see <see cref="EvenOddFlag"/>.</summary>
    protected abstract ReadOnlySpan<byte> EntryFlags { get; }

    /// <summary>Every key, aliases included.</summary>
    protected abstract string[] KeyNames { get; }

    /// <summary>The entry each key in <see cref="KeyNames"/> draws.</summary>
    protected abstract ReadOnlySpan<int> KeyEntries { get; }

    /// <inheritdoc />
    public bool TryGetIcon(string key, [NotNullWhen(true)] out IconifyIconData? icon)
    {
        ArgumentNullException.ThrowIfNull(key);
        var index = Volatile.Read(ref _index) ?? BuildIndex();
        if (!index.TryGetValue(key, out var keyIndex))
        {
            icon = null;
            return false;
        }

        var decoded = Volatile.Read(ref _decoded)!;
        icon = Volatile.Read(ref decoded[keyIndex]);
        if (icon is null)
        {
            icon = Decode(key, KeyEntries[keyIndex]);
            Volatile.Write(ref decoded[keyIndex], icon);
        }

        return true;
    }

    private Dictionary<string, int> BuildIndex()
    {
        var names = KeyNames;
        var index = new Dictionary<string, int>(names.Length, StringComparer.Ordinal);
        for (var i = 0; i < names.Length; i++)
        {
            index.TryAdd(names[i], i);
        }

        // Written before the index, which is what readers check, so a reader that sees the index sees this too.
        Interlocked.CompareExchange(ref _decoded, new IconifyIconData?[names.Length], null);
        return Interlocked.CompareExchange(ref _index, index, null) ?? index;
    }

    private IconifyIconData Decode(string key, int entry)
    {
        var starts = EntryStarts;
        var data = PathData[starts[entry]..starts[entry + 1]];
        var paths = new List<string>(1);
        while (true)
        {
            var separator = data.IndexOf(PathSeparator);
            if (separator < 0)
            {
                paths.Add(Encoding.UTF8.GetString(data));
                break;
            }

            paths.Add(Encoding.UTF8.GetString(data[..separator]));
            data = data[(separator + 1)..];
        }

        var box = EntryBoxes.Slice(entry * 4, 4);
        var fillRule = (EntryFlags[entry] & EvenOddFlag) != 0 ? IconifyFillRule.EvenOdd : IconifyFillRule.NonZero;
        return new IconifyIconData(key, paths, box[0], box[1], box[2], box[3], fillRule);
    }
}
