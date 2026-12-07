namespace MouseAssist.Core.Input;

/// <summary>Herkunft eines Ereignisses. Filter dürfen nur auf physische Eingaben wirken.</summary>
public enum InputOrigin
{
    /// <summary>Vom Eingabegerät; nicht als injiziert markiert.</summary>
    Physical = 0,

    /// <summary>Von einer anderen Anwendung per SendInput o. Ä. injiziert.</summary>
    ExternalInjected,

    /// <summary>Von MouseAssist selbst injiziert; muss zur Vermeidung von Rekursion erkannt und durchgereicht werden.</summary>
    SelfInjected,

    /// <summary>Synthetisch für Tests oder Replay erzeugt; erreicht nie das Betriebssystem.</summary>
    Synthetic,
}
