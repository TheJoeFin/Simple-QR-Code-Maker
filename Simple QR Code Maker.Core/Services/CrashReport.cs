using System.Text;

namespace Simple_QR_Code_Maker.Core.Services;

/// <summary>Text from earlier sessions that the user can review and send to the developer.</summary>
public sealed class CrashReport(string text, IReadOnlyList<string> paths)
{
    // Mail apps and the Windows launcher can reject or cut off longer links.
    private const int MaxEmailLinkLength = 2000;

    public string Text => text;

    /// <summary>
    /// Creates a mailto link with as much of the report as fits. The report starts with the app
    /// version and the newest error, so those are kept.
    /// </summary>
    public Uri CreateEmailLink(string address, string subject)
    {
        StringBuilder link = new($"mailto:{address}?subject={Uri.EscapeDataString(subject)}&body=");
        foreach (Rune rune in text.EnumerateRunes())
        {
            string escaped = Uri.EscapeDataString(rune.ToString());
            if (link.Length + escaped.Length > MaxEmailLinkLength)
                break;
            link.Append(escaped);
        }

        return new Uri(link.ToString());
    }

    public void Delete()
    {
        foreach (string path in paths)
            CrashLog.TryIO(() => File.Delete(path));
    }
}
