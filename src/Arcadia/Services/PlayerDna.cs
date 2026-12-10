using Arcadia.Models;

namespace Arcadia.Services;

/// <summary>"Ton ADN de joueur": the player's profile drawn from the library and the sessions.</summary>
public sealed class PlayerDna
{
    public const int CalendarWeeks = 26;

    /// <summary>Favourite genres (share of the play time, the first one = 1).</summary>
    public List<(string Genre, double Value)> Genres { get; init; } = new();
    /// <summary>Play time started in each hour of the day (0-23), the busiest one = 1.</summary>
    public double[] Hours { get; init; } = new double[24];
    /// <summary>Seconds played each day of the calendar, oldest first (Monday-based weeks, ends today).</summary>
    public List<(DateTime Day, long Seconds)> Days { get; init; } = new();

    public string Archetype { get; init; } = "";
    public string ArchetypeText { get; init; } = "";
    public string Chronotype { get; init; } = "";
    public string ChronotypeText { get; init; } = "";
    public long TotalSeconds { get; init; }
    public int GamesPlayed { get; init; }
    public int DaysPlayed { get; init; }
    public int BestStreak { get; init; }
    public DayOfWeek? FavoriteDay { get; init; }
    public Game? HeartGame { get; init; }
    public bool HasSessions { get; init; }

    public static PlayerDna Build(IEnumerable<Game> games, DateTime now)
    {
        var list = games.Where(g => !g.IsHidden).ToList();
        var sessions = list.SelectMany(g => g.Sessions.Where(s => s.Seconds >= 60).Select(s => (Game: g, Session: s))).ToList();
        var played = list.Where(g => g.PlayTimeSeconds > 0).ToList();
        var total = played.Sum(g => g.PlayTimeSeconds);

        // genres weighted by the hours (a game without hours still counts a little)
        var genreWeight = new Dictionary<string, double>(StringComparer.CurrentCultureIgnoreCase);
        foreach (var g in list)
        {
            var genres = SplitGenres(g.Genres);
            if (genres.Count == 0) continue;
            var weight = (g.PlayTimeSeconds / 3600.0 + 0.5) / genres.Count;
            foreach (var genre in genres) genreWeight[genre] = genreWeight.GetValueOrDefault(genre) + weight;
        }
        var top = genreWeight.OrderByDescending(x => x.Value).Take(6).ToList();
        var maxGenre = top.Count > 0 ? top[0].Value : 1;
        // square root: one genre far ahead should not flatten all the others
        var genreList = top.Select(x => (x.Key, Math.Sqrt(x.Value / maxGenre))).ToList();

        // hours of the day
        var hours = new double[24];
        foreach (var s in sessions) hours[s.Session.Start.Hour] += s.Session.Seconds;
        var maxHour = hours.Max();
        var hourShares = hours.Select(h => maxHour > 0 ? h / maxHour : 0).ToArray();

        // calendar: the last 26 weeks
        var today = now.Date;
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var first = monday.AddDays(-7 * (CalendarWeeks - 1));
        var perDay = sessions.GroupBy(s => s.Session.Start.Date).ToDictionary(g => g.Key, g => g.Sum(x => x.Session.Seconds));
        var days = Enumerable.Range(0, (today - first).Days + 1).Select(i => first.AddDays(i))
            .Select(d => (d, perDay.GetValueOrDefault(d))).ToList();

        var (chrono, chronoText) = ChronotypeOf(hours);
        var (arch, archText) = ArchetypeOf(played, sessions.Select(s => s.Session.Seconds).ToList(), total);
        var favDay = sessions.Count == 0 ? (DayOfWeek?)null
            : sessions.GroupBy(s => s.Session.Start.DayOfWeek).OrderByDescending(g => g.Sum(x => x.Session.Seconds)).First().Key;

        return new PlayerDna
        {
            Genres = genreList,
            Hours = hourShares,
            Days = days,
            Archetype = arch,
            ArchetypeText = archText,
            Chronotype = chrono,
            ChronotypeText = chronoText,
            TotalSeconds = total,
            GamesPlayed = played.Count,
            DaysPlayed = perDay.Count,
            BestStreak = TrophyStats.Streak(perDay.Keys),
            FavoriteDay = favDay,
            HeartGame = played.OrderByDescending(g => g.PlayTimeSeconds).FirstOrDefault(),
            HasSessions = sessions.Count > 0,
        };
    }

    public static List<string> SplitGenres(string? genres) => string.IsNullOrWhiteSpace(genres)
        ? new List<string>()
        : genres.Split(new[] { ',', '/', ';', '|' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(g => g.Length > 1)
            .Select(g => char.ToUpper(g[0], Format.Fr) + g[1..])
            .Distinct(StringComparer.CurrentCultureIgnoreCase).ToList();

    /// <summary>When the player plays the most (by the play time started in each slice of the day).</summary>
    public static (string Name, string Text) ChronotypeOf(double[] hours)
    {
        if (hours.Sum() <= 0) return ("Joueur mystère", "Pas encore assez de sessions pour savoir quand tu joues.");
        double Slice(int from, int to) => Enumerable.Range(from, to - from).Sum(h => hours[h % 24]);
        var slices = new (string Name, string Text, double Value)[]
        {
            ("Lève-tôt", "Tes parties commencent avec le café, le matin.", Slice(5, 11)),
            ("Joueur du midi", "Tu profites de la pause de midi pour jouer.", Slice(11, 14)),
            ("Joueur de l'après-midi", "L'après-midi, c'est ton moment de jeu.", Slice(14, 18)),
            ("Joueur du soir", "Tu joues surtout en soirée, après la journée.", Slice(18, 22)),
            ("Joueur nocturne", "Tes meilleures parties se jouent tard dans la nuit.", Slice(22, 29)),
        };
        var best = slices.OrderByDescending(s => s.Value).First();
        return (best.Name, best.Text);
    }

    /// <summary>The player's style, from how the play time is spread over the games and the sessions.</summary>
    public static (string Name, string Text) ArchetypeOf(List<Game> played, List<long> sessionSeconds, long total)
    {
        if (played.Count == 0) return ("Nouvel arrivant", "Ton histoire de joueur commence à peine.");
        var topShare = played.Max(g => g.PlayTimeSeconds) / (double)Math.Max(1, total);
        var avgSession = sessionSeconds.Count > 0 ? sessionSeconds.Average() : 0;
        if (topShare >= 0.5 && played.Count >= 2) return ("Le Fidèle", "Un jeu de cœur qui occupe plus de la moitié de ton temps de jeu.");
        if (avgSession >= 2.5 * 3600) return ("Le Marathonien", "Tes sessions durent en moyenne plus de deux heures et demie.");
        if (played.Count >= 25 && topShare < 0.2) return ("L'Explorateur", "Tu passes d'un monde à l'autre sans jamais t'arrêter.");
        if (sessionSeconds.Count >= 10 && avgSession < 40 * 60) return ("Le Picoreur", "Des parties courtes, souvent : tu joues par petites touches.");
        if (played.Count >= 10) return ("Le Collectionneur", "Une belle collection de jeux, et du temps pour chacun.");
        return ("L'Aventurier", "Tu prends le temps de vivre tes jeux jusqu'au bout.");
    }
}
