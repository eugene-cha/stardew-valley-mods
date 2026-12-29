using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.GameData;
using StardewValley.TokenizableStrings;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>오늘 앱에 보여줄 날씨, 운세, 축제, 여행 상인을 구한다.</summary>
internal static class DayPlanner
{
    /// <summary>축제를 미리 보여줄 날 수.</summary>
    private const int FestivalRange = 14;

    public static List<PhoneRow> GetRows(ITranslationHelper translation)
    {
        PhoneRow Header(string key) => new() { Text = translation.Get(key), Style = RowStyle.Header };
        PhoneRow Weather(string dayKey, string weather) => new()
        {
            Text = translation.Get($"weather.{weather}").Default(weather),
            Detail = translation.Get(dayKey),
            CursorIcon = GetWeatherIcon(weather)
        };
        string DaysLeft(int days) => days == 0 ? translation.Get("today.today") : $"D-{days}";

        var rows = new List<PhoneRow>
        {
            Header("today.weather"),
            Weather("today.today", Game1.netWorldState.Value.GetWeatherForLocation("Default").Weather),
            Weather("today.tomorrow", GetTomorrowWeather())
        };
        if (Game1.MasterPlayer.hasOrWillReceiveMail("Visited_Island"))
            rows.Add(Weather("today.island", Game1.netWorldState.Value.GetWeatherForLocation("Island").WeatherForTomorrow));

        rows.Add(Header("today.luck"));
        rows.Add(new PhoneRow { Text = translation.Get($"luck.{GetLuck(Game1.player)}"), CursorIcon = new Rectangle(50, 428, 10, 14) });

        rows.Add(Header("today.festivals"));
        List<(string Name, int Days)> festivals = GetFestivals();
        rows.AddRange(festivals.Select(festival => new PhoneRow { Text = festival.Name, Detail = DaysLeft(festival.Days), IsHighlighted = festival.Days == 0 }));
        if (festivals.Count == 0)
            rows.Add(new PhoneRow { Text = translation.Get("today.no-festivals") });

        int merchantDays = GetDaysToMerchant();
        rows.Add(Header("today.merchant"));
        rows.Add(new PhoneRow { Text = translation.Get("today.merchant-place"), Detail = DaysLeft(merchantDays), IsHighlighted = merchantDays == 0 });
        return rows;
    }

    /// <summary>게임의 TV 점괘와 같은 기준으로 나눈 오늘의 운.</summary>
    public static string GetLuck(Farmer player)
    {
        double shared = player.team.sharedDailyLuck.Value;
        if (shared == -0.12)
            return "worst";
        if (shared == 0.12)
            return "best";
        return player.DailyLuck switch
        {
            < -0.07 => "very-bad",
            < -0.02 => "bad",
            > 0.07 => "very-good",
            > 0.02 => "good",
            _ => "neutral"
        };
    }

    /// <summary>여행 상인은 금요일과 일요일에 온다.</summary>
    public static int GetDaysToMerchant()
    {
        int days = 0;
        while (GetDate(days).DayOfMonth % 7 % 5 != 0)
            days++;
        return days;
    }

    private static string GetTomorrowWeather()
    {
        string planned = Game1.IsMasterGame ? Game1.weatherForTomorrow : Game1.netWorldState.Value.WeatherForTomorrow;
        return Game1.getWeatherModificationsForDate(GetDate(1), planned);
    }

    /// <summary>다가오는 축제를 가까운 순서로 구한다. 여러 날 열리는 축제는 한 번만 나온다.</summary>
    private static List<(string Name, int Days)> GetFestivals()
    {
        Dictionary<string, string> names = DataLoader.Festivals_FestivalDates(Game1.temporaryContent);
        var festivals = new List<(string Name, int Days)>();
        var passiveIds = new HashSet<string>();
        for (int days = 0; days <= FestivalRange; days++)
        {
            WorldDate date = GetDate(days);
            if (names.TryGetValue($"{date.SeasonKey}{date.DayOfMonth}", out string? name))
                festivals.Add((name, days));
            if (Utility.TryGetPassiveFestivalDataForDay(date.DayOfMonth, date.Season, null, out string id, out PassiveFestivalData data)
                && passiveIds.Add(id)
                && TokenParser.ParseText(data.DisplayName) is { Length: > 0 } passiveName)
                festivals.Add((passiveName, days));
        }
        return festivals;
    }

    private static WorldDate GetDate(int daysAhead)
    {
        return WorldDate.ForDaysPlayed(Game1.Date.TotalDays + daysAhead);
    }

    /// <summary>게임 화면 오른쪽 위의 날씨 그림.</summary>
    private static Rectangle GetWeatherIcon(string weather)
    {
        int index = weather switch
        {
            "Wedding" => 0,
            "Festival" => 1,
            "Wind" => Game1.season == Season.Fall ? 6 : 3,
            "Rain" or "GreenRain" => 4,
            "Storm" => 5,
            "Snow" => 7,
            _ => 2
        };
        return new Rectangle(317 + index * 12, 421, 12, 8);
    }
}
