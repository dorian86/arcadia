using Arcadia.Models;

namespace Arcadia.Services;

/// <summary>An installed game that waits in "La cave": never launched, or left aside for a long time.</summary>
public sealed record ForgottenGame(Game Game, int Days, bool NeverPlayed)
{
    public string Text => NeverPlayed
        ? Days >= 2 ? $"Jamais lancé depuis son arrivée il y a {Cellar.DaysText(Days)}" : "Jamais lancé"
        : $"{Cellar.DaysText(Days)} sans nouvelles";

    /// <summary>Short badge: "214 j".</summary>
    public string Badge => NeverPlayed ? "Jamais joué" : $"{Days} j";
}

/// <summary>"La cave": the installed games that were never played, or not for months.</summary>
public static class Cellar
{
    /// <summary>A game not played for this many days goes to the cave.</summary>
    public const int ForgottenAfterDays = 90;
    /// <summary>A game never played goes to the cave once it has been in the library this long.</summary>
    public const int NeverPlayedAfterDays = 14;

    public static List<ForgottenGame> Find(IEnumerable<Game> games, DateTime now)
    {
        var result = new List<ForgottenGame>();
        foreach (var g in games)
        {
            if (!g.IsShown || g.IsMissing || g.IsRunning || g.Status == GameStatus.Finished) continue;
            if (g.LastPlayedAt is DateTime last)
            {
                var days = (int)(now.Date - last.Date).TotalDays;
                if (days >= ForgottenAfterDays) result.Add(new ForgottenGame(g, days, false));
            }
            else if (g.PlayTimeSeconds == 0)
            {
                var days = (int)(now.Date - g.AddedAt.Date).TotalDays;
                if (days >= NeverPlayedAfterDays) result.Add(new ForgottenGame(g, days, true));
            }
        }
        // the longest forgotten first; never played ones by date of arrival
        return result.OrderByDescending(f => f.Days).ThenBy(f => f.Game.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>The game put forward today (the same all day, another one with "Un autre").</summary>
    public static ForgottenGame? Pick(IReadOnlyList<ForgottenGame> cave, DateTime now, int offset = 0)
    {
        if (cave.Count == 0) return null;
        var i = ((now.DayOfYear * 7 + offset) % cave.Count + cave.Count) % cave.Count;
        return cave[i];
    }

    public static string DaysText(int days) => days switch
    {
        < 2 => "1 jour",
        < 730 => $"{days} jours",
        _ => $"{days / 365} ans",
    };

    /// <summary>"12 jeux jamais lancés · 340 Go" (the size only when known).</summary>
    public static string Summary(IReadOnlyList<ForgottenGame> cave, long? neverPlayedBytes)
    {
        var never = cave.Count(f => f.NeverPlayed);
        var parts = new List<string>();
        if (never > 0)
        {
            var text = never == 1 ? "1 jeu jamais lancé" : $"{never} jeux jamais lancés";
            if (neverPlayedBytes is > 0) text += (never == 1 ? " occupe " : " occupent ") + Size(neverPlayedBytes.Value);
            parts.Add(text);
        }
        var aside = cave.Count - never;
        if (aside > 0) parts.Add(aside == 1 ? "1 jeu délaissé depuis plus de 3 mois" : $"{aside} jeux délaissés depuis plus de 3 mois");
        return string.Join("  ·  ", parts);
    }

    public static string Size(long bytes)
    {
        var gb = bytes / 1024.0 / 1024 / 1024;
        if (gb >= 1000) return (gb / 1024).ToString("0.#", Format.Fr) + " To";
        if (gb >= 10) return gb.ToString("0", Format.Fr) + " Go";
        if (gb >= 1) return gb.ToString("0.#", Format.Fr) + " Go";
        return Math.Max(1, bytes / 1024 / 1024).ToString(Format.Fr) + " Mo";
    }

    /// <summary>
    /// Size of an installation folder (read only: the files are listed, never opened). Null when the folder is
    /// unknown or is not a game's own folder (a drive root, the desktop…).
    /// </summary>
    public static long? FolderSize(string? dir, CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) return null;
        var full = Path.GetFullPath(dir).TrimEnd('\\');
        if (Path.GetPathRoot(full)?.TrimEnd('\\') == full) return null;
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile).TrimEnd('\\');
        foreach (var f in new[] { Environment.SpecialFolder.Desktop, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.UserProfile,
                     Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 })
            if (string.Equals(Environment.GetFolderPath(f).TrimEnd('\\'), full, StringComparison.OrdinalIgnoreCase)) return null;
        if (string.Equals(Path.Combine(profile, "Downloads"), full, StringComparison.OrdinalIgnoreCase)) return null;
        try
        {
            long total = 0;
            var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
            foreach (var file in new DirectoryInfo(full).EnumerateFiles("*", options))
            {
                token.ThrowIfCancellationRequested();
                total += file.Length;
            }
            return total;
        }
        catch (OperationCanceledException) { throw; }
        catch { return null; }
    }
}
