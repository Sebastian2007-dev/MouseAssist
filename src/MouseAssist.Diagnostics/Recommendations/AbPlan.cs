using MouseAssist.Core.Assist;
using MouseAssist.Core.Settings;
using MouseAssist.Diagnostics.Grading;

namespace MouseAssist.Diagnostics.Recommendations;

/// <summary>
/// A/B-Vergleich (A07, TESTKONZEPT §4): A = ursprüngliche Windows-Einstellungen ohne Hintergrunddienst,
/// B = aktueller Stand. Bestimmt die betroffenen Tests (inkl. Gegenaufgaben) und die Reihenfolge der Blöcke.
/// </summary>
public static class AbPlan
{
    private static readonly string[] Order = [TestGrades.Clicks, TestGrades.Drag, TestGrades.Explorer, TestGrades.Aim];

    /// <param name="original">Gesicherte Originalwerte; null, wenn nichts geändert wurde.</param>
    public static IReadOnlyList<string> Tests(MouseSettings? original, MouseSettings current, AssistProfile profile)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(profile);
        var keys = new HashSet<string>();
        if (original is not null)
        {
            if (original.DoubleClickTimeMs != current.DoubleClickTimeMs || original.DoubleClickWidth != current.DoubleClickWidth || original.DoubleClickHeight != current.DoubleClickHeight)
            {
                keys.UnionWith([TestGrades.Clicks, TestGrades.Explorer]);
            }

            if (original.DragWidth != current.DragWidth || original.DragHeight != current.DragHeight)
            {
                keys.UnionWith([TestGrades.Clicks, TestGrades.Drag, TestGrades.Explorer]);
            }

            if (original.PointerSpeed != current.PointerSpeed || original.EnhancePointerPrecision != current.EnhancePointerPrecision)
            {
                keys.Add(TestGrades.Aim);
            }
        }

        if (profile.IsActive && profile.Click is not null)
        {
            keys.UnionWith([TestGrades.Clicks, TestGrades.Drag]);
        }

        if (profile.IsActive && profile.ShapesMovement)
        {
            keys.Add(TestGrades.Aim);
        }

        return Order.Where(keys.Contains).ToArray();
    }

    /// <summary>Wechselnde Reihenfolge AB/BA (TESTKONZEPT §4); true = A zuerst.</summary>
    public static bool AFirst(int seed) => seed % 2 == 0;
}
