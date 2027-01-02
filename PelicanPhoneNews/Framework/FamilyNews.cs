using StardewValley;
using StardewValley.Characters;

namespace EugeneCha.PelicanPhoneNews.Framework;

/// <summary>배우자나 약혼자가 소식에 올릴 집안일.</summary>
/// <param name="NpcName">글을 올릴 주민.</param>
/// <param name="Kind">글의 종류. 번역 키는 <c>post.주민.family-종류</c>이다.</param>
/// <param name="ChildName">아이의 일이면 그 이름.</param>
/// <param name="CanWalk">아이가 걸을 수 있어 함께 사진을 찍을 만한지.</param>
internal sealed record FamilyEvent(string NpcName, string Kind, string? ChildName = null, bool CanWalk = false);

/// <summary>플레이어의 집에 생긴 일을 아침마다 찾는다.</summary>
internal static class FamilyNews
{
    /// <summary>하루에 올릴 글의 수. 앞에 있는 종류부터 올린다.</summary>
    private const int MaxPerDay = 2;

    private const int DaysPerYear = WorldDate.DaysPerMonth * 4;

    /// <summary>처음 보는 아이가 이보다 어리면 방금 온 것으로 본다.</summary>
    private const int NewbornDays = 3;

    /// <summary>오늘 이야기할 일을 찾고, 지금까지의 일을 <paramref name="state"/>에 적어 둔다.</summary>
    public static List<FamilyEvent> Check(NewsState state)
    {
        Farmer player = Game1.player;
        int today = Game1.Date.TotalDays;
        // 한 번만 이야기할 일과, 해마다 돌아오는 날
        var facts = new List<(string Key, FamilyEvent Event)>();
        var dates = new List<FamilyEvent>();

        string? spouse = null;
        foreach (string name in player.friendshipData.Keys)
        {
            Friendship friendship = player.friendshipData[name];
            // 크로버스처럼 함께 사는 친구는 배우자가 아니다
            if (friendship.IsRoommate())
                continue;
            if (friendship.IsEngaged())
                facts.Add(($"engaged:{name}", new FamilyEvent(name, "engaged")));
            if (!friendship.IsMarried())
                continue;

            if (spouse is null || player.spouse == name)
                spouse = name;
            facts.Add(($"wedding:{name}", new FamilyEvent(name, "wedding")));
            if (friendship.NextBirthingDate is not null)
                facts.Add(($"expecting:{name}", new FamilyEvent(name, "expecting")));
            if (IsYearly(today - friendship.WeddingDate?.TotalDays))
                dates.Add(new FamilyEvent(name, "anniversary"));
        }

        // 모드를 처음 켠 날에는 기억만 한다
        string house = $"house:{player.HouseUpgradeLevel}";
        List<string> known = state.Family ?? facts.Select(fact => fact.Key).Append(house).ToList();
        facts.Add((house, new FamilyEvent(spouse ?? "", "house")));
        foreach (Child child in player.getChildren())
        {
            bool canWalk = child.Age >= Child.toddler;
            var steps = new List<(string Key, FamilyEvent Event)> { ($"baby:{child.Name}", new FamilyEvent(spouse ?? "", "baby", child.Name)) };
            if (child.Age >= Child.crawler)
                steps.Add(($"crawl:{child.Name}", new FamilyEvent(spouse ?? "", "crawl", child.Name)));
            if (canWalk)
                steps.Add(($"walk:{child.Name}", new FamilyEvent(spouse ?? "", "walk", child.Name, canWalk)));
            // 처음 보는 아이인데 벌써 자랐으면 예전 일이므로 기억만 한다
            if (!known.Contains(steps[0].Key) && child.daysOld.Value > NewbornDays)
                known.AddRange(steps.Select(step => step.Key));
            facts.AddRange(steps);
            if (IsYearly(child.daysOld.Value))
                dates.Add(new FamilyEvent(spouse ?? "", "birthday", child.Name, canWalk));
        }

        List<FamilyEvent> news = facts.Where(fact => !known.Contains(fact.Key)).Select(fact => fact.Event).Concat(dates).ToList();

        // 아이와 집의 일은 잊지 않는다. 결혼은 헤어졌다가 다시 하면 또 이야기할 수 있게 지금의 것만 남긴다
        state.Family = facts.Select(fact => fact.Key)
            .Union(known.Where(key => key.Split(':')[0] is "baby" or "crawl" or "walk" or "house"))
            .ToList();

        // 걷기 시작한 날에 기어다닌다는 글까지 올리지는 않는다
        return news.Where(item => item.NpcName != "" && !(item.Kind == "crawl" && news.Exists(other => other.Kind == "walk" && other.ChildName == item.ChildName)))
            .OrderBy(item => Array.IndexOf(Order, item.Kind))
            .Take(MaxPerDay)
            .ToList();
    }

    private static readonly string[] Order = { "wedding", "engaged", "baby", "walk", "crawl", "birthday", "anniversary", "expecting", "house" };

    private static bool IsYearly(int? days)
    {
        return days > 0 && days % DaysPerYear == 0;
    }
}
