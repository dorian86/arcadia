using System.Windows.Media;
using Arcadia.Models;
using Arcadia.Services;
using CommunityToolkit.Mvvm.Input;

namespace Arcadia.ViewModels;

/// <summary>One rank of the ladder in the rank window.</summary>
public sealed class RankStep
{
    public required RankTier Tier { get; init; }
    public bool Reached { get; init; }
    public bool IsCurrent { get; init; }
    public string Name => Tier.Name;
    public string LevelText => $"Niv. {Tier.FromLevel}";
    public Brush Fill => RankViewModel.BrushOf(Tier);
    public double Opacity => Reached ? 1 : 0.38;
}

/// <summary>The "Rang Arcadia" window (also opened, with a fanfare, when a new rank is reached).</summary>
public sealed partial class RankViewModel
{
    private readonly MainViewModel _main;

    public RankViewModel(MainViewModel main, RankTier? promotedFrom = null, ArcadiaRank? rank = null)
    {
        _main = main;
        Rank = rank ?? main.Rank ?? ArcadiaRank.Compute(main.Library.Games.ToList(), Array.Empty<TrophyTier>(), main.Settings.DaysOfUse);
        PromotedFrom = promotedFrom;
        Steps = ArcadiaRank.Tiers.Select(t => new RankStep { Tier = t, Reached = Rank.Level >= t.FromLevel, IsCurrent = t == Rank.Tier }).ToList();
        var max = Math.Max(1, Rank.Sources.Max(s => s.Xp));
        Sources = Rank.Sources.Select(s => new BarItem { Label = s.Label, Value = $"{s.Xp:N0} XP", Ratio = Math.Max(0.015, s.Xp / (double)max), Tooltip = s.Detail, Glyph = s.Glyph }).ToList();
    }

    public ArcadiaRank Rank { get; }
    public RankTier? PromotedFrom { get; }
    public bool IsPromotion => PromotedFrom != null;
    public string PromotionText => PromotedFrom == null ? "" : $"{From(PromotedFrom.Name)} à {Rank.Tier.Name} : bravo !";

    /// <summary>"D'Or", "De Bronze".</summary>
    public static string From(string name) => "AEIOUÉaeioué".Contains(name[0]) ? "D'" + name : "De " + name;

    public string Title => Rank.Title;
    public string TierName => Rank.Tier.Name.ToUpperInvariant();
    public string LevelText => $"Niveau {Rank.Level}";
    public string XpText => $"{Rank.Xp:N0} XP";
    public double Progress => Rank.LevelProgress;
    public string NextLevelText => $"Encore {Rank.XpToNextLevel:N0} XP pour le niveau {Rank.Level + 1}";
    public string NextTierText => Rank.NextTier is { } next
        ? $"Prochain rang : {next.Name}, au niveau {next.FromLevel} (encore {Math.Max(0, ArcadiaRank.XpForLevel(next.FromLevel) - Rank.Xp):N0} XP)"
        : "Tu as atteint le rang le plus haut d'Arcadia.";
    public Brush Fill => BrushOf(Rank.Tier);
    public Color Glow => (Color)ColorConverter.ConvertFromString(Rank.Tier.Color);
    public string Glyph => Rank.Tier.Glyph;

    public List<RankStep> Steps { get; }
    public List<BarItem> Sources { get; }

    public static Brush BrushOf(RankTier tier)
    {
        var brush = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(tier.Color), (Color)ColorConverter.ConvertFromString(tier.Color2), 45);
        brush.Freeze();
        return brush;
    }

    [RelayCommand]
    private void Close() => _main.CloseDialog(this);
}

/// <summary>"Ton ADN de joueur": a card drawn from the library, exported as an image by the dialog.</summary>
public sealed partial class PlayerDnaViewModel
{
    private readonly MainViewModel _main;

    public PlayerDnaViewModel(MainViewModel main)
    {
        _main = main;
        Dna = PlayerDna.Build(main.Library.Games, DateTime.Now);
        Rank = main.Rank;
    }

    public PlayerDna Dna { get; }
    public ArcadiaRank? Rank { get; }
    public bool HasRank => Rank != null;
    public string RankTitle => Rank?.Title ?? "";
    public Brush? RankFill => Rank == null ? null : RankViewModel.BrushOf(Rank.Tier);
    public string RankGlyph => Rank?.Tier.Glyph ?? "";

    public string Archetype => Dna.Archetype;
    public string ArchetypeText => Dna.ArchetypeText;
    public string Chronotype => Dna.Chronotype;
    public string ChronotypeText => Dna.ChronotypeText;
    public bool HasGenres => Dna.Genres.Count >= 3;
    public bool HasFewGenres => !HasGenres;
    public string TotalTime => Dna.TotalSeconds > 0 ? Format.Duration(Dna.TotalSeconds) : "0 h";
    public string GamesPlayed => Dna.GamesPlayed.ToString(Format.Fr);
    public string DaysPlayed => Dna.DaysPlayed.ToString(Format.Fr);
    public string BestStreak => Dna.BestStreak <= 1 ? $"{Dna.BestStreak} jour" : $"{Dna.BestStreak} jours";
    public string FavoriteDay => Dna.FavoriteDay is DayOfWeek d ? Format.Fr.TextInfo.ToTitleCase(Format.Fr.DateTimeFormat.GetDayName(d)) : "—";
    public Game? HeartGame => Dna.HeartGame;
    public string HeartText => Dna.HeartGame == null ? "" : Format.Duration(Dna.HeartGame.PlayTimeSeconds);
    public string DateText => "Arcadia · " + DateTime.Today.ToString("d MMMM yyyy", Format.Fr);
    public string PlayerName => Environment.UserName;

    [RelayCommand]
    private void Close() => _main.CloseDialog(this);
}
