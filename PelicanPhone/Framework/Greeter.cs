using StardewModdingAPI;
using StardewValley;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>친한 주민이 먼저 보내는 연락. 하루에 한 통까지 오고, 플레이어의 생일에만 여러 통이 온다.</summary>
/// <remarks>글은 주민 전용(번역 키 <c>text.주민.종류.번호</c>)이 없으면 공통(<c>text.종류.번호</c>)을 쓴다.</remarks>
internal sealed class Greeter
{
    /// <summary>먼저 연락할 만큼 친한 호감도 (하트 4개).</summary>
    private const int MinFriendship = 1000;

    private const int MaxBirthdayGreetings = 3;
    private const int SelfieChance = 25;

    private readonly ITranslationHelper Translation;
    private readonly ChatLog Chats;
    private readonly string Birthday;
    private readonly List<(int Time, NPC Npc, string Kind)> Plans = new();

    /// <param name="birthday">플레이어의 생일 (예: <c>spring 14</c>). 없으면 빈 글.</param>
    public Greeter(ITranslationHelper translation, ChatLog chats, string birthday)
    {
        this.Translation = translation;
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
            this.Chats.AddMessage(plan.Npc.Name, this.Write(plan.Npc, plan.Kind), hasSelfie ? Photo.TakeSelfie(plan.Npc.Name) : null);
            this.Chats.LastGreetingDay = Game1.Date.TotalDays;
            senders.Add(plan.Npc);
        }
        return senders;
    }

    public string Write(NPC npc, string kind)
    {
        List<string> choices = this.GetVariants($"text.{npc.Name}.{kind}");
        if (kind == "hello" && IsPartner(npc))
            choices.AddRange(this.GetVariants($"text.{npc.Name}.partner"));
        if (choices.Count == 0)
            choices = this.GetVariants($"text.{kind}");

        // 대화방에 남아 있는 말은 되도록 피한다
        choices = choices.Select(text => text.Replace("@", Game1.player.Name)).ToList();
        List<string> fresh = choices.Where(text => this.Chats.GetChat(npc.Name).All(message => message.Text != text)).ToList();
        if (fresh.Count > 0)
            choices = fresh;
        return choices[Game1.random.Next(choices.Count)];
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

    /// <summary>1번부터 이어지는 번역을 모두 가져온다.</summary>
    private List<string> GetVariants(string key)
    {
        var variants = new List<string>();
        for (int i = 1; this.Translation.Get($"{key}.{i}") is var text && text.HasValue(); i++)
            variants.Add(text);
        return variants;
    }
}
