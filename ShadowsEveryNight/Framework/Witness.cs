using StardewModdingAPI.Utilities;
using StardewValley;

namespace EugeneCha.ShadowsEveryNight.Framework;

/// <summary>배우자나 연인이 가끔 농장 근처에서 본 수상한 사람 이야기를 꺼낸다. 그 주민과의 대화가 끝난 뒤에 이어서 말하고, 플레이어를 의심하면 대답을 고르게 한다 (<see cref="Romance"/>).</summary>
internal sealed class Witness
{
    private const int Chance = 40;
    private const int MinDaysBetween = 3;

    /// <summary>플레이어를 의심하기 시작하는 단계 (<see cref="Bond.Stage"/>).</summary>
    private const int DoubtStage = 2;

    private readonly Lines Lines;
    private readonly Memory Memory;
    private readonly Bond Bond;
    private readonly Romance Romance;

    /// <summary>오늘 말을 꺼낼지. 하루에 한 번만 정한다.</summary>
    private readonly PerScreen<bool> IsPlanned = new();
    private readonly PerScreen<NPC?> Speaker = new();
    private readonly PerScreen<bool> IsWaiting = new();

    public Witness(Lines lines, Memory memory, Bond bond, Romance romance)
    {
        this.Romance = romance;
        this.Lines = lines;
        this.Memory = memory;
        this.Bond = bond;
    }

    public void StartDay()
    {
        this.Speaker.Value = null;
        this.IsWaiting.Value = false;
        this.IsPlanned.Value = Game1.Date.TotalDays - this.Memory.Get().LastWitnessDay >= MinDaysBetween
            && Game1.random.Next(100) < Chance
            && Night.GetStranger() is { } stranger && !Night.IsKeptAway(stranger);
    }

    /// <summary>주민과의 대화창이 열렸을 때 호출한다.</summary>
    public void OnTalkStarted(NPC? speaker)
    {
        this.Speaker.Value = speaker is not null && IsPartner(speaker) && (this.IsPlanned.Value || this.Romance.GetTopic(speaker.Name) is not null) ? speaker : null;
    }

    /// <summary>대화창이 닫혔을 때 호출한다.</summary>
    public void OnTalkEnded()
    {
        this.IsWaiting.Value = this.Speaker.Value is not null;
    }

    /// <summary>열린 창이 없을 때 이어서 말한다. 1초에 세 번 호출한다.</summary>
    public void Update()
    {
        if (!this.IsWaiting.Value || Game1.activeClickableMenu is not null || Game1.eventUp || Game1.IsFading())
            return;

        NPC speaker = this.Speaker.Value!;
        this.IsWaiting.Value = false;
        this.Speaker.Value = null;
        // 선물을 받거나 다른 일로 자리를 떠났으면 다음에 말한다
        if (speaker.currentLocation != Game1.currentLocation)
            return;

        if (this.Romance.GetTopic(speaker.Name) is { } topic)
        {
            this.Romance.Speak(speaker, topic);
            return;
        }
        if (!this.IsPlanned.Value)
            return;

        this.IsPlanned.Value = false;
        string[] kinds = this.Bond.Stage >= DoubtStage ? new[] { "sight", "doubt" } : new[] { "sight" };
        if ((this.Lines.PickFrom("witness", speaker.Name, kinds) ?? this.Lines.PickFrom("witness", "any", kinds)) is not { } line)
            return;
        this.Memory.Get().LastWitnessDay = Game1.Date.TotalDays;
        this.Memory.Save();
        Game1.DrawDialogue(new Dialogue(speaker, $"EugeneCha.ShadowsEveryNight:{line.Key}", line.Text));
        if (line.Key.Contains(".doubt."))
            this.Romance.Confront(speaker);
    }

    private static bool IsPartner(NPC? npc)
    {
        return npc is not null
            && Game1.player.friendshipData.TryGetValue(npc.Name, out Friendship friendship)
            && (friendship.IsDating() || friendship.IsEngaged() || friendship.IsMarried());
    }
}
