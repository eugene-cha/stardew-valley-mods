using StardewModdingAPI.Utilities;
using StardewValley;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>친한 주민이 먼저 보내는 연락. 하루에 한 통까지 오고, 플레이어의 생일에만 여러 통이 온다.</summary>
internal sealed class Greeter
{
    /// <summary>먼저 연락할 만큼 친한 호감도 (하트 4개).</summary>
    private const int MinFriendship = 1000;

    private const int MaxBirthdayGreetings = 3;
    private const int SelfieChance = 25;

    private readonly VillagerLines Lines;
    private readonly ChatLog Chats;
    private readonly string Birthday;
    /// <summary>오늘 올 연락. 분할 화면에서는 플레이어마다 다르다.</summary>
    private readonly PerScreen<List<(int Time, NPC Npc, string Kind)>> PlansByScreen = new(() => new());

    private List<(int Time, NPC Npc, string Kind)> Plans => this.PlansByScreen.Value;

    /// <param name="birthday">플레이어의 생일 (예: <c>spring 14</c>). 없으면 빈 글.</param>
    public Greeter(VillagerLines lines, ChatLog chats, string birthday)
    {
        this.Lines = lines;
        this.Chats = chats;
        this.Birthday = birthday.Trim();
    }

    /// <summary>아침에 오늘 올 연락을 정한다. 같은 날을 다시 불러와도 결과가 같다.</summary>
    public void PlanDay()
    {
        this.Plans.Clear();
        if (this.Chats.LastGreetingDay == Game1.Date.TotalDays)
            return;

        List<NPC> friends = Friends.GetAll()
            .Where(npc => Game1.player.friendshipData[npc.Name].Points >= MinFriendship && (!npc.SpeaksDwarvish() || Game1.player.canUnderstandDwarves))
            .ToList();
        if (friends.Count == 0)
            return;

        Random random = Utility.CreateDaySaveRandom(1557);
        WorldDate today = Game1.Date;
        if (this.Birthday.Equals($"{today.SeasonKey} {today.DayOfMonth}", StringComparison.OrdinalIgnoreCase))
        {
            foreach (NPC npc in friends.Take(MaxBirthdayGreetings))
                this.Plans.Add((PickTime(random, 7, 12), npc, "birthday"));
        }
        else if (friends.Find(npc => Friends.GetDaysToBirthday(npc) == 1) is { } birthdayFriend && random.Next(100) < 70)
            this.Plans.Add((PickTime(random, 9, 19), birthdayFriend, "eve"));
        else
        {
            string kind = "hello";
            int chance = 35;
            if (Utility.isFestivalDay())
                (kind, chance) = ("festival", 70);
            else if (Game1.isRaining)
                (kind, chance) = ("rain", 45);
            else if (Game1.isSnowing)
                (kind, chance) = ("snow", 45);
            if (random.Next(100) < chance)
                this.Plans.Add((kind == "festival" ? PickTime(random, 6, 8) : PickTime(random, 9, 19), friends[random.Next(friends.Count)], kind));
        }
    }

    /// <summary>시간이 된 연락을 대화방에 넣는다.</summary>
    /// <returns>연락한 주민들.</returns>
    public List<NPC> Send()
    {
        var senders = new List<NPC>();
        foreach (var plan in this.Plans.Where(plan => plan.Time <= Game1.timeOfDay).ToArray())
        {
            this.Plans.Remove(plan);
            bool hasSelfie = plan.Kind == "birthday" || (plan.Kind == "hello" && Game1.random.Next(100) < SelfieChance);
            string text = this.Lines.Pick(plan.Npc, "text", plan.Kind, plan.Kind == "hello" && IsPartner(plan.Npc) ? "partner" : null);
            this.Chats.AddMessage(plan.Npc.Name, text, hasSelfie ? Photo.TakeSelfie(plan.Npc.Name) : null, plan.Kind);
            this.Chats.LastGreetingDay = Game1.Date.TotalDays;
            senders.Add(plan.Npc);
        }
        return senders;
    }

    /// <summary>정해진 시각 사이의 10분 단위 시각을 고른다.</summary>
    private static int PickTime(Random random, int firstHour, int lastHour)
    {
        return random.Next(firstHour, lastHour) * 100 + random.Next(6) * 10;
    }

    private static bool IsPartner(NPC npc)
    {
        Friendship friendship = Game1.player.friendshipData[npc.Name];
        return friendship.IsDating() || friendship.IsEngaged() || friendship.IsMarried();
    }
}
