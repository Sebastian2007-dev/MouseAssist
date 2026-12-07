namespace MouseAssist.Diagnostics.Trials;

/// <summary>Gemeinsame Merkmale eines geplanten Versuchs.</summary>
public interface ITrialSpec
{
    /// <summary>Position im Plan (0-basiert).</summary>
    int Index { get; }

    /// <summary>Übungsversuche fließen nicht in die Auswertung ein (TESTKONZEPT.md, Abschnitt 2).</summary>
    bool IsPractice { get; }
}
