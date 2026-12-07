using MouseAssist.Core.Assist;
using MouseAssist.Core.Settings;
using MouseAssist.Diagnostics.Grading;
using MouseAssist.Diagnostics.Recommendations;
using MouseAssist.Storage.Settings;

namespace MouseAssist.Tests.Diagnostics.Recommendations;

public sealed class AbPlanTests
{
    private static readonly MouseSettings Original = new(500, 4, 4, 4, 4, 10, EnhancePointerPrecision: true);

    [Fact]
    public void Nothing_changed_gives_no_ab() =>
        Assert.Empty(AbPlan.Tests(null, Original, AssistProfile.Off));

    [Fact]
    public void Tests_follow_the_changes_including_counter_tasks()
    {
        Assert.Equal([TestGrades.Clicks, TestGrades.Explorer], AbPlan.Tests(Original, Original with { DoubleClickTimeMs = 300 }, AssistProfile.Off));
        Assert.Equal([TestGrades.Aim], AbPlan.Tests(Original, Original with { EnhancePointerPrecision = false }, AssistProfile.Off));

        var click = AssistProfile.Off with { Enabled = true, Click = new ClickHold(8, 300) };
        Assert.Equal([TestGrades.Clicks, TestGrades.Drag], AbPlan.Tests(null, Original, click));

        var gain = AssistProfile.Off with { Enabled = true, Gain = new DirectionalGain(Right: 1.2) };
        Assert.Equal([TestGrades.Aim], AbPlan.Tests(null, Original, gain));
        Assert.Empty(AbPlan.Tests(null, Original, gain with { Enabled = false }));
    }

    [Fact]
    public void Order_alternates() => Assert.NotEqual(AbPlan.AFirst(4), AbPlan.AFirst(5));

    [Fact]
    public void Ab_log_appends_lines_and_reads_them_back()
    {
        var path = Path.Combine(Path.GetTempPath(), "mouseassist-ab-" + Guid.NewGuid().ToString("N"), "ab-log.jsonl");
        try
        {
            var store = new AbLogStore(path);
            var date = new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);
            Assert.True(store.Append([new AbLogEntry(date, "AB", TestGrades.Clicks, 3.2, 2.1, "x")]));
            Assert.True(store.Append([new AbLogEntry(date, "BA", TestGrades.Drag, null, 1.5, "y")]));

            var entries = store.Load();
            Assert.Equal(2, entries.Count);
            Assert.Equal(new AbLogEntry(date, "BA", TestGrades.Drag, null, 1.5, "y"), entries[1]);
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(path)!, recursive: true);
        }
    }
}
