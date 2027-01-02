using Microsoft.Xna.Framework;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Locations;

namespace EugeneCha.ShadowsEveryNight.Framework;

/// <summary>그림자와 가까워지는 정도. 밤마다 한 번 답을 고르고, 받아주면 대담해지고 밀어내면 그날은 물러난다.</summary>
internal sealed class Bond
{
    /// <summary>호스트가 그림자를 움직일 때 읽는 값. 플레이어의 <c>modData</c>는 멀티플레이에서도 전해진다.</summary>
    private const string ApproachKey = "EugeneCha.ShadowsEveryNight/Approach";

    /// <summary>밀어낸 날에 더 떨어지는 거리 (칸).</summary>
    private const int RefusedDistance = 7;

    /// <summary>단계가 오르는 점수.</summary>
    private static readonly int[] StagePoints = { 3, 8, 15 };

    /// <summary>함께 보내는 밤 사이의 가장 짧은 간격 (일)과 시작 시각.</summary>
    private const int MinDaysBetweenNights = 7;
    private const int NightTime = 2200;

    /// <summary>배우자나 연인이 있을 때, 그 사람을 의식하는 장면을 고를 확률.</summary>
    private const int AffairChance = 40;

    /// <summary>받아준 뒤에 장면이 이어질 확률. 가까울수록 여러 번 이어진다.</summary>
    private const int MoreChance = 65;

    /// <summary>먼저 해 달라고 할 수 있는 일과 그럴 수 있는 단계. 글은 <c>play.일.번호</c>에 있다.</summary>
    private static readonly (string Name, int Stage)[] Plays = { ("hug", 1), ("whisper", 1), ("chase", 1), ("truth", 1), ("dance", 1), ("kiss", 2), ("neck", 2), ("heartbeat", 2), ("notebook", 2), ("massage", 2), ("blind", 2), ("dare", 3), ("obey", 3), ("compare", 2), ("mark", 2), ("hide", 2) };

    /// <summary>배우자나 연인이 있을 때만 할 수 있는 일.</summary>
    private static readonly HashSet<string> PartnerPlays = new() { "compare", "mark", "hide" };
    private const int PlaysPerMenu = 3;

    private enum Step
    {
        None,
        Ask,
        More,
        Play,
        GoHome,
        Wake,
        Sleep
    }

    private readonly Lines Lines;
    private readonly Memory Memory;
    private readonly Romance Romance;
    private readonly PerScreen<Step> NextStep = new();

    /// <summary>오늘 밤 장면이 이어진 횟수.</summary>
    private readonly PerScreen<int> MoreCount = new();

    /// <summary>오늘은 그만하자고 했는지. 그러면 아침까지 더 묻지 않는다.</summary>
    private readonly PerScreen<bool> WantsSpace = new();

    /// <summary>지금 뜬 대화창이 고른 답에 대한 대답인지. 말을 건 것으로 세지 않는다.</summary>
    private readonly PerScreen<bool> IsReplying = new();

    public Bond(Lines lines, Memory memory, Romance romance)
    {
        this.Romance = romance;
        this.Lines = lines;
        this.Memory = memory;
    }

    /// <summary>얼마나 가까워졌는지 (0~3).</summary>
    public int Stage => StagePoints.Count(points => this.Memory.Get().Closeness >= points);

    /// <summary>그림자가 평소보다 얼마나 떨어져 있을지. 음수이면 그만큼 가까이 온다.</summary>
    public static int GetApproach(Farmer farmer)
    {
        return farmer.modData.TryGetValue(ApproachKey, out string? value) && int.TryParse(value, out int approach) ? approach : 0;
    }

    /// <summary>오늘 밀어냈는지. 그러면 조르거나 집 앞에서 부르지 않는다.</summary>
    public bool IsKeptAway => this.WantsSpace.Value || GetApproach(Game1.player) > 0;

    public void StartDay()
    {
        this.NextStep.Value = Step.None;
        this.MoreCount.Value = 0;
        this.WantsSpace.Value = false;
        this.IsReplying.Value = false;
        this.SetApproach(-this.Stage);
    }

    /// <summary>그림자와의 대화창이 닫혔을 때 호출한다.</summary>
    public void OnTalkEnded()
    {
        bool wasReply = this.IsReplying.Value;
        this.IsReplying.Value = false;
        if (wasReply || this.WantsSpace.Value || this.NextStep.Value != Step.None)
            return;
        if (this.Memory.Get().LastAskDay != Game1.Date.TotalDays)
            this.NextStep.Value = Step.Ask;
        else if (this.Stage > 0)
            this.NextStep.Value = Step.Play;
    }

