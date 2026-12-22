using Hackdot.Core.Models.Missions;

namespace Hackdot.Core.Services.Missions;

/// <summary>What the player did with a phishing mail.</summary>
public enum PhishingVerdict
{
    /// <summary>Not decided yet.</summary>
    None,

    /// <summary>Spotted and reported – well done.</summary>
    Reported,

    /// <summary>Clicked the link or opened the attachment (in the simulation).</summary>
    Fooled,
}

/// <summary>A mail that has arrived in the player's inbox: a real one from DotTech, or a simulated phishing mail.</summary>
/// <param name="Id">Stable id (<c>mission-id/trigger</c> or <c>phishing/id</c>), used to remember what has been read.</param>
/// <param name="Order">Arrival order: higher arrived later.</param>
/// <param name="Mission">The mission a real mail belongs to (<c>null</c> for phishing).</param>
/// <param name="Phishing">Set for a simulated phishing mail.</param>
public sealed record MailMessage(
    string Id,
    int Order,
    string From,
    string Address,
    LocalizedText? Role,
    LocalizedText Subject,
    LocalizedText Body,
    MissionDefinition? Mission,
    bool IsAssignment,
    PhishingMail? Phishing,
    string? LinkText = null,
    string? LinkUrl = null)
{
    public bool IsPhishing => Phishing is not null;

    /// <summary>Where the link really goes: the hidden address if there is one, otherwise what it says.</summary>
    public string? LinkTarget => LinkUrl ?? LinkText;
}

public static class Mailbox
{
    public static string IdOf(MissionDefinition mission, MissionMail mail) => $"{mission.Id}/{mail.Trigger}";

    public static string IdOf(PhishingMail mail) => $"phishing/{mail.Id}";

    public static string IdOf(PromotionMail mail) => $"rank/{mail.Rank}";

    /// <summary>The promotion mail for a rank.</summary>
    public static string IdOf(Rank rank) => $"rank/{rank.Id}";

    /// <summary>
    /// The mails that have arrived, newest first: a mission's "assigned" mail once it is unlocked, its "solved" mail
    /// once it is solved, phishing mails right after the reply of the mission they follow, and a promotion from Vera
    /// right after the mission that took the player to a new rank. Solving a mission brings the reply, maybe a
    /// promotion and a phishing attempt, and the next job – the job on top.
    /// </summary>
    public static IReadOnlyList<MailMessage> Arrived(GameState state)
    {
        var messages = new List<MailMessage>();

        // The score as it grew, mission by mission – so a promotion lands right after the mission that earned it.
        var score = 0;

        foreach (var mission in state.Catalog.Missions)
        {
            var index = state.Catalog.IndexOf(mission);
            var solved = state.Progress(mission).Completed;
            var scoreBefore = score;
            score += state.Progress(mission).PointsEarned
                + state.Catalog.Phishing.Where(phish => phish.ArrivesAfter == mission.Id && state.Verdict(phish) == PhishingVerdict.Reported).Sum(phish => phish.Points);

            foreach (var rank in Ranks.Between(scoreBefore, score))
            {
                if (state.Catalog.Promotions.FirstOrDefault(mail => mail.Rank == rank.Id) is { } promotion)
                {
                    messages.Add(new MailMessage(
                        IdOf(promotion), (index * 10) + 6, promotion.From, promotion.SenderAddress, promotion.Role,
                        promotion.Subject, promotion.Body, null, false, null));
                }
            }

            foreach (var mail in mission.Mails)
            {
                var (arrived, order) = mail.Trigger switch
                {
                    MissionMail.Assigned => (state.IsUnlocked(mission), index * 10),
                    MissionMail.Solved => (solved, (index * 10) + 5),
                    _ => (false, 0),
                };

                if (arrived)
                {
                    messages.Add(new MailMessage(
                        IdOf(mission, mail), order, mail.From, mail.SenderAddress, mail.Role, mail.Subject, mail.Body,
                        mission, mail.Trigger == MissionMail.Assigned, null, mail.LinkText, mail.LinkUrl));
                }
            }

            if (solved)
            {
                foreach (var phish in state.Catalog.Phishing.Where(phish => phish.ArrivesAfter == mission.Id))
                {
                    messages.Add(new MailMessage(
                        IdOf(phish), (index * 10) + 7, phish.From, phish.Address, null, phish.Subject, phish.Body,
                        null, false, phish, phish.LinkText, phish.LinkUrl));
                }
            }
        }

        return [.. messages.OrderByDescending(message => message.Order)];
    }
}
