using System.Globalization;

using Microsoft.Windows.ApplicationModel.Resources;

namespace Simple_QR_Code_Maker.Helpers;

public static class ResourceExtensions
{
    private static readonly ResourceLoader _resourceLoader = new();

    public static string GetLocalized(this string resourceKey) => _resourceLoader.GetString(resourceKey);

    // App sets DefaultThreadCurrentUICulture only when the user picked an app language, so numbers match
    // that language. Otherwise they follow the Windows regional format, which can differ from the UI language.
    private static CultureInfo FormatCulture
        => CultureInfo.DefaultThreadCurrentUICulture ?? CultureInfo.CurrentCulture;

    public static string FormatLocalized(this string resourceKey, params object?[] arguments)
        => string.Format(FormatCulture, resourceKey.GetLocalized(), arguments);

    public static string FormatCountLocalized(this string resourceKey, int count, params object?[] arguments)
        => (resourceKey + (count == 1 ? "_One" : "_Other")).FormatLocalized([count, .. arguments]);
}
