using Arcadia.Models;

namespace Arcadia.Services;

/// <summary>A memory shown on the home page ("Il y a un an jour pour jour, tu jouais à…").</summary>
public sealed record Memory(string Glyph, string Kicker, string Text, Game? Game);

/// <summary>"Ce jour-là": anniversaries and records found in the sessions recorded by Arcadia.</summary>
public static class Memories
{
    public static List<Memory> Build(IEnumerable<Game> games, DateTime now, int max = 3)
    {
        var today = now.Date;
        var list = games.Where(g => !g.IsHidden).ToList();
        var sessions = list.SelectMany(g => g.Sessions.Where(s => s.Seconds >= 60).Select(s => (Game: g, Session: s))).ToList();
        var result = new List<Memory>();

        // 1. the same day, one or more years ago (then six months and one month ago)
        foreach (var (date, kicker) in Anniversaries(today))
        {
            var top = sessions.Where(s => s.Session.Start.Date == date)
                .GroupBy(s => s.Game).Select(gr => (Game: gr.Key, Seconds: gr.Sum(x => x.Session.Seconds)))
                .OrderByDescending(x => x.Seconds).FirstOrDefault();
            if (top.Game == null) continue;
            result.Add(new Memory("", kicker, $"tu jouais à {top.Game.Name} ({Format.Duration(top.Seconds)})", top.Game));
            if (result.Count >= 2) break;
        }

        // 2. a game discovered on this day (first session), one or more years ago
        var firsts = list.Select(g => (Game: g, First: g.Sessions.Where(s => s.Seconds >= 60).Select(s => s.Start.Date).DefaultIfEmpty(DateTime.MaxValue).Min()))
            .Where(x => x.First != DateTime.MaxValue).ToList();
        for (var years = 1; years <= 10 && result.Count < max; years++)
        {
            var day = today.AddYears(-years);
            var found = firsts.Where(x => x.First == day).OrderByDescending(x => x.Game.PlayTimeSeconds).FirstOrDefault();
            if (found.Game == null || result.Any(m => m.Game == found.Game)) continue;
            result.Add(new Memory("", YearsAgo(years), $"tu découvrais {found.Game.Name}", found.Game));
        }

        // 3. records: one of them, changing every day
        var records = new List<Memory>();
        var longest = sessions.OrderByDescending(s => s.Session.Seconds).FirstOrDefault();
        if (longest.Game != null && longest.Session.Seconds >= 3600)
            records.Add(new Memory("", "TA PLUS LONGUE SESSION",
                $"{Format.Duration(longest.Session.Seconds)} sur {longest.Game.Name}, {DayPhrase(longest.Session.Start, today)}", longest.Game));

        var bestDay = sessions.GroupBy(s => s.Session.Start.Date)
            .Select(gr => (Day: gr.Key, Seconds: gr.Sum(x => x.Session.Seconds), Game: gr.GroupBy(x => x.Game).OrderByDescending(x => x.Sum(y => y.Session.Seconds)).First().Key))
            .OrderByDescending(x => x.Seconds).FirstOrDefault();
        if (bestDay.Game != null && bestDay.Seconds >= 2 * 3600)
            records.Add(new Memory("", "TA PLUS GROSSE JOURNÉE",
                $"{Format.Duration(bestDay.Seconds)} de jeu {DayPhrase(bestDay.Day, today)}, surtout sur {bestDay.Game.Name}", bestDay.Game));

        var first = sessions.OrderBy(s => s.Session.Start).FirstOrDefault();
        if (first.Game != null && (today - first.Session.Start.Date).TotalDays >= 30)
            records.Add(new Memory("", "TA PREMIÈRE PARTIE AVEC ARCADIA",
                $"{first.Game.Name}, {DayPhrase(first.Session.Start, today)}", first.Game));

        var faithful = list.Where(g => g.PlayTimeSeconds >= 10 * 3600).OrderByDescending(g => g.PlayTimeSeconds).FirstOrDefault();
        if (faithful != null)
            records.Add(new Memory("", "TON JEU DE CŒUR", $"{Format.Duration(faithful.PlayTimeSeconds)} passées sur {faithful.Name}", faithful));

        // fill the remaining places (two records at most), starting from a different one each day
        var start = records.Count > 0 ? today.DayOfYear % records.Count : 0;
        for (var i = 0; i < Math.Min(2, records.Count) && result.Count < max; i++)
            result.Add(records[(start + i) % records.Count]);
        return result.Take(max).ToList();
    }

    private static IEnumerable<(DateTime Date, string Kicker)> Anniversaries(DateTime today)
    {
        for (var years = 1; years <= 10; years++) yield return (today.AddYears(-years), YearsAgo(years) + " JOUR POUR JOUR");
        yield return (today.AddMonths(-6), "IL Y A SIX MOIS JOUR POUR JOUR");
        yield return (today.AddMonths(-1), "IL Y A UN MOIS JOUR POUR JOUR");
    }

    private static string YearsAgo(int years) => years == 1 ? "IL Y A UN AN" : $"IL Y A {years} ANS";

    /// <summary>"un dimanche de mars" this year, "le dimanche 9 mars 2025" before.</summary>
    public static string DayPhrase(DateTime date, DateTime today)
    {
        today = today.Date;
        var day = Format.Fr.DateTimeFormat.GetDayName(date.DayOfWeek);
        var month = Format.Fr.DateTimeFormat.GetMonthName(date.Month);
        if (date.Date == today) return "aujourd'hui";
        if (date.Date == today.AddDays(-1)) return "hier";
        return date.Year == today.Year ? $"un {day} de {month}" : $"le {day} {date.Day} {month} {date.Year}";
    }
}
