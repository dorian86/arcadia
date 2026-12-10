using Arcadia.Models;

namespace Arcadia.Services;

/// <summary>A rank of Arcadia: reached at a level, with its own colours.</summary>
public sealed record RankTier(string Name, int FromLevel, string Color, string Color2, string Glyph);

/// <summary>Where the XP comes from (shown in the rank window).</summary>
public sealed record XpSource(string Label, string Detail, long Xp, string Glyph);

/// <summary>
/// The Arcadia rank: experience earned by playing and by using Arcadia, turned into levels and ranks.
/// Computed from the library each time (only the days Arcadia was opened are counted apart).
/// </summary>
public sealed class ArcadiaRank
{
    public static readonly IReadOnlyList<RankTier> Tiers = new List<RankTier>
    {
        new("Recrue", 1, "#C9D1DC", "#4B5563", ""),
        new("Bronze", 5, "#F2B27A", "#7A3E1D", ""),
        new("Argent", 10, "#F4F7FB", "#7C8899", ""),
        new("Or", 16, "#FFE58A", "#A86B00", ""),
        new("Platine", 23, "#B8FFF3", "#1E8C80", ""),
        new("Diamant", 31, "#BFE3FF", "#2747C9", ""),
        new("Maître", 41, "#E7C2FF", "#5B1FC2", ""),
        new("Légende", 55, "#FFC2DA", "#D6334F", ""),
    };

    // ---- XP rules ----
    public const int XpPerHour = 10;
    public const int XpPerSession = 20;
    public const int XpPerDayOfUse = 30;
    public const int XpPerFinished = 150;
    public const int XpPerGame = 5;
    public const int MaxGamesXp = 500;
    public const int XpPerAchievement = 2;

    public static int TrophyXp(TrophyTier tier) => tier switch
    {
        TrophyTier.Bronze => 50,
        TrophyTier.Argent => 100,
        TrophyTier.Or => 250,
        _ => 600,
    };

    /// <summary>Total XP needed to reach a level (level 1 = 0 XP).</summary>
    public static long XpForLevel(int level) => level <= 1 ? 0 : 50L * (level - 1) * (level - 1) + 50L * (level - 1);

    public static int LevelOf(long xp)
    {
        var level = 1;
        while (XpForLevel(level + 1) <= xp) level++;
        return level;
    }

    public static RankTier TierOf(int level) => Tiers.Last(t => t.FromLevel <= level);
    public static RankTier? NextTierOf(int level) => Tiers.FirstOrDefault(t => t.FromLevel > level);

    public long Xp { get; private init; }
    public int Level { get; private init; }
    public RankTier Tier { get; private init; } = Tiers[0];
    public RankTier? NextTier { get; private init; }
    public List<XpSource> Sources { get; private init; } = new();

    /// <summary>Progress inside the current level (0-1).</summary>
    public double LevelProgress
    {
        get
        {
            var from = XpForLevel(Level);
            var to = XpForLevel(Level + 1);
            return Math.Clamp((Xp - from) / (double)Math.Max(1, to - from), 0, 1);
        }
    }

    public long XpToNextLevel => Math.Max(0, XpForLevel(Level + 1) - Xp);

    /// <summary>"Or 2": the rank and the step inside it (the level counted from the start of the rank).</summary>
    public string Title => $"{Tier.Name} {Level - Tier.FromLevel + 1}";

    public static ArcadiaRank Compute(IReadOnlyCollection<Game> games, IEnumerable<TrophyTier> trophies, int daysOfUse)
    {
        var shown = games.Where(g => !g.IsHidden).ToList();
        var hours = shown.Sum(g => g.PlayTimeSeconds) / 3600.0;
        var sessions = shown.Sum(g => g.Sessions.Count(s => s.Seconds >= 60));
        var finished = shown.Count(g => g.Status == GameStatus.Finished);
        var library = shown.Count(g => g.IsShown);
        var achievements = shown.Where(g => g.HasAchievements).Sum(g => g.AchievementsUnlocked);
        var trophyList = trophies.ToList();

        var sources = new List<XpSource>
        {
            new("Temps de jeu", $"{Math.Floor(hours):N0} h × {XpPerHour} XP", (long)(hours * XpPerHour), ""),
            new("Parties lancées avec Arcadia", $"{sessions:N0} × {XpPerSession} XP", sessions * (long)XpPerSession, ""),
            new("Jours d'utilisation d'Arcadia", $"{daysOfUse:N0} × {XpPerDayOfUse} XP", daysOfUse * (long)XpPerDayOfUse, ""),
            new("Jeux terminés", $"{finished:N0} × {XpPerFinished} XP", finished * (long)XpPerFinished, ""),
            new("Trophées Arcadia", $"{trophyList.Count:N0} trophées (50 à 600 XP)", trophyList.Sum(t => (long)TrophyXp(t)), ""),
            new("Succès débloqués", $"{achievements:N0} × {XpPerAchievement} XP", achievements * (long)XpPerAchievement, ""),
            new("Bibliothèque", $"{library:N0} jeux × {XpPerGame} XP (max {MaxGamesXp})", Math.Min(MaxGamesXp, library * (long)XpPerGame), ""),
        };
        var xp = sources.Sum(s => s.Xp);
        var level = LevelOf(xp);
        return new ArcadiaRank
        {
            Xp = xp,
            Level = level,
            Tier = TierOf(level),
            NextTier = NextTierOf(level),
            Sources = sources.OrderByDescending(s => s.Xp).ToList(),
        };
    }
}
