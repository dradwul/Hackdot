using Hackdot.Core.Models.Missions;
using Hackdot.Core.Services.Missions;

namespace Hackdot.Core.Tests;

public class PhishingTests
{
    private static readonly MissionCatalog Catalog = MissionCatalog.LoadEmbedded();

    private static readonly DateTime Afternoon = new(2026, 11, 27, 15, 0, 0);

    private static GameState SolvedUpTo(string missionId)
    {
        var state = new GameState(Catalog);

        foreach (var mission in Catalog.Missions)
        {
            state.Activate(mission);
            state.SubmitFlag(mission.Flag);

            if (mission.Id == missionId)
            {
                break;
            }
        }

        return state;
    }

    [Fact]
    public void PhishingMails_AreWellFormed()
    {
        Assert.NotEmpty(Catalog.Phishing);
        Assert.Equal(Catalog.Phishing.Count, Catalog.Phishing.Select(phish => phish.Id).Distinct().Count());

        foreach (var phish in Catalog.Phishing)
        {
            Assert.NotNull(Catalog.Find(phish.ArrivesAfter));
            Assert.False(phish.Address.EndsWith("@" + MissionMail.Domain, StringComparison.Ordinal), phish.Id);
            Assert.True(phish.RedFlags.Count >= 2, phish.Id);
            Assert.True(phish.Points > 0, phish.Id);
            Assert.False(string.IsNullOrWhiteSpace(phish.Bait.Get()), phish.Id);
        }
    }

    [Fact]
    public void RealMails_AlwaysComeFromDotTech()
    {
        foreach (var mail in Catalog.Missions.SelectMany(mission => mission.Mails))
        {
            Assert.EndsWith("@" + MissionMail.Domain, mail.SenderAddress);
        }

        Assert.Equal("vera.lind@dottech.example", Catalog.Missions[0].Mails[0].SenderAddress);
    }

    [Fact]
    public void APhishingMail_ArrivesWithTheReplyToItsMission()
    {
        var phish = Catalog.Phishing.First(phish => phish.Id == "mailbox-full");

        Assert.DoesNotContain(SolvedUpTo("first-steps").Inbox, message => message.Phishing == phish);

        var inbox = SolvedUpTo(phish.ArrivesAfter).Inbox;
        var message = Assert.Single(inbox, message => message.Phishing == phish);
        Assert.True(message.IsPhishing);
        Assert.Equal(phish.Address, message.Address);

        // The next job stays on top; the phishing mail comes right after it.
        Assert.True(inbox[0].IsAssignment);
        Assert.Same(message, inbox[1]);
    }

    [Fact]
    public void ReportingAPhish_EarnsItsPoints_AndOnlyTheFirstDecisionCounts()
    {
        var state = SolvedUpTo("sloppy-intern");
        var phish = Catalog.Phishing.First(phish => phish.Id == "mailbox-full");
        var before = state.TotalScore;

        Assert.True(state.Report(phish));
        Assert.Equal(before + phish.Points, state.TotalScore);
        Assert.False(state.FallFor(phish));
        Assert.Equal(PhishingVerdict.Reported, state.Verdict(phish));
    }

    [Fact]
    public void FallingForAPhish_EarnsNothing()
    {
        var state = SolvedUpTo("sloppy-intern");
        var phish = Catalog.Phishing.First(phish => phish.Id == "mailbox-full");
        var before = state.TotalScore;

        Assert.True(state.FallFor(phish));
        Assert.False(state.Report(phish));
        Assert.Equal(before, state.TotalScore);
        Assert.Equal(PhishingVerdict.Fooled, state.Verdict(phish));
    }

    [Fact]
    public void Verdicts_AreSaved()
    {
        var state = SolvedUpTo("sloppy-intern");
        state.Report(Catalog.Phishing.First(phish => phish.Id == "mailbox-full"));

        var restored = new GameState(Catalog, GameState.DeserializeSnapshot(GameState.SerializeSnapshot(state.ToSnapshot())));

        Assert.Equal(PhishingVerdict.Reported, restored.Verdict(Catalog.Phishing.First(phish => phish.Id == "mailbox-full")));
    }

    [Fact]
    public void ReportingEveryPhish_EarnsTheAchievements()
    {
        var state = SolvedUpTo(Catalog.Missions[^1].Id);
        state.Achievements.CheckMissions(state, Afternoon);

        state.Report(Catalog.Phishing[0]);
        Assert.Equal(["phish-finder"], state.Achievements.CheckMissions(state, Afternoon).Select(a => a.Id));

        foreach (var phish in Catalog.Phishing)
        {
            state.Report(phish);
        }

        Assert.Equal(["unphishable"], state.Achievements.CheckMissions(state, Afternoon).Select(a => a.Id));
    }

    [Fact]
    public void BeingFooledOnce_MeansNoUnphishable()
    {
        var state = SolvedUpTo(Catalog.Missions[^1].Id);
        state.FallFor(Catalog.Phishing[0]);

        foreach (var phish in Catalog.Phishing)
        {
            state.Report(phish);
        }

        Assert.DoesNotContain("unphishable", state.Achievements.CheckMissions(state, Afternoon).Select(a => a.Id));
    }
}
