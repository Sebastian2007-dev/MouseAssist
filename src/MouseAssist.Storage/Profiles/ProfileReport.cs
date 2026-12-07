using System.Globalization;
using System.Text;

namespace MouseAssist.Storage.Profiles;

/// <summary>Vergleichsbericht (P03) als Markdown: Verlauf mit Änderungen und Noten vorher/nachher bzw. ohne/mit.</summary>
public static class ProfileReport
{
    private static CultureInfo C => CultureInfo.CurrentCulture;

    public static string Markdown(UserProfile profile, Func<string, string> testName)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(testName);
        var sb = new StringBuilder();
        sb.AppendLine("# MouseAssist – Vergleichsbericht").AppendLine();
        sb.AppendLine(C, $"Profil angelegt: {profile.Created:g} · zuletzt geändert: {profile.Updated:g}");
        if (profile.Device is { } d)
        {
            sb.AppendLine(C, $"Gerätekontext der letzten Messung: {d.Devices.Count} Zeigegerät(e), Skalierung {d.DpiScale:P0}");
        }

        sb.AppendLine().AppendLine("Noten 1–6 (vorläufig, ohne Vergleichswerte). Ein Durchgang ist kein Wirksamkeitsnachweis.").AppendLine();
        foreach (var e in profile.History.Reverse())
        {
            sb.AppendLine(C, $"## {e.Date:g} – {e.Kind}").AppendLine();
            foreach (var change in e.Changes)
            {
                sb.AppendLine(C, $"- {change}");
            }

            if (e.Grades.Count > 0)
            {
                sb.AppendLine().AppendLine("| Test | vorher / ohne | nachher / mit |").AppendLine("|---|---:|---:|");
                foreach (var g in e.Grades)
                {
                    sb.AppendLine(C, $"| {testName(g.Test)} | {Grade(g.Before)} | {Grade(g.After)} |");
                }
            }

            sb.AppendLine();
        }

        if (profile.History.Count == 0)
        {
            sb.AppendLine("Noch keine Einträge.");
        }

        return sb.ToString();
    }

    private static string Grade(double? value) => value is { } v ? v.ToString("0.0", C) : "–";
}
