using StardewModdingAPI.Utilities;
using StardewValley;

namespace EugeneCha.ShadowsEveryNight.Framework;

/// <summary>배우자나 연인이 얼마나 의심하는지, 무엇을 아는지.</summary>
internal sealed class PartnerState
{
    /// <summary>의심 (0~<see cref="Romance.MaxDoubt"/>).</summary>
    public int Doubt { get; set; }

    /// <summary>털어놓은 뒤에 남은 상처. 이야기와 선물로 줄고, 0이 되면 화해할 수 있다. 상처가 없으면 <c>null</c>.</summary>
    public int? Hurt { get; set; }

    /// <summary>다시는 만나지 않겠다고 약속했는지, 그 약속을 어겼는지.</summary>
    public bool HasPromised { get; set; }
    public bool IsBroken { get; set; }

    /// <summary>오늘 밤은 곁에 있겠다고 마지막으로 약속한 날과, 마지막으로 붙잡은 날.</summary>
    public int StayDay { get; set; } = -10;
    public int LastStayAskDay { get; set; } = -10;

    /// <summary>마지막으로 있었던 일. 그림자가 그날 밤에 이야기한다 (<see cref="Diary"/>).</summary>
    public string? LastEvent { get; set; }
    public int LastEventDay { get; set; } = -10;
}

/// <summary>그림자와의 만남이 배우자나 연인과의 관계에 주는 영향. 의심하고, 묻고, 상처받고, 화해한다.</summary>
/// <remarks>
/// 호감도는 오르내리지만 하트 8개 아래로는 내리지 않고, 헤어지거나 이혼하는 일은 없다.
/// 글의 키는 질문과 답이 <c>confront.상황.ask.번호</c>와 <c>confront.상황.답</c>, 상대의 말이 <c>heart.말투.상황.번호</c>이다.
/// </remarks>
internal sealed class Romance
{
    public const int MaxDoubt = 6;

    /// <summary>의심이 이만큼 쌓이면 밤에 붙잡고, 더 쌓이면 차갑게 대한다.</summary>
    private const int StayDoubt = 2;
    private const int DistantDoubt = 4;

    private const int MinPoints = 2000;
    private const int FirstHurt = 4;
    private const int StayTime = 1800;
    private const int MinDaysBetweenStays = 2;

    private static readonly HashSet<string> PoliteNames = new() { "Penny", "Olivia", "Blair", "Flor", "Irene", "Paula" };

    private readonly Lines Lines;
    private readonly Memory Memory;

    /// <summary>오늘 이미 나눈 이야기.</summary>
    private readonly PerScreen<HashSet<(string Name, string Kind)>> Done = new(() => new());

    /// <summary>열린 창이 닫히면 할 일.</summary>
    private readonly PerScreen<Action?> Next = new();

    public Romance(Lines lines, Memory memory)
    {
        this.Lines = lines;
        this.Memory = memory;
    }

    public void StartDay()
    {
        this.Done.Value.Clear();
        this.Next.Value = null;
    }

    /// <summary>오늘 이야기하거나 선물했으면 상처가 아문다. 게임이 그 기록을 지우기 전에 호출한다.</summary>
    public void EndDay()
    {
        foreach (string name in Diary.GetPartners())
        {
            PartnerState partner = this.Get(name);
            if (partner.Hurt is not > 0 || partner.LastEventDay == Game1.Date.TotalDays)
                continue;
            Friendship friendship = Game1.player.friendshipData[name];
            partner.Hurt = Math.Max(0, partner.Hurt.Value - (friendship.TalkedToToday ? 1 : 0) - (friendship.GiftsToday > 0 ? 2 : 0));
        }
        this.Memory.Save();
    }

    /// <summary>열린 창이 없을 때 이어서 묻는다. 1초에 세 번 호출한다.</summary>
    public void Update()
    {
        if (this.Next.Value is not { } next || Game1.activeClickableMenu is not null || Game1.eventUp || Game1.IsFading())
            return;
        this.Next.Value = null;
        next();
    }

    public PartnerState Get(string npcName)
    {
        Dictionary<string, PartnerState> partners = this.Memory.Get().Partners;
        if (!partners.TryGetValue(npcName, out PartnerState? partner))
            partners[npcName] = partner = new PartnerState();
        return partner;
    }

    /// <summary>그 사람과 오늘 있었던 일.</summary>
    public string? GetEventToday(string npcName)
    {
        return this.Memory.Get().Partners.TryGetValue(npcName, out PartnerState? partner) && partner.LastEventDay == Game1.Date.TotalDays ? partner.LastEvent : null;
    }

    /// <summary>모든 배우자와 연인의 의심을 바꾼다. 만나지 않겠다고 했으면 약속을 어긴 것이 된다.</summary>
    public void AddDoubt(int amount)
    {
        foreach (string name in Diary.GetPartners())
        {
            PartnerState partner = this.Get(name);
            if (amount > 0 && (partner.HasPromised || partner.StayDay == Game1.Date.TotalDays))
            {
                partner.IsBroken = true;
                partner.HasPromised = false;
                partner.StayDay = -10;
            }
            partner.Doubt = Math.Clamp(partner.Doubt + amount, 0, MaxDoubt);
        }
        this.Memory.Save();
    }

