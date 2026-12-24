using Simple_QR_Code_Maker.Core.Services;

namespace Simple_QR_Code_Maker.Core.Tests.Infrastructure;

[TestClass]
[TestCategory("Integration")]
public sealed class CrashLogTests
{
    private const string Details = "Test App 1.0\nWindows: test";

    [TestMethod]
    public void CleanExitWithoutErrorsLeavesNoFile()
    {
        using TemporaryDirectory directory = new();
        CrashLog log = new(directory.Path, Details, new TestClock());
        log.AddAction("Opened page");
        Assert.HasCount(1, GetSessionFiles(directory));

        log.EndCleanly();
        log.EndCleanly();
        log.AddAction("After the end");

        Assert.IsEmpty(GetSessionFiles(directory));
    }

    [TestMethod]
    public void RunningSessionIsNotReported()
    {
        using TemporaryDirectory directory = new();
        CrashLog running = new(directory.Path, Details, new TestClock());
        running.AddError("UI thread", new InvalidOperationException("still running"));
        CrashLog current = new(directory.Path, Details, new TestClock());

        Assert.IsNull(current.GetReportToOffer());
        Assert.HasCount(2, GetSessionFiles(directory));

        running.EndCleanly();
        current.EndCleanly();
    }

    [TestMethod]
    public void HandledErrorIsReportedAfterCleanExit()
    {
        using TemporaryDirectory directory = new();
        CrashLog log = new(directory.Path, Details, new TestClock());
        log.AddAction("First");
        log.AddAction("Second");
        log.AddError("UI thread", CreateThrownException("boom"));
        log.EndCleanly();

        CrashLog next = new(directory.Path, Details, new TestClock());
        CrashReport? report = next.GetReportToOffer();

        Assert.IsNotNull(report);
        Assert.StartsWith("Test App 1.0", report.Text);
        Assert.Contains("Started: 2026-01-02 03:04:05Z", report.Text);
        Assert.Contains("Ended: closed normally", report.Text);
        Assert.Contains("03:04:05Z UI thread", report.Text);
        Assert.Contains("System.InvalidOperationException: boom", report.Text);
        Assert.Contains(nameof(CreateThrownException), report.Text);
        Assert.IsLessThan(report.Text.IndexOf("First", StringComparison.Ordinal), report.Text.IndexOf("Second", StringComparison.Ordinal));

        next.EndCleanly();
        report.Delete();
        Assert.IsEmpty(GetSessionFiles(directory));
    }

    [TestMethod]
    public void SessionThatNeverEndedIsReportedWithItsActions()
    {
        using TemporaryDirectory directory = new();
        AddEndedSession(directory, "20260101-000000-a.txt", "Test App 1.0\nEnded: not recorded\nDecoding image");

        CrashLog log = new(directory.Path, Details, new TestClock());
        CrashReport? report = log.GetReportToOffer();
        log.EndCleanly();

        Assert.IsNotNull(report);
        Assert.Contains("Decoding image", report.Text);
    }

    [TestMethod]
    public void SessionWithoutErrorsFromAnotherVersionIsTreatedAsAnUpdate()
    {
        using TemporaryDirectory directory = new();
        string updated = AddEndedSession(directory, "20260101-000000-a.txt", "Test App 0.9\nEnded: not recorded");
        CrashLog log = new(directory.Path, Details, new TestClock());

        Assert.IsNull(log.GetReportToOffer());
        Assert.IsFalse(File.Exists(updated));

        AddEndedSession(directory, "20260101-000001-b.txt", "Test App 0.9\n\nErrors, newest first:\nboom");
        Assert.IsNotNull(log.GetReportToOffer());
        log.EndCleanly();
    }

    [TestMethod]
    public void UnreportableErrorIsOnlyKeptAlongsideAnotherError()
    {
        using TemporaryDirectory directory = new();
        CrashLog quiet = new(directory.Path, Details, new TestClock());
        quiet.AddError("Background task", new InvalidOperationException("quiet"), isReportable: false);
        quiet.EndCleanly();
        Assert.IsEmpty(GetSessionFiles(directory));

        CrashLog loud = new(directory.Path, Details, new TestClock());
        loud.AddError("Background task", new InvalidOperationException("quiet"), isReportable: false);
        loud.AddError("UI thread", new InvalidOperationException("loud"));
        loud.EndCleanly();

        string text = File.ReadAllText(GetSessionFiles(directory).Single());
        Assert.Contains("quiet", text);
        Assert.Contains("loud", text);
    }

    [TestMethod]
    public void ErrorsKeepTheFirstOnesAndTheLatest()
    {
        using TemporaryDirectory directory = new();
        CrashLog log = new(directory.Path, Details, new TestClock());
        for (int index = 1; index <= 8; index++)
            log.AddError("UI thread", new InvalidOperationException($"error-{index}"));
        log.AddError("UI thread", new InvalidOperationException("last " + new string('x', 20000)));
        log.EndCleanly();

        string text = File.ReadAllText(GetSessionFiles(directory).Single());
        Assert.Contains("error-1", text);
        Assert.Contains("error-4", text);
        Assert.DoesNotContain("error-5", text);
        Assert.DoesNotContain("error-8", text);
        Assert.Contains("InvalidOperationException: last", text);
        Assert.Contains("Errors left out: 4", text);
        Assert.IsLessThan(12000, text.Length);
    }