    /// <summary>열린 창이 없을 때 다음 차례를 진행한다. 1초에 세 번 호출한다.</summary>
    public void Update()
    {
        if (this.NextStep.Value == Step.None || Game1.activeClickableMenu is not null || Game1.IsFading())
            return;

        Step step = this.NextStep.Value;
        this.NextStep.Value = Step.None;
        switch (step)
        {
            case Step.Ask:
                this.Ask();
                break;
            case Step.More:
                this.AskMore();
                break;
            case Step.Play:
                this.OfferPlay();
                break;
            case Step.GoHome:
                FarmHouse home = Utility.getHomeOfFarmer(Game1.player);
                Point bed = home.GetPlayerBedSpot();
                LocationRequest request = Game1.getLocationRequest(home.NameOrUniqueName);
                // 집으로 옮기면 게임이 문 앞에 세우므로, 화면이 어두운 동안 침대로 옮긴다
                request.OnWarp += LieDown;
                Game1.warpFarmer(request, bed.X, bed.Y, Game1.down);
                this.NextStep.Value = Step.Wake;
                break;
            case Step.Wake when Game1.currentLocation is FarmHouse:
                LieDown();
                if (this.Lines.PickFrom("scene.wake.") is { } line)
                    Game1.drawObjectDialogue(line.Text);
                this.NextStep.Value = Step.Sleep;
                break;
            case Step.Wake:
                this.NextStep.Value = Step.Wake;
                break;
            case Step.Sleep:
                // 침대에서 "예"를 고른 것과 같다
                Game1.player.isInBed.Value = true;
                Game1.currentLocation.answerDialogueAction("Sleep_Yes", Array.Empty<string>());
                break;
        }
    }

    private static void LieDown()
    {
        if (Game1.currentLocation is FarmHouse home)
            Game1.player.Position = home.GetPlayerBedSpot().ToVector2() * Game1.tileSize;
    }

    private void Ask()
    {
        if (Night.GetMine(Game1.currentLocation) is not { } stranger)
            return;

        MemoryState state = this.Memory.Get();
        bool isNight = this.Stage == StagePoints.Length && Game1.timeOfDay >= NightTime && Game1.Date.TotalDays - state.LastNightDay >= MinDaysBetweenNights;
        bool isAffair = !isNight && this.Stage > 0 && Diary.GetPartners().Count > 0 && Game1.random.Next(100) < AffairChance;
        string kind = isNight ? "night" : isAffair ? $"affair{Math.Min(this.Stage, 2)}" : this.Stage.ToString();
        if (!this.AskScene(stranger, kind, isNight, isFirst: true))
            return;
        state.LastAskDay = Game1.Date.TotalDays;
        this.Memory.Save();
    }

    /// <summary>받아준 장면을 한 걸음 더 이어 간다. 이어질수록 대담해진다.</summary>
    private void AskMore()
    {
        if (Night.GetMine(Game1.currentLocation) is not { } stranger)
            return;
        bool isAffair = this.Stage >= 2 && Diary.GetPartners().Count > 0 && Game1.random.Next(100) < AffairChance;
        int level = Math.Min(this.Stage, Math.Max(1, this.Stage - 1) + this.MoreCount.Value);
        this.MoreCount.Value++;
        this.AskScene(stranger, isAffair ? "more-affair" : $"more{level}", isNight: false, isFirst: false);
    }

    private bool AskScene(NPC stranger, string kind, bool isNight, bool isFirst)
    {
        if (this.Lines.PickFrom($"scene.{kind}.", ".ask") is not { } line)
            return false;
        string scene = line.Key[..^".ask".Length];
        Response[] answers = new[] { "yes", "tease", "no" }.Select(answer => new Response(answer, this.Lines.Get($"{scene}.{answer}"))).ToArray();
        Game1.currentLocation.createQuestionDialogue(line.Text, answers, (_, answer) => this.OnAnswered(stranger, scene, answer, isNight, isFirst));
        return true;
    }

