using Arcadia.Models;
using Arcadia.Services;
using Xunit;

namespace Arcadia.Tests;

/// <summary>"Ce jour-là", "La cave", "Ton ADN de joueur" and the Arcadia rank.</summary>
public class InsightsTests
{
    private static readonly DateTime Now = new(2026, 12, 10, 18, 0, 0);

    private static Game G(string name, params (DateTime Start, long Seconds)[] sessions)
    {
        var g = new Game { Name = name, LaunchTarget = name + ".exe", AddedAt = new DateTime(2024, 1, 1) };
        foreach (var (start, seconds) in sessions) g.Sessions.Add(new PlaySession { Start = start, Seconds = seconds });
        g.PlayTimeSeconds = g.Sessions.Sum(s => s.Seconds);
        if (g.Sessions.Count > 0) g.LastPlayedAt = g.Sessions.Max(s => s.Start);
        return g;
    }

    [Fact]
    public void MemoriesFindTheSameDayOneYearAgo()
    {
        var elden = G("Elden Ring", (new DateTime(2025, 12, 10, 21, 0, 0), 3 * 3600));
        var other = G("Balatro", (new DateTime(2025, 12, 11, 21, 0, 0), 3600));
        var memories = Memories.Build(new[] { elden, other }, Now);
        Assert.Equal("IL Y A UN AN JOUR POUR JOUR", memories[0].Kicker);
        Assert.Contains("Elden Ring", memories[0].Text);
        Assert.Same(elden, memories[0].Game);
    }

    [Fact]
    public void MemoriesFallBackOnRecords()
    {
        var game = G("Hades", (new DateTime(2026, 3, 8, 14, 0, 0), 7 * 3600 + 12 * 60));
        var memories = Memories.Build(new[] { game }, Now);
        Assert.NotEmpty(memories);
        Assert.All(memories, m => Assert.Same(game, m.Game));
        Assert.Contains(memories, m => m.Kicker == "TA PLUS LONGUE SESSION" && m.Text == "7 h 12 sur Hades, un dimanche de mars");
        Assert.Empty(Memories.Build(Array.Empty<Game>(), Now));
    }

    [Fact]
    public void DayPhraseNamesOlderYears()
    {
        Assert.Equal("le dimanche 9 mars 2025", Memories.DayPhrase(new DateTime(2025, 3, 9), Now));
        Assert.Equal("hier", Memories.DayPhrase(Now.Date.AddDays(-1), Now));
    }

    [Fact]
    public void TheCaveHoldsForgottenAndNeverPlayedGames()
    {
        var old = G("Balatro", (Now.AddDays(-214), 3600));
        var recent = G("Hades", (Now.AddDays(-3), 3600));
        var never = G("Celeste");
        never.AddedAt = Now.AddDays(-60);
        var justAdded = G("Tunic");
        justAdded.AddedAt = Now.AddDays(-2);
        var finished = G("Inside", (Now.AddDays(-400), 3600));
        finished.Status = GameStatus.Finished;
        var hidden = G("Hidden", (Now.AddDays(-400), 3600));
        hidden.IsHidden = true;

        var cave = Cellar.Find(new[] { old, recent, never, justAdded, finished, hidden }, Now);
        Assert.Equal(new[] { "Balatro", "Celeste" }, cave.Select(c => c.Game.Name));
        Assert.Equal("214 jours sans nouvelles", cave[0].Text);
        Assert.Equal("214 j", cave[0].Badge);
        Assert.True(cave[1].NeverPlayed);
        Assert.Equal("1 jeu jamais lancé occupe 12 Go  ·  1 jeu délaissé depuis plus de 3 mois", Cellar.Summary(cave, 12L * 1024 * 1024 * 1024));
        Assert.Equal("1 jeu jamais lancé  ·  1 jeu délaissé depuis plus de 3 mois", Cellar.Summary(cave, null));
        Assert.Same(Cellar.Pick(cave, Now), Cellar.Pick(cave, Now));
        Assert.NotSame(Cellar.Pick(cave, Now), Cellar.Pick(cave, Now, 1));
    }