    [TestMethod]
    public void ActionsSkipRepeatsAndKeepTheNewest()
    {
        using TemporaryDirectory directory = new();
        CrashLog log = new(directory.Path, Details, new TestClock());
        for (int index = 1; index <= 45; index++)
        {
            log.AddAction($"action-{index}.");
            log.AddAction($"action-{index}.");
        }
        log.AddError("UI thread", new InvalidOperationException());
        log.EndCleanly();

        string text = File.ReadAllText(GetSessionFiles(directory).Single());
        Assert.DoesNotContain("action-5.", text);
        Assert.Contains("action-6.", text);
        Assert.AreEqual(text.IndexOf("action-45.", StringComparison.Ordinal), text.LastIndexOf("action-45.", StringComparison.Ordinal));
    }

    [TestMethod]
    public void UserFolderIsRemovedFromTheText()
    {
        using TemporaryDirectory directory = new();
        string userFolder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        CrashLog log = new(directory.Path, Details, new TestClock());
        log.AddError("UI thread", new FileNotFoundException($"Could not find '{Path.Combine(userFolder, "image.png")}'."));
        log.EndCleanly();

        string text = File.ReadAllText(GetSessionFiles(directory).Single());
        Assert.Contains("%USERPROFILE%", text);
        Assert.DoesNotContain(userFolder, text);
    }

    [TestMethod]
    public void OnlyTheNewestReportsAreKeptAndOffersAreAWeekApart()
    {
        using TemporaryDirectory directory = new();
        for (int index = 1; index <= 7; index++)
            AddEndedSession(directory, $"2026010{index}-000000-a.txt", $"Test App 1.0\nsession-{index}");
        TestClock clock = new();
        CrashLog log = new(directory.Path, Details, clock);

        CrashReport? report = log.GetReportToOffer();
        Assert.IsNotNull(report);
        Assert.DoesNotContain("session-2", report.Text);
        Assert.Contains("session-3", report.Text);
        Assert.IsLessThan(report.Text.IndexOf("session-3", StringComparison.Ordinal), report.Text.IndexOf("session-7", StringComparison.Ordinal));
        Assert.HasCount(6, GetSessionFiles(directory));

        clock.Now += TimeSpan.FromDays(6);
        Assert.IsNull(log.GetReportToOffer());
        clock.Now += TimeSpan.FromDays(1);
        Assert.IsNotNull(log.GetReportToOffer());
        log.EndCleanly();
    }

    [TestMethod]
    public void UnusableFolderDisablesTheLogWithoutThrowing()
    {
        using TemporaryDirectory directory = new();
        string occupiedPath = Path.Combine(directory.Path, "file");
        File.WriteAllText(occupiedPath, "keep");

        CrashLog log = new(occupiedPath, Details, new TestClock());
        log.AddAction("action");
        log.AddError("UI thread", new InvalidOperationException());
        Assert.IsNull(log.GetReportToOffer());
        log.EndCleanly();

        Assert.AreEqual("keep", File.ReadAllText(occupiedPath));
    }

    [TestMethod]
    public void EmailLinkIsLimitedAndNeverSplitsACharacter()
    {
        CrashReport report = new(string.Concat(Enumerable.Repeat("a \ud83d\ude00\r\n", 500)), []);

        Uri link = report.CreateEmailLink("test@example.com", "Problem & report");

        Assert.StartsWith("mailto:test@example.com?subject=Problem%20%26%20report&body=a%20%F0%9F%98%80%0D%0A", link.OriginalString);
        Assert.IsLessThanOrEqualTo(2000, link.OriginalString.Length);
        string body = Uri.UnescapeDataString(link.OriginalString[(link.OriginalString.IndexOf("&body=", StringComparison.Ordinal) + 6)..]);
        Assert.StartsWith(body, report.Text);
    }

    [TestMethod]
    public void ShortReportFitsInTheEmailLink()
    {
        Uri link = new CrashReport("short", []).CreateEmailLink("test@example.com", "Subject");
        Assert.AreEqual("mailto:test@example.com?subject=Subject&body=short", link.OriginalString);
    }

    private static string[] GetSessionFiles(TemporaryDirectory directory) => Directory.GetFiles(directory.Path, "*.txt");

    private static string AddEndedSession(TemporaryDirectory directory, string name, string text)
    {
        string path = Path.Combine(directory.Path, name);
        File.WriteAllText(path, text);
        return path;
    }

    private static InvalidOperationException CreateThrownException(string message)
    {
        try
        {
            throw new InvalidOperationException(message);
        }
        catch (InvalidOperationException ex)
        {
            return ex;
        }
    }

    private sealed class TestClock : TimeProvider
    {
        internal DateTimeOffset Now { get; set; } = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
