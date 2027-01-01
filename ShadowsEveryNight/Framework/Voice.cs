using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Locations;

namespace EugeneCha.ShadowsEveryNight.Framework;

/// <summary>그림자가 하는 말. 말을 걸었을 때의 대사와, 따라오며 중얼거리는 말풍선이 있다.</summary>
internal sealed class Voice
{
    /// <summary>한 번 이야기한 뒤 새로운 말을 할 때까지의 시간 (분).</summary>
    private const int MinutesBetweenTalks = 40;

    /// <summary>말풍선 사이의 간격 (1초에 세 번 세는 단위).</summary>
    private const int UpdatesBetweenBubbles = 75;

    /// <summary>처음 말을 걸었을 때 원본의 대사 대신 새 대사를 할 확률.</summary>
    private const int NewLineChance = 65;

    /// <summary>따라오며 중얼거릴 때 오늘 한 일을 꺼낼 확률.</summary>
    private const int TodayBubbleChance = 40;

    private const int HearingDistance = 11;

    private sealed class ScreenState
    {
        public bool IsPrepared;
        public int LastTalk = -1;
        public bool IsTalking;
        public int UpdatesToBubble;
        public bool HasAppeared;
        public bool WasWatching;
    }

    private readonly Lines Lines;
    private readonly Memory Memory;
    private readonly Bond Bond;
    private readonly Diary Diary;
    private readonly PerScreen<ScreenState> Screen = new(() => new());

    public Voice(Lines lines, Memory memory, Bond bond, Diary diary)
    {
        this.Lines = lines;
        this.Memory = memory;
        this.Bond = bond;
        this.Diary = diary;
    }

    public void StartDay()
    {
        this.Screen.Value = new ScreenState();
    }

    /// <summary>1초에 세 번 호출한다.</summary>
    public void Update()
    {
        this.RememberPlace();

        NPC? stranger = Night.GetMine(Game1.currentLocation);
        if (stranger is null || Game1.activeClickableMenu is not null)
            return;

        this.PrepareTalk(stranger);
        if (Night.GetDistance(Game1.player, stranger) <= HearingDistance)
            this.Mutter(stranger);
    }

    public void OnTalked()
    {
        this.Screen.Value.IsTalking = true;
        this.Screen.Value.LastTalk = Utility.ConvertTimeToMinutes(Game1.timeOfDay);
        this.Memory.Get().LastTalkDay = Game1.Date.TotalDays;
        this.Memory.Save();
    }

    /// <returns>방금 닫힌 대화창이 그림자와의 대화였는지.</returns>
    public bool EndTalk()
    {
        bool wasTalking = this.Screen.Value.IsTalking;
        this.Screen.Value.IsTalking = false;
        return wasTalking;
    }

    /// <summary>편지에서 이야기할 수 있게, 밤에 마지막으로 있던 바깥을 기억한다.</summary>
    private void RememberPlace()
    {
        GameLocation location = Game1.currentLocation;
        MemoryState state = this.Memory.Get();
        if (!Night.IsOutside(location) || (state.LastOutsideDay == Game1.Date.TotalDays && state.LastPlace == location.DisplayName))
            return;
        state.LastOutsideDay = Game1.Date.TotalDays;
        state.LastPlace = location.DisplayName;
        this.Memory.Save();
    }

    /// <summary>말을 걸면 할 말을 미리 넣어 둔다. 오늘 한 일을 먼저 이야기하고, 원본의 대사도 섞여 나온다.</summary>
    private void PrepareTalk(NPC stranger)
    {
        ScreenState screen = this.Screen.Value;
        (string Key, string Text)? today = null;
        if (!screen.IsPrepared)
        {
            screen.IsPrepared = true;
            today = this.Diary.Pick("talk");
            if (today is null && stranger.CurrentDialogue.Count > 0 && Game1.random.Next(100) >= NewLineChance)
                return;
            stranger.CurrentDialogue.Clear();
        }

        bool isAgain = screen.LastTalk >= 0;
        if (stranger.CurrentDialogue.Count > 0 || (isAgain && Utility.ConvertTimeToMinutes(Game1.timeOfDay) - screen.LastTalk < MinutesBetweenTalks))
            return;
        if (isAgain)
            today = this.Diary.Pick("talk");
        if ((today ?? this.Lines.Pick("talk", this.GetSituations(isAgain).ToArray())) is { } line)
            stranger.CurrentDialogue.Push(new Dialogue(stranger, $"EugeneCha.ShadowsEveryNight:{line.Key}", line.Text));
    }

    /// <summary>지금 이야기할 만한 상황들.</summary>
    private IEnumerable<string> GetSituations(bool isAgain)
    {
        Farmer player = Game1.player;
        GameLocation location = Game1.currentLocation;
        yield return Game1.currentSeason;
        foreach (int stage in Enumerable.Range(1, this.Bond.Stage))
            yield return $"stage{stage}";
        if (isAgain)
            yield return "again";
        if (Game1.timeOfDay >= 2400)
            yield return "late";
        if (location.IsRainingHere())
            yield return "rain";
        if (location.IsSnowingHere())
            yield return "snow";
        if (location is Farm)
            yield return "farm";
        if (location is Town)
            yield return "town";
        if (location is Mountain)
            yield return "mountain";
        if (location is Forest)
            yield return "forest";
        if (location is Beach)
            yield return "beach";
        if (player.isMarriedOrRoommates())
            yield return "married";
        if (player.isRidingHorse())
            yield return "horse";
        if (player.health < player.maxHealth / 2)
            yield return "hurt";
        if (player.Stamina < player.MaxStamina * 0.25f)
            yield return "tired";
        if (!isAgain && this.Memory.Get().LastTalkDay == Game1.Date.TotalDays - 1)
            yield return "yesterday";
        if (!isAgain && this.Memory.Get().LastTalkDay is > 0 and var day && Game1.Date.TotalDays - day >= 4)
            yield return "missed";
    }

    /// <summary>따라오면서 가끔 말풍선을 띄운다.</summary>
    private void Mutter(NPC stranger)
    {
        ScreenState screen = this.Screen.Value;
        bool isWatching = Night.IsWatching(Game1.player, stranger);
        bool hasTurned = isWatching && !screen.WasWatching;
        screen.WasWatching = isWatching;
        if (screen.UpdatesToBubble-- > 0)
            return;

        string? situation = !screen.HasAppeared ? "appear"
            : hasTurned && Game1.random.Next(100) < 50 ? "watched"
            : !isWatching && Game1.random.Next(100) < 4 ? "follow"
            : null;
        if (situation is null)
            return;
        (string Key, string Text)? today = situation == "follow" && Game1.random.Next(100) < TodayBubbleChance ? this.Diary.Pick("bubble") : null;
        if ((today ?? this.Lines.Pick("bubble", situation == "follow" && this.Bond.Stage >= 2 ? new[] { "follow", "close" } : new[] { situation })) is not { } line)
            return;
        screen.HasAppeared = true;
        screen.UpdatesToBubble = UpdatesBetweenBubbles;
        stranger.showTextAboveHead(line.Text.Replace("@", Game1.player.Name));
    }
}