    [Fact]
    public void FolderSizeAddsTheFilesAndRefusesDriveRoots()
    {
        var dir = Path.Combine(Path.GetTempPath(), "arcadia-cave-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(dir, "sub"));
        try
        {
            File.WriteAllBytes(Path.Combine(dir, "a.bin"), new byte[1000]);
            File.WriteAllBytes(Path.Combine(dir, "sub", "b.bin"), new byte[500]);
            Assert.Equal(1500, Cellar.FolderSize(dir));
            Assert.Null(Cellar.FolderSize(Path.GetPathRoot(dir)));
            Assert.Null(Cellar.FolderSize(null));
            Assert.Null(Cellar.FolderSize(Path.Combine(dir, "missing")));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void PlayerDnaReadsGenresHoursAndDays()
    {
        var a = G("A", (new DateTime(2026, 12, 9, 23, 30, 0), 2 * 3600), (new DateTime(2026, 12, 8, 23, 0, 0), 3600));
        a.Genres = "Action, RPG";
        var b = G("B", (new DateTime(2026, 12, 7, 22, 15, 0), 1800));
        b.Genres = "rpg / Stratégie";
        var dna = PlayerDna.Build(new[] { a, b }, Now);

        Assert.Equal("RPG", dna.Genres[0].Genre, ignoreCase: true);
        Assert.Equal(1, dna.Genres[0].Value);
        Assert.InRange(dna.Genres[2].Value, 0.3, 0.99); // square root scale
        Assert.Equal(3, dna.Genres.Count);
        Assert.Equal(1, dna.Hours[23]);
        Assert.Equal("Joueur nocturne", dna.Chronotype);
        Assert.Equal(3, dna.BestStreak);
        Assert.Equal(3, dna.DaysPlayed);
        Assert.Equal(DayOfWeek.Monday, dna.Days[0].Day.DayOfWeek);
        Assert.Equal(Now.Date, dna.Days[^1].Day);
        Assert.Equal(2 * 3600, dna.Days.Single(d => d.Day == new DateTime(2026, 12, 9)).Seconds);
        Assert.Same(a, dna.HeartGame);
        Assert.Equal("Le Fidèle", dna.Archetype);
    }

    [Fact]
    public void RankLevelsAndTiers()
    {
        Assert.Equal(0, ArcadiaRank.XpForLevel(1));
        Assert.Equal(100, ArcadiaRank.XpForLevel(2));
        Assert.Equal(1, ArcadiaRank.LevelOf(99));
        Assert.Equal(2, ArcadiaRank.LevelOf(100));
        for (var level = 1; level < 80; level++) Assert.Equal(level, ArcadiaRank.LevelOf(ArcadiaRank.XpForLevel(level)));
        Assert.Equal("Recrue", ArcadiaRank.TierOf(4).Name);
        Assert.Equal("Bronze", ArcadiaRank.TierOf(5).Name);
        Assert.Equal("Légende", ArcadiaRank.TierOf(99).Name);
        Assert.Null(ArcadiaRank.NextTierOf(60));
    }

    [Fact]
    public void RankCountsPlayingAndUsingArcadia()
    {
        var game = G("Elden Ring", (Now.AddDays(-1), 10 * 3600), (Now.AddDays(-2), 30));
        game.Status = GameStatus.Finished;
        var rank = ArcadiaRank.Compute(new[] { game }, new[] { TrophyTier.Bronze, TrophyTier.Or }, daysOfUse: 3);
        // 10 h → 100, 1 session (the 30 s one does not count) → 20, 3 days → 90, finished → 150, trophies → 300, library → 5
        Assert.Equal(100 + 20 + 90 + 150 + 300 + 5, rank.Xp);
        Assert.Equal(ArcadiaRank.LevelOf(rank.Xp), rank.Level);
        Assert.InRange(rank.LevelProgress, 0, 1);
        Assert.StartsWith(rank.Tier.Name, rank.Title);
        var more = ArcadiaRank.Compute(new[] { game }, new[] { TrophyTier.Bronze, TrophyTier.Or }, daysOfUse: 4);
        Assert.True(more.Xp > rank.Xp);
    }
}
