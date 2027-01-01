namespace EugeneCha.PelicanPhoneRecap.Framework;

/// <summary>순위에 오른 물건이나 주민 하나.</summary>
public sealed class RankedItem
{
    public string Id { get; set; } = "";
    public int Count { get; set; }
}

/// <summary>한 계절, 또는 처음부터 지금까지의 기록. 친구도 볼 수 있게 저장하므로 작게 줄여 둔다.</summary>
public sealed class Recap
{
    private const int DaysPerSeason = 28;
    private const int TopCount = 3;

    /// <summary>게임을 시작한 뒤 지난 계절 수.</summary>
    public int Season { get; set; }

    /// <summary>기록을 시작한 날. 계절 중간에 모드를 넣었으면 1일이 아니다.</summary>
    public int FirstDay { get; set; }

    public long Money { get; set; }

    /// <summary>돈을 플레이어마다 따로 세었는지.</summary>
    public bool IsOwnMoney { get; set; }

    public Dictionary<string, int> Counts { get; set; } = new();
    public List<RankedItem> Shipped { get; set; } = new();
    public List<RankedItem> Fish { get; set; } = new();

    /// <summary>호감도가 많이 오른 주민과 오른 점수. 처음부터의 기록에서는 지금 점수다.</summary>
    public List<RankedItem> Friends { get; set; } = new();

    public static int GetSeason(int day)
    {
        return day / DaysPerSeason;
    }

    public static int GetFirstDay(int season)
    {
        return season * DaysPerSeason;
    }

    public static int GetLastDay(int season)
    {
        return GetFirstDay(season + 1) - 1;
    }

    /// <summary>1일부터 기록했는지.</summary>
    public bool IsWhole()
    {
        return this.FirstDay == GetFirstDay(this.Season);
    }

    /// <summary>두 시점 사이의 기록.</summary>
    /// <param name="isOwnMoney">지갑을 따로 쓰는지.</param>
    public static Recap Between(Totals start, Totals end, bool isOwnMoney)
    {
        return new Recap
        {
            Season = GetSeason(start.Day),
            FirstDay = start.Day,
            Money = Math.Max(0, isOwnMoney ? end.MyMoney - start.MyMoney : end.FarmMoney - start.FarmMoney),
            IsOwnMoney = isOwnMoney,
            Counts = Subtract(start.Counts, end.Counts).ToDictionary(pair => pair.Key, pair => pair.Value),
            Shipped = GetTop(start.Shipped, end.Shipped),
            Fish = GetTop(start.Fish, end.Fish),
            Friends = GetTop(start.Friendship, end.Friendship)
        };
    }

    private static List<RankedItem> GetTop(Dictionary<string, int> start, Dictionary<string, int> end)
    {
        return Subtract(start, end).OrderByDescending(pair => pair.Value).Take(TopCount).Select(pair => new RankedItem { Id = pair.Key, Count = pair.Value }).ToList();
    }

    /// <summary>늘어난 것만 남긴다.</summary>
    private static IEnumerable<KeyValuePair<string, int>> Subtract(Dictionary<string, int> start, Dictionary<string, int> end)
    {
        return end.Select(pair => KeyValuePair.Create(pair.Key, pair.Value - start.GetValueOrDefault(pair.Key))).Where(pair => pair.Value > 0);
    }
}
