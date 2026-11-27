namespace Hackdot.Core.Models.Missions;

/// <summary>The simulated phishing mails (<c>Data/Mail/phishing.json</c>).</summary>
public sealed class PhishingDefinition
{
    public int SchemaVersion { get; set; } = 1;

    public List<PhishingMail> Mails { get; set; } = [];
}

/// <summary>
/// A fake mail that tries to trick the player – a training exercise like the ones real companies run. The player can
/// report it (and earn <see cref="Points"/>) or fall for it (<see cref="Bait"/>); either way the red flags are shown.
/// </summary>
public sealed class PhishingMail
{
    /// <summary>Stable id; the player's verdict is saved under it.</summary>
    public required string Id { get; set; }

    /// <summary>The mission whose solving brings this mail – it arrives together with the reply.</summary>
    public required string ArrivesAfter { get; set; }

    /// <summary>The name the mail pretends to come from. Often copies a real colleague.</summary>
    public required string From { get; set; }

    /// <summary>The real sender address – the first thing to check.</summary>
    public required string Address { get; set; }

    public required LocalizedText Subject { get; set; }

    public required LocalizedText Body { get; set; }

    /// <summary>What the link says, e.g. a real-looking DotTech address.</summary>
    public string? LinkText { get; set; }

    /// <summary>Where the link really goes (shown when the player checks it).</summary>
    public string? LinkUrl { get; set; }

    /// <summary>An attachment name, e.g. <c>salary_2026.pdf.exe</c>.</summary>
    public string? Attachment { get; set; }

    /// <summary>The button that falls for it, e.g. "Keep my mailbox" or "Open the attachment".</summary>
    public required LocalizedText Bait { get; set; }

    /// <summary>What gives the mail away – shown after reporting or falling for it.</summary>
    public List<LocalizedText> RedFlags { get; set; } = [];

    /// <summary>Points for reporting it.</summary>
    public int Points { get; set; } = 50;
}
