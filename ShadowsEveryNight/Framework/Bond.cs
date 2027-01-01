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

    private enum Step
    {
        None,
        Ask,
        GoHome,
        Wake,
        Sleep
    }

    private readonly Lines Lines;
    private readonly Memory Memory;
    private readonly PerScreen<Step> NextStep = new();

    public Bond(Lines lines, Memory memory)
    {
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

    public void StartDay()
    {
        this.NextStep.Value = Step.None;
        this.SetApproach(-this.Stage);
    }

    /// <summary>그림자와의 대화창이 닫혔을 때 호출한다.</summary>
    public void OnTalkEnded()
    {
        if (this.NextStep.Value == Step.None && this.Memory.Get().LastAskDay != Game1.Date.TotalDays)
            this.NextStep.Value = Step.Ask;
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
        if (this.Lines.PickFrom($"scene.{kind}.", ".ask") is not { } line)
            return;

        state.LastAskDay = Game1.Date.TotalDays;
        this.Memory.Save();
        string scene = line.Key[..^".ask".Length];
        Response[] answers = new[] { "yes", "tease", "no" }.Select(answer => new Response(answer, this.Lines.Get($"{scene}.{answer}"))).ToArray();
        Game1.currentLocation.createQuestionDialogue(line.Text, answers, (_, answer) => this.OnAnswered(stranger, scene, answer, isNight));
    }

    private void OnAnswered(NPC stranger, string scene, string answer, bool isNight)
    {
        MemoryState state = this.Memory.Get();
        bool isRefused = answer is not ("yes" or "tease");
        state.Closeness = Math.Clamp(state.Closeness + (answer == "yes" ? 2 : answer == "tease" ? 1 : -1), 0, StagePoints[^1] + 5);
        if (isRefused)
            state.LastRefusedDay = Game1.Date.TotalDays;
        else if (isNight)
        {
            state.LastNightDay = Game1.Date.TotalDays;
            this.NextStep.Value = Step.GoHome;
        }
        this.Memory.Save();
        this.SetApproach(isRefused ? RefusedDistance : -this.Stage);

        string key = $"{scene}.{(isRefused ? "no" : answer)}-reply";
        Game1.DrawDialogue(new Dialogue(stranger, $"EugeneCha.ShadowsEveryNight:{key}", this.Lines.Get(key)));
    }

    private void SetApproach(int approach)
    {
        Game1.player.modData[ApproachKey] = approach.ToString();
    }
}
