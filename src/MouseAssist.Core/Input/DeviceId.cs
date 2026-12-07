namespace MouseAssist.Core.Input;

/// <summary>
/// Opake Geräte-ID (z. B. aus Raw Input), um Messdaten pro Gerät zu trennen.
/// Enthält keine personenbezogenen Daten; Bedeutung legt der Windows-Adapter fest.
/// </summary>
public readonly record struct DeviceId
{
    public DeviceId(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value;
    }

    public string Value { get; }

    public override string ToString() => Value;
}
