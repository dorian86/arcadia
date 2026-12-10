using Arcadia.Models;
using Arcadia.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Arcadia.ViewModels;

/// <summary>
/// "Ce jour-là" (memories), "La cave" (forgotten games), "Ton ADN de joueur", the Arcadia rank and the launch
/// ceremony of ARCADIA+.
/// </summary>
public partial class MainViewModel
{
    // ---- Ce jour-là ----------------------------------------------------------------------------
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasMemories))]
    private List<Memory> _memories = new();

    public bool HasMemories => Memories.Count > 0;

    // ---- La cave ---------------------------------------------------------------------------------
    private List<ForgottenGame> _cave = new();
    private int _caveOffset;
    private readonly Dictionary<string, long?> _folderSizes = new();
    private bool _sizingCave;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasCave))]
    private ForgottenGame? _caveSpotlight;

    [ObservableProperty] private List<ForgottenGame> _caveOthers = new();
    [ObservableProperty] private string _caveSummary = "";

    public bool HasCave => CaveSpotlight != null;

    private void RefreshInsights(List<Game> all)
    {
        if (Section != Section.Home) return;
        var now = DateTime.Now;
        var memories = Services.Memories.Build(Library.Games, now);
        if (!memories.SequenceEqual(Memories)) Memories = memories;

        var cave = Cellar.Find(all, now);
        if (!cave.Select(c => (c.Game, c.Days)).SequenceEqual(_cave.Select(c => (c.Game, c.Days))))
        {
            _cave = cave;
            ShowCave();
            _ = SizeCaveAsync();
        }
    }

    private void ShowCave()
    {
        var spot = Cellar.Pick(_cave, DateTime.Now, _caveOffset);
        CaveSpotlight = spot;
        CaveOthers = _cave.Where(c => c != spot).Take(5).ToList();
        CaveSummary = Cellar.Summary(_cave, NeverPlayedBytes());
    }

    private long? NeverPlayedBytes()
    {
        long total = 0;
        var any = false;
        foreach (var f in _cave.Where(c => c.NeverPlayed))
            if (_folderSizes.TryGetValue(f.Game.Id, out var size) && size is > 0) { total += size.Value; any = true; }
        return any ? total : null;
    }

    /// <summary>Measures the folders of the games never played, in the background (read only).</summary>
    private async Task SizeCaveAsync()
    {
        if (_sizingCave) return;
        _sizingCave = true;
        try
        {
            var todo = _cave.Where(c => c.NeverPlayed && !_folderSizes.ContainsKey(c.Game.Id))
                .Select(c => (c.Game.Id, Dir: c.Game.InstallDir)).ToList();
            foreach (var (id, dir) in todo)
            {
                _folderSizes[id] = await Task.Run(() => Cellar.FolderSize(dir));
                CaveSummary = Cellar.Summary(_cave, NeverPlayedBytes());
            }
        }
        catch (Exception ex) { Log.Warn($"Cave sizes: {ex.Message}"); }
        finally { _sizingCave = false; }
    }

    [RelayCommand]
    private void NextCaveGame()
    {
        if (_cave.Count < 2) return;
        _caveOffset++;
        ShowCave();
        Sound.Play(Sfx.Tick);
    }

    // ---- Ton ADN de joueur -------------------------------------------------------------------------
    [RelayCommand]
    private void OpenPlayerDna()
    {
        if (Dialogs.OfType<PlayerDnaViewModel>().Any()) return;
        Dialogs.Add(new PlayerDnaViewModel(this));
        Sound.Play(Sfx.Open);
    }

    // ---- Rang Arcadia ---------------------------------------------------------------------------------
    [ObservableProperty, NotifyPropertyChangedFor(nameof(RankChipText), nameof(RankFill), nameof(RankProgressWidth), nameof(RankTooltip))]
    private ArcadiaRank? _rank;

    public string RankChipText => Rank == null ? "Game Launcher" : $"{Rank.Title}  ·  Niv. {Rank.Level}";
    public System.Windows.Media.Brush? RankFill => Rank == null ? null : RankViewModel.BrushOf(Rank.Tier);
    /// <summary>Width of the progress bar under the rank (out of 80 px).</summary>
    public double RankProgressWidth => Rank == null ? 0 : Math.Max(3, 80 * Rank.LevelProgress);
    public string RankTooltip => Rank == null ? "" : $"Rang Arcadia : {Rank.Title}, niveau {Rank.Level} ({Rank.Xp:N0} XP). Encore {Rank.XpToNextLevel:N0} XP pour le niveau suivant.";

    /// <summary>Counts today as a day of use of Arcadia (once a day).</summary>
    private void CountDayOfUse()
    {
        var today = DateTime.Today;
        if (Settings.LastDayOfUse?.Date == today) return;
        Settings.LastDayOfUse = today;
        Settings.DaysOfUse++;
    }

    private IEnumerable<TrophyTier> UnlockedTrophyTiers() =>
        TrophyService.All.Where(t => Trophies.Unlocked.ContainsKey(t.Id)).Select(t => t.Tier);

    /// <summary>Recomputes the rank; a new level is announced, a new rank is celebrated.</summary>
    public void UpdateRank(bool announce = true)
    {
        try
        {
            CountDayOfUse();
            var rank = ArcadiaRank.Compute(Library.Games.ToList(), UnlockedTrophyTiers(), Settings.DaysOfUse);
            Rank = rank;
            var seen = Settings.RankLevelSeen;
            if (seen == rank.Level) return;
            Settings.RankLevelSeen = rank.Level;
            if (seen == 0 || rank.Level < seen || !announce) return; // first computation: no fanfare for the whole past
            var oldTier = ArcadiaRank.TierOf(seen);
            Log.Info($"Arcadia rank: level {seen} -> {rank.Level} ({rank.Title})");
            if (oldTier != rank.Tier)
            {
                Sound.Play(Sfx.Trophy);
                if (!Dialogs.OfType<RankViewModel>().Any()) Dialogs.Add(new RankViewModel(this, promotedFrom: oldTier));
            }
            else
            {
                Sound.Play(Sfx.Trophy);
                ShowToast($"Niveau {rank.Level} atteint ! Rang {rank.Title}", ToastKind.Success, "Voir", OpenRank, seconds: 8);
            }
        }
        catch (Exception ex) { Log.Warn($"Rank: {ex.Message}"); }
    }

    [RelayCommand]
    private void OpenRank()
    {
        if (Dialogs.OfType<RankViewModel>().Any()) return;
        Rank ??= ArcadiaRank.Compute(Library.Games.ToList(), UnlockedTrophyTiers(), Settings.DaysOfUse);
        Dialogs.Add(new RankViewModel(this));
        Sound.Play(Sfx.Open);
    }

    // ---- Lancement cérémonial (ARCADIA+) ------------------------------------------------------------------
    /// <summary>
    /// Asks the window to play the launch ceremony of a game; it calls the action to start the game during it.
    /// </summary>
    public event Action<Game, Action>? LaunchCeremonyRequested;

    private Game? _ceremonyGame;

    private bool WantsCeremony => LaunchCeremonyRequested != null && Settings.ArcadiaPlus && Settings.LaunchCeremony
                                  && !IsTvMode && !IsShellTheme;
}