    private void OnAnswered(NPC stranger, string scene, string answer, bool isNight, bool isFirst)
    {
        MemoryState state = this.Memory.Get();
        bool isRefused = answer is not ("yes" or "tease");
        // 이어진 장면까지 세면 너무 빨리 가까워진다
        if (isFirst)
            state.Closeness = Math.Clamp(state.Closeness + (answer == "yes" ? 2 : answer == "tease" ? 1 : -1), 0, StagePoints[^1] + 5);
        if (isFirst && this.Stage >= 2)
            this.Romance.AddDoubt(isRefused ? -1 : isNight ? 2 : 1);
        if (isRefused)
        {
            state.LastRefusedDay = Game1.Date.TotalDays;
            this.WantsSpace.Value = true;
        }
        else if (isNight)
        {
            state.LastNightDay = Game1.Date.TotalDays;
            this.NextStep.Value = Step.GoHome;
        }
        else
            this.ContinueSometimes();
        this.Memory.Save();
        this.SetApproach(isRefused ? RefusedDistance : -this.Stage);

        string key = $"{scene}.{(isRefused ? "no" : answer)}-reply";
        this.Reply(stranger, key, this.Lines.Get(key));
    }

    private void ContinueSometimes()
    {
        if (this.MoreCount.Value < this.Stage && Game1.random.Next(100) < MoreChance)
            this.NextStep.Value = Step.More;
    }

    /// <summary>오늘의 장면이 끝난 뒤에 다시 말을 걸면, 이번에는 플레이어가 먼저 고른다.</summary>
    private void OfferPlay()
    {
        if (Night.GetMine(Game1.currentLocation) is not { } stranger || this.Lines.PickFrom("play.ask.") is not { } question)
            return;

        IEnumerable<string> names = Plays
            .Where(play => play.Stage <= this.Stage && (!PartnerPlays.Contains(play.Name) || Diary.GetPartners().Count > 0))
            .Select(play => play.Name)
            .OrderBy(_ => Game1.random.Next());
        if (Game1.player.ActiveObject?.canBeGivenAsGift() == true)
            names = names.Prepend("gift");
        Response[] answers = names.Take(PlaysPerMenu).Append("leave").Select(name => new Response(name, this.Lines.Get($"play-option.{name}"))).ToArray();
        Game1.currentLocation.createQuestionDialogue(question.Text, answers, (_, name) => this.OnPlayed(stranger, name));
    }

    private void OnPlayed(NPC stranger, string name)
    {
        string kind = name;
        if (name == "gift")
        {
            if (Game1.player.ActiveObject is not { } item)
                return;
            kind = $"gift-{GetGiftKind(item)}";
            Game1.player.reduceActiveItemByOne();
            MemoryState state = this.Memory.Get();
            if (state.LastGiftDay != Game1.Date.TotalDays)
            {
                state.LastGiftDay = Game1.Date.TotalDays;
                state.Closeness = Math.Min(state.Closeness + 1, StagePoints[^1] + 5);
                this.Memory.Save();
            }
        }
        else if (!Plays.Any(play => play.Name == name))
        {
            kind = "leave";
            this.WantsSpace.Value = true;
            this.SetApproach(RefusedDistance);
        }
        else
        {
            // 자국을 남기면 들키기 쉽고, 지우고 가면 덜 의심받는다
            if (name is "mark" or "hide")
                this.Romance.AddDoubt(name == "mark" ? 2 : -1);
            this.ContinueSometimes();
        }

        if (this.Lines.PickFrom($"play.{kind}.") is not { } line)
            return;
        List<string> partners = Diary.GetPartners();
        string text = PartnerPlays.Contains(name) && partners.Count > 0 ? Diary.InsertName(line.Text, GetDisplayName(partners[Game1.random.Next(partners.Count)])) : line.Text;
        this.Reply(stranger, line.Key, text);
    }

    private static string GetDisplayName(string npcName)
    {
        return Game1.getCharacterFromName(npcName)?.displayName ?? npcName;
    }

    private static string GetGiftKind(StardewValley.Object item)
    {
        if (item.Category == StardewValley.Object.flowersCategory)
            return "flower";
        if (item.HasContextTag("alcohol_item"))
            return "drink";
        return item.Edibility > 0 ? "food" : "other";
    }

    private void Reply(NPC stranger, string key, string text)
    {
        this.IsReplying.Value = true;
        Game1.DrawDialogue(new Dialogue(stranger, $"EugeneCha.ShadowsEveryNight:{key}", text));
    }

    private void SetApproach(int approach)
    {
        Game1.player.modData[ApproachKey] = approach.ToString();
    }
}
