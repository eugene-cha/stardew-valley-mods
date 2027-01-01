using StardewValley;
using SObject = StardewValley.Object;

namespace EugeneCha.PelicanPhoneRecap.Framework;

/// <summary>어느 시점까지 게임이 센 기록. 게임은 지금까지의 합계만 알고 있어서, 계절의 기록은 두 시점을 빼서 구한다.</summary>
public sealed class Totals
{
    /// <summary>이름과 게임의 통계 이름. 앱에는 이 순서로 나온다.</summary>
    private static readonly (string Name, string Stat)[] Stats =
    {
        ("foraged", "itemsForaged"),
        ("seeds", "seedsSown"),
        ("rocks", "rocksCrushed"),
        ("trees", "TreesChopped"),
        ("monsters", "monstersKilled"),
        ("gifts", "giftsGiven"),
        ("quests", "questsCompleted"),
        ("trash", "trashCansChecked"),
        ("steps", "stepsTaken")
    };

    /// <summary>앱에 보여줄 순서대로 놓은 기록의 이름.</summary>
    public static readonly string[] CountNames = new[] { "fish", "cooked", "crafted" }.Concat(Stats.Select(stat => stat.Name)).ToArray();

    public int Day { get; set; }

    /// <summary>농장의 모두가 번 돈. 지갑을 함께 쓰면 게임은 누가 벌었는지 세지 않는다.</summary>
    public long FarmMoney { get; set; }

    /// <summary>내가 번 돈. 지갑을 따로 쓸 때만 는다.</summary>
    public long MyMoney { get; set; }

    public Dictionary<string, int> Counts { get; set; } = new();

    /// <summary>출하한 물건의 전체 ID와 수. 출하 상자를 함께 쓰면 모두의 것이 들어 있다.</summary>
    public Dictionary<string, int> Shipped { get; set; } = new();

    public Dictionary<string, int> Fish { get; set; } = new();

    /// <summary>주민의 호감도 점수.</summary>
    public Dictionary<string, int> Friendship { get; set; } = new();

    /// <summary>지금 플레이어의 기록.</summary>
    /// <remarks>통계는 자기 것만 읽을 수 있다. 다른 플레이어의 것은 전해지지 않는다.</remarks>
    public static Totals Read()
    {
        Farmer player = Game1.player;
        var totals = new Totals
        {
            Day = Game1.Date.TotalDays,
            FarmMoney = player.totalMoneyEarned,
            MyMoney = player.stats.IndividualMoneyEarned
        };

        foreach ((string name, string stat) in Stats)
            totals.Counts[name] = (int)player.stats.Get(stat);
        // 게임은 해초도 물고기로 센다. 그대로 두면 늘 해초가 1위라서 뺀다
        foreach ((string id, int[] caught) in player.fishCaught.Pairs)
        {
            if (ItemRegistry.GetDataOrErrorItem(id).Category == SObject.FishCategory)
                totals.Fish[GetFullId(id)] = caught[0];
        }
        foreach ((string id, int count) in player.basicShipped.Pairs)
            totals.Shipped[GetFullId(id)] = count;
        foreach ((string name, Friendship friendship) in player.friendshipData.Pairs)
            totals.Friendship[name] = friendship.Points;
        totals.Counts["fish"] = totals.Fish.Values.Sum();
        totals.Counts["cooked"] = player.recipesCooked.Pairs.Sum(pair => pair.Value);
        totals.Counts["crafted"] = player.craftingRecipes.Pairs.Sum(pair => pair.Value);
        return totals;
    }

    private static string GetFullId(string id)
    {
        return id.StartsWith('(') ? id : $"(O){id}";
    }
}
