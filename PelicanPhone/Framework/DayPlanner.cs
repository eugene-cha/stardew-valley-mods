using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.GameData;
using StardewValley.GameData.Buildings;
using StardewValley.Locations;
using StardewValley.TokenizableStrings;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>오늘 앱에 보여줄 날씨, 운세, 기다리는 일, 축제, 여행 상인을 구한다.</summary>
internal static class DayPlanner
{
    /// <summary>축제를 미리 보여줄 날 수.</summary>
    private const int FestivalRange = 14;

    public static List<PhoneRow> GetRows(ITranslationHelper translation)
    {
        PhoneRow Header(string key) => new() { Text = translation.Get(key), Style = RowStyle.Header };
        PhoneRow Weather(string dayKey, string weather) => new()
        {
            Text = GetWeatherName(translation, weather),
            Detail = translation.Get(dayKey),
            CursorIcon = GetWeatherIcon(weather)
        };
        string DaysLeft(int days) => days == 0 ? translation.Get("today.today") : $"D-{days}";

        (string today, string tomorrow) = GetWeather();
        var rows = new List<PhoneRow>
        {
            Header("today.weather"),
            Weather("today.today", today),
            Weather("today.tomorrow", tomorrow)
        };
        if (Game1.MasterPlayer.hasOrWillReceiveMail("Visited_Island"))
            rows.Add(Weather("today.island", Game1.netWorldState.Value.GetWeatherForLocation("Island").WeatherForTomorrow));

        rows.Add(Header("today.luck"));
        rows.Add(new PhoneRow { Text = translation.Get($"luck.{GetLuck(Game1.player)}"), CursorIcon = new Rectangle(50, 428, 10, 14) });

        List<(string Name, string Kind, string ItemId, int Days)> waiting = GetWaiting(translation);
        if (waiting.Count > 0)
            rows.Add(Header("today.waiting"));
        rows.AddRange(waiting.Select(work => new PhoneRow
        {
            Text = work.Name,
            SubText = translation.Get($"today.waiting.{work.Kind}"),
            Detail = work.Days == 0 ? translation.Get("today.waiting.done").ToString() : $"D-{work.Days}",
            ItemId = work.ItemId,
            IsHighlighted = work.Days == 0
        }));

        rows.Add(Header("today.festivals"));
        List<(string Name, int Days)> festivals = GetFestivals();
        rows.AddRange(festivals.Select(festival => new PhoneRow { Text = festival.Name, Detail = DaysLeft(festival.Days), IsHighlighted = festival.Days == 0 }));
        if (festivals.Count == 0)
            rows.Add(new PhoneRow { Text = translation.Get("today.no-festivals") });

        int merchantDays = GetDaysToMerchant();
        rows.Add(Header("today.merchant"));
        rows.Add(new PhoneRow { Text = translation.Get("today.merchant-place"), Detail = DaysLeft(merchantDays), IsHighlighted = merchantDays == 0 });

        int? booksellerDays = GetDaysToBookseller();
        rows.Add(Header("today.bookseller"));
        rows.Add(booksellerDays is { } wait
            ? new PhoneRow { Text = translation.Get("today.bookseller-place"), Detail = DaysLeft(wait), IsHighlighted = wait == 0 }
            : new PhoneRow { Text = translation.Get("today.no-bookseller") });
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

    /// <summary>이번 계절에 서적상이 다시 올 때까지 남은 날. 더 오지 않으면 <c>null</c>.</summary>
    public static int? GetDaysToBookseller()
    {
        int today = Game1.Date.DayOfMonth;
        return Utility.getDaysOfBooksellerThisSeason()
            .Where(day => day >= today)
            .OrderBy(day => day)
            .Select(day => (int?)(day - today))
            .FirstOrDefault();
    }

    /// <summary>마을의 오늘과 내일 날씨.</summary>
    public static (string Today, string Tomorrow) GetWeather()
    {
        string planned = Game1.IsMasterGame ? Game1.weatherForTomorrow : Game1.netWorldState.Value.WeatherForTomorrow;
        return (Game1.netWorldState.Value.GetWeatherForLocation("Default").Weather, Game1.getWeatherModificationsForDate(GetDate(1), planned));
    }

    public static string GetWeatherName(ITranslationHelper translation, string weather)
    {
        return translation.Get($"weather.{weather}").Default(weather);
    }

    /// <summary>맡겨 둔 도구와 짓고 있는 건물을 먼저 끝나는 순서로 구한다. 다 된 도구는 찾을 때까지 0일로 남는다.</summary>
    private static List<(string Name, string Kind, string ItemId, int Days)> GetWaiting(ITranslationHelper translation)
    {
        const string wood = "(O)388";
        var waiting = new List<(string Name, string Kind, string ItemId, int Days)>();
        Farmer player = Game1.player;
        if (player.toolBeingUpgraded.Value is { } tool)
            waiting.Add((tool.DisplayName, "tool", tool.QualifiedItemId, Math.Max(0, player.daysLeftForToolUpgrade.Value)));
        if (player.daysUntilHouseUpgrade.Value > 0)
            waiting.Add((translation.Get("today.waiting.house"), "building", wood, player.daysUntilHouseUpgrade.Value));

        Utility.ForEachLocation(location =>
        {
            if (location is Town { daysUntilCommunityUpgrade.Value: > 0 and var days })
                waiting.Add((translation.Get("today.waiting.town"), "building", wood, days));
            foreach (Building building in location.buildings)
            {
                if (building.daysOfConstructionLeft.Value > 0)
                    waiting.Add((GetName(building.GetData(), building.buildingType.Value), "building", wood, SkipFestivals(building.daysOfConstructionLeft.Value)));
                else if (building.daysUntilUpgrade.Value > 0)
                {
                    Building.TryGetData(building.upgradeName.Value, out BuildingData? data);
                    waiting.Add((GetName(data, building.upgradeName.Value), "building", wood, SkipFestivals(building.daysUntilUpgrade.Value)));
                }
            }
            return true;
        });
        return waiting.OrderBy(work => work.Days).ToList();

        static string GetName(BuildingData? data, string id) => data is null ? id : TokenParser.ParseText(data.Name);
    }

    /// <summary>축제 날에는 건물 공사를 쉬므로 그만큼 늦어진다.</summary>
    private static int SkipFestivals(int workDays)
    {
        int days = 0;
        while (workDays > 0)
        {
            days++;
            WorldDate date = GetDate(days);
            if (!Utility.isFestivalDay(date.DayOfMonth, date.Season))
                workDays--;
        }
        return days;
    }

    /// <summary>다가오는 축제를 가까운 순서로 구한다. 여러 날 열리거나 매주 열리는 축제는 가장 가까운 날만 나온다.</summary>
    private static List<(string Name, int Days)> GetFestivals()
    {
        Dictionary<string, string> names = DataLoader.Festivals_FestivalDates(Game1.temporaryContent);
        var festivals = new List<(string Name, int Days)>();
        for (int days = 0; days <= FestivalRange; days++)
        {
            WorldDate date = GetDate(days);
            if (names.TryGetValue($"{date.SeasonKey}{date.DayOfMonth}", out string? name))
                festivals.Add((name, days));
            if (Utility.TryGetPassiveFestivalDataForDay(date.DayOfMonth, date.Season, null, out _, out PassiveFestivalData data)
                && TokenParser.ParseText(data.DisplayName) is { Length: > 0 } passiveName
                && festivals.All(festival => festival.Name != passiveName))
                festivals.Add((passiveName, days));
        }
        return festivals;
    }

    private static WorldDate GetDate(int daysAhead)
    {
        return WorldDate.ForDaysPlayed(Game1.Date.TotalDays + daysAhead);
    }

    /// <summary>게임 화면 오른쪽 위의 날씨 그림.</summary>
    public static Rectangle GetWeatherIcon(string weather)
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
