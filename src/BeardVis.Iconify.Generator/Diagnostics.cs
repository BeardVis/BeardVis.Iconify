using Microsoft.CodeAnalysis;

namespace BeardVis.Iconify.Generator;

internal static class Diagnostics
{
    private const string Category = "BeardVis.Iconify";

    public static readonly DiagnosticDescriptor UnreadableSet = new(
        "ICONIFY001",
        "Icon set cannot be read",
        "The icon set '{0}' cannot be read: {1}",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor NothingIncluded = new(
        "ICONIFY002",
        "No icons included",
        "Icon sets are referenced ({0}) but no icons are included; set IconifyIcons in the project file, such as <IconifyIcons>{1}:*</IconifyIcons>",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor PatternMatchesNothing = new(
        "ICONIFY003",
        "Icon pattern matches nothing",
        "The icon pattern '{0}' matches no icon in the referenced sets ({1})",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor IconLeftOut = new(
        "ICONIFY004",
        "Icon cannot be drawn",
        "The icon '{0}' was left out because {1}",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor IconsLeftOut = new(
        "ICONIFY005",
        "Icons cannot be drawn",
        "{0} icons of '{1}' that match the patterns were left out because they are not single-colour filled shapes, for example {2}",
        Category,
        DiagnosticSeverity.Info,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor RestrictiveLicense = new(
        "ICONIFY006",
        "Icon set licence restricts use",
        "Icons from '{0}' are included and its licence is '{1}', which restricts commercial use or requires sharing your source; check that it fits your project",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor FullModeWithoutCore = new(
        "ICONIFY007",
        "BeardVis.Iconify.Core is missing",
        "IconifyMode is Full, which needs a reference to BeardVis.Iconify.Core; reference it (or BeardVis.Iconify.Avalonia), or set IconifyMode to ConstantsOnly",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor DuplicatePrefix = new(
        "ICONIFY008",
        "Icon set referenced twice",
        "Two icon sets use the prefix '{0}' ('{1}' and '{2}'); only the first is used",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UnknownSetting = new(
        "ICONIFY009",
        "Unknown setting value",
        "{0} is '{1}', which is not one of: {2}",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);
}
