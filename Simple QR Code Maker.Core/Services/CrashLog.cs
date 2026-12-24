using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Simple_QR_Code_Maker.Core.Services;

/// <summary>
/// Keeps a small text file about the running session: app details, errors and the last actions.
/// The file is held open while the app runs and deleted when it closes without errors, so a file
/// that no process holds open belongs to a session that had an error or never closed.
/// Logging never throws, because it must not be the reason the app stops working.
/// </summary>
public sealed class CrashLog
{
    private const int MaxActions = 40;
    private const int MaxErrors = 5;
    private const int MaxErrorLength = 8000;
    private const int MaxReports = 5;
    private const string ErrorsHeading = "Errors, newest first:";
    private const string LastOfferFileName = "last-offer";
    private static readonly TimeSpan OfferInterval = TimeSpan.FromDays(7);

    private readonly Lock gate = new();
    private readonly string folder;
    private readonly string details;
    private readonly TimeProvider clock;
    private readonly string started;
    private readonly List<string> actions = [];
    private readonly List<string> errors = [];
    private string? lastAction;
    private int droppedErrors;
    private bool hasReportableError;
    private FileStream? file;

    /// <param name="folder">Folder for the session files.</param>
    /// <param name="details">App and system details. The first line must identify the app version.</param>
    /// <param name="clock">Clock for the timestamps and the time between report offers.</param>
    public CrashLog(string folder, string details, TimeProvider clock)
    {
        this.folder = folder;
        this.details = details;
        this.clock = clock;
        started = clock.GetUtcNow().ToString("u", CultureInfo.InvariantCulture);
        string fileName = clock.GetUtcNow().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + $"-{Guid.NewGuid():N}.txt";

        TryIO(() =>
        {
            Directory.CreateDirectory(folder);
            // FileShare.None is how other instances see that this session is still running.
            // The system closes the file when the process ends for any reason.
            file = new FileStream(Path.Combine(folder, fileName), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
        });
        Save();
    }

    /// <summary>
    /// Records what the app is about to do. Users can send these to the developer, so describe the
    /// action only, and never include file names, QR code content or other user data.
    /// </summary>
    public void AddAction(string action)
    {
        lock (gate)
        {
            // Dragging a slider repeats one action many times and would push out all the others.
            if (action == lastAction)
                return;

            lastAction = action;
            if (actions.Count == MaxActions)
                actions.RemoveAt(0);
            actions.Add($"{GetTime()} {action}");
            Save();
        }
    }

    /// <param name="source">Where the exception surfaced, such as "UI thread".</param>
    /// <param name="exception">The exception to record.</param>
    /// <param name="isReportable">False for errors that are only worth reporting along with another one.</param>
    public void AddError(string source, Exception exception, bool isReportable = true)
    {
        string text = exception.ToString();
        if (text.Length > MaxErrorLength)
            text = text[..MaxErrorLength] + "…";

        lock (gate)
        {
            hasReportableError |= isReportable;
            // The first errors are usually the cause and the last one is what ended the session.
            if (errors.Count == MaxErrors)
            {
                errors.RemoveAt(MaxErrors - 1);
                droppedErrors++;
            }
            errors.Add($"{GetTime()} {source}{Environment.NewLine}{text}");
            Save();
        }
    }

    /// <summary>Marks the session as closed normally. Later entries are ignored.</summary>
    public void EndCleanly()
    {
        lock (gate)
        {
            if (file is null)
                return;

            string path = file.Name;
            if (hasReportableError)
                Save("closed normally");

            TryIO(file.Dispose);
            file = null;
            if (!hasReportableError)
                TryIO(() => File.Delete(path));
        }
    }

    /// <summary>
    /// Gets the reports of earlier sessions, or null when there are none or the user was asked recently.
    /// </summary>
    public CrashReport? GetReportToOffer()
    {
        List<string> texts = [];
        List<string> paths = [];
        TryIO(() =>
        {
            foreach (string path in Directory.GetFiles(folder, "*.txt").OrderDescending(StringComparer.Ordinal))
            {
                if (ReadEndedSession(path) is not string text)
                    continue;

                if (texts.Count < MaxReports && IsWorthReporting(text))
                {
                    texts.Add(text);
                    paths.Add(path);
                }
                else
                {
                    TryIO(() => File.Delete(path));
                }
            }
        });

        if (texts.Count == 0 || !TryClaimOffer())
            return null;

        return new CrashReport(string.Join($"{Environment.NewLine}----------{Environment.NewLine}{Environment.NewLine}", texts), paths);
    }

    // Installing an update can end the app without closing it. That looks like a crash without
    // errors, but the version has changed since.
    private bool IsWorthReporting(string text) =>
        text.Contains(ErrorsHeading, StringComparison.Ordinal) || GetFirstLine(text) == GetFirstLine(details);

    private static string GetFirstLine(string text) => text.Split('\r', '\n')[0];

    private static string? ReadEndedSession(string path)
    {
        string? text = null;
        // This fails with an IOException while another instance still has its session file open.
        TryIO(() =>
        {
            using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.None);
            using StreamReader reader = new(stream);
            text = reader.ReadToEnd();
        });
        return text;
    }

    private bool TryClaimOffer()
    {
        string path = Path.Combine(folder, LastOfferFileName);
        DateTime now = clock.GetUtcNow().UtcDateTime;
        if (File.Exists(path) && now - File.GetLastWriteTimeUtc(path) < OfferInterval)
            return false;

        TryIO(() =>
        {
            File.WriteAllText(path, string.Empty);
            File.SetLastWriteTimeUtc(path, now);
        });
        return true;
    }

    private string GetTime() => clock.GetUtcNow().ToString("HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    // The whole file is rewritten each time. It stays small, and is complete if the process ends next.
    private void Save(string ending = "not recorded, so the app may have crashed")
    {
        if (file is not { } stream)
            return;

        byte[] content = Encoding.UTF8.GetBytes(CreateText(ending));
        TryIO(() =>
        {
            stream.Position = 0;
            stream.Write(content);
            stream.SetLength(content.Length);
            stream.Flush();
        });
    }

    private string CreateText(string ending)
    {
        StringBuilder text = new();
        text.AppendLine(details);
        text.AppendLine($"Started: {started}");
        text.AppendLine($"Ended: {ending}");

        if (errors.Count > 0)
        {
            text.AppendLine().AppendLine(ErrorsHeading);
            foreach (string error in errors.AsEnumerable().Reverse())
                text.AppendLine(error).AppendLine();
            if (droppedErrors > 0)
                text.AppendLine(CultureInfo.InvariantCulture, $"Errors left out: {droppedErrors}");
        }

        text.AppendLine().AppendLine("Last actions, newest first:");
        foreach (string action in actions.AsEnumerable().Reverse())
            text.AppendLine(action);

        // Paths in exception messages include the Windows user name.
        string userFolder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return string.IsNullOrEmpty(userFolder)
            ? text.ToString()
            : text.ToString().Replace(userFolder, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase);
    }

    internal static void TryIO(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Crash log file access failed: {ex.Message}");
        }
    }
}