    /// <summary>그 사람이 먼저 꺼낼 이야기. 없으면 <c>null</c>.</summary>
    public string? GetTopic(string npcName)
    {
        if (!Diary.IsPartner(npcName))
            return null;

        PartnerState partner = this.Get(npcName);
        int today = Game1.Date.TotalDays;
        string? topic = partner switch
        {
            { Hurt: > 0 } => "cold",
            { Hurt: 0 } => "makeup",
            { IsBroken: true } => partner.LastEventDay == today ? null : "broken",
            { Doubt: >= StayDoubt } when Game1.timeOfDay >= StayTime => today - partner.LastStayAskDay >= MinDaysBetweenStays ? "stay" : null,
            { Doubt: >= DistantDoubt } => "distant",
            _ => null
        };
        return topic is null || this.Done.Value.Contains((npcName, topic)) || (topic == "cold" && partner.LastEventDay == today) ? null : topic;
    }

    /// <summary><see cref="GetTopic"/>의 이야기를 꺼낸다.</summary>
    public void Speak(NPC npc, string topic)
    {
        PartnerState partner = this.Get(npc.Name);
        this.Done.Value.Add((npc.Name, topic));
        switch (topic)
        {
            case "makeup":
                this.AskLater(npc, "makeup", "promise", "sorry", "wait");
                break;
            case "stay":
                partner.LastStayAskDay = Game1.Date.TotalDays;
                this.AskLater(npc, "stay", "stay", "excuse");
                break;
            case "broken":
                partner.IsBroken = false;
                ChangeFriendship(npc, -100);
                this.Confront(npc);
                break;
            case "distant":
                ChangeFriendship(npc, -10);
                break;
        }
        this.Memory.Save();
        this.Say(npc, topic);
    }

    /// <summary>지금 뜬 대화창이 닫히면 플레이어에게 대답을 고르게 한다.</summary>
    public void Confront(NPC npc)
    {
        if (!Diary.IsPartner(npc.Name))
            return;
        MemoryState state = this.Memory.Get();
        int yesterday = Game1.Date.TotalDays - 1;
        List<string> kinds = new() { "mark", "scent" };
        if (state.LastOutsideDay >= yesterday)
            kinds.Add("late");
        if (state.LastLetterDay >= yesterday)
            kinds.Add("letter");
        // 창을 그냥 닫으면 게임이 마지막 답을 고르므로, 되돌리기 어려운 답은 앞에 둔다
        this.AskLater(npc, kinds[Game1.random.Next(kinds.Count)], "confess", "lie", "soothe");
    }

    private void AskLater(NPC npc, string kind, params string[] answers)
    {
        this.Next.Value = () =>
        {
            if (npc.currentLocation != Game1.currentLocation || this.Lines.PickFrom($"confront.{kind}.ask.") is not { } question)
                return;
            Response[] responses = answers.Select(answer => new Response(answer, this.Lines.Get($"confront.{kind}.{answer}"))).ToArray();
            Game1.currentLocation.createQuestionDialogue(Diary.InsertName(question.Text, npc.displayName), responses, (_, answer) => this.OnAnswered(npc, answer));
        };
    }

    private void OnAnswered(NPC npc, string answer)
    {
        PartnerState partner = this.Get(npc.Name);
        // 거짓말은 의심이 쌓일수록 들키고, 너무 쌓이면 다정하게 굴어도 통하지 않는다
        (string result, string? happened, int points, int doubt) = answer switch
        {
            "lie" when Game1.random.Next(100) < 80 - partner.Doubt * 12 => ("believed", "lie", 0, -1),
            "lie" => ("caught", "caught", -60, 2),
            "soothe" when partner.Doubt < DistantDoubt => ("soothed", "soothe", 20, -1),
            "soothe" => ("pushed", null, -20, 0),
            "confess" => ("confessed", "confess", -250, -MaxDoubt),
            "promise" => ("promised", "promise", 150, -MaxDoubt),
            "sorry" => ("forgiven", "makeup", 80, 0),
            "stay" => ("stayed", "stay", 40, -2),
            "excuse" => ("excused", "excuse", -30, 1),
            _ => ("waiting", (string?)null, -20, 0)
        };
        partner.Doubt = Math.Clamp(partner.Doubt + doubt, 0, MaxDoubt);
        partner.Hurt = answer switch { "confess" => FirstHurt, "promise" or "sorry" => null, "wait" => 1, _ => partner.Hurt };
        if (answer == "promise")
            partner.HasPromised = true;
        if (answer == "stay")
            partner.StayDay = Game1.Date.TotalDays;
        if (happened is not null)
            (partner.LastEvent, partner.LastEventDay) = (happened, Game1.Date.TotalDays);
        this.Memory.Save();
        ChangeFriendship(npc, points);
        this.Say(npc, result);
    }

    private void Say(NPC npc, string situation)
    {
        string tone = PoliteNames.Contains(npc.Name) ? "polite" : npc.Name switch { "Elliott" => "old", "Jio" => "stern", _ => "casual" };
        if (this.Lines.PickFrom($"heart.{tone}.{situation}.") is { } line)
            Game1.DrawDialogue(new Dialogue(npc, $"EugeneCha.ShadowsEveryNight:{line.Key}", Diary.InsertName(line.Text, npc.displayName)));
    }

    /// <summary>호감도를 바꾼다. 내릴 때는 사귀거나 결혼한 사이로 지낼 수 있는 만큼은 남긴다.</summary>
    private static void ChangeFriendship(NPC npc, int amount)
    {
        if (amount < 0)
            amount = -Math.Clamp(Game1.player.friendshipData[npc.Name].Points - MinPoints, 0, -amount);
        if (amount != 0)
            Game1.player.changeFriendship(amount, npc);
    }
}
