namespace Hackdot.Core.Models.Missions;

/// <summary>The promotion mails in <c>Data/Mail/promotions.json</c>.</summary>
public sealed class PromotionDefinition
{
    public int SchemaVersion { get; set; } = 1;

    public List<PromotionMail> Mails { get; set; } = [];
}

/// <summary>A mail that arrives when the player reaches a new rank – usually Vera with the good news.</summary>
public sealed class PromotionMail
{
    /// <summary>The id of the rank it congratulates on, e.g. <c>junior</c>.</summary>
    public required string Rank { get; set; }

    /// <summary>The sender's name. Names are never translated.</summary>
    public required string From { get; set; }

    /// <summary>The sender's address. Leave it out for <c>firstname.lastname@dottech.example</c>.</summary>
    public string? Address { get; set; }

    public string SenderAddress =>
        Address ?? string.Join('.', From.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries)) + "@" + MissionMail.Domain;

    public LocalizedText? Role { get; set; }

    public required LocalizedText Subject { get; set; }

    /// <summary>Paragraphs separated by blank lines; <c>{player}</c> is the player's first name.</summary>
    public required LocalizedText Body { get; set; }
}
