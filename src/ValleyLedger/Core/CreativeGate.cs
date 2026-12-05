namespace ValleyLedger.Core;

/// <summary>Only a host policy replying to this join's nonce may enable local creative actions.</summary>
internal sealed class CreativeGate
{
    public string Nonce { get; private set; } = "";
    public string Session { get; private set; } = "";
    public long Host { get; private set; }
    public bool Enabled { get; private set; }

    public void Begin(long host)
    {
        Reset(); Host = host; Nonce = Guid.NewGuid().ToString("N");
    }
    public bool Apply(long sender, string nonce, string session, bool enabled)
    {
        if (Host == 0 || sender != Host || string.IsNullOrEmpty(Nonce) || nonce != Nonce || string.IsNullOrWhiteSpace(session)) return false;
        if (Session.Length > 0 && session != Session) return false;
        Session = session; Enabled = enabled; return true;
    }
    public void Reset() { Nonce = ""; Session = ""; Host = 0; Enabled = false; }
    public static bool ValidAmount(int amount) => amount is >= 1 and <= 9999;
    public static bool ValidQuality(int quality) => quality is 0 or 1 or 2 or 4;
}
