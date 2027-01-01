using StardewModdingAPI;
using StardewValley;

namespace EugeneCha.ShadowsEveryNight.Framework;

/// <summary>발신인을 알 수 없는 편지. 하루가 끝날 때 그날 본 것을 바탕으로 써서 다음 날 아침 우편함에 넣는다.</summary>
internal sealed class Letters
{
    /// <summary>편지 사이의 가장 짧은 간격 (일). 많이 가까워지면 날마다 오기도 한다.</summary>
    private int MinDaysBetween => this.Bond.Stage >= Diary.CloseStage ? 1 : 2;

    private readonly string ModId;
    private readonly Night Night;
    private readonly IModHelper Helper;
    private readonly Lines Lines;
    private readonly Memory Memory;
    private readonly Bond Bond;
    private readonly Diary Diary;

    public Letters(string modId, Night night, IModHelper helper, Lines lines, Memory memory, Bond bond, Diary diary)
    {
        this.ModId = modId;
        this.Night = night;
        this.Helper = helper;
        this.Lines = lines;
        this.Memory = memory;
        this.Bond = bond;
        this.Diary = diary;
    }

    public void InvalidateMail()
    {
        this.Helper.GameContent.InvalidateCache(asset => asset.NameWithoutLocale.IsEquivalentTo("Data/mail"));
    }

    /// <summary>받은 편지를 게임의 편지 목록에 넣는다.</summary>
    public void AddTo(IDictionary<string, string> mail)
    {
        if (!Context.IsWorldReady && Game1.player is null)
            return;
        foreach ((string key, string text) in this.Memory.Get().Letters)
            mail[key] = text;
    }

    /// <summary>하루가 끝날 때 내일 아침에 올 편지를 정한다.</summary>
    public void WriteForTomorrow()
    {
        MemoryState state = this.Memory.Get();
        int tomorrow = Game1.Date.TotalDays + 1;
        // 함께 밤을 보낸 다음 날에는 꼭 온다
        bool isMorningAfter = state.LastNightDay == Game1.Date.TotalDays;
        if (!isMorningAfter && (tomorrow - state.LastLetterDay < this.MinDaysBetween || !this.Night.RollLetter(Game1.random)))
            return;
        if (Night.GetStranger() is not { } stranger || Night.IsKeptAway(stranger))
            return;

        // 첫 편지는 자신을 알리는 글로 시작한다
        var picked = isMorningAfter ? this.Lines.PickFrom("letter.morning.")
            : state.Letters.Count == 0 ? this.Lines.PickFrom("letter.first.")
            : this.Diary.Pick("letter") ?? this.Lines.Pick("letter", this.GetSituations(state).ToArray());
        if (picked is not { } line)
            return;

        string key = $"{this.ModId}/{line.Key}";
        string text = line.Text.Replace("{{place}}", state.LastPlace).Replace("{{nights}}", state.NightsMet.ToString()).Replace("{{time}}", Game1.getTimeOfDayString(Game1.timeOfDay));
        state.Letters[key] = $"[letterbg 3]{text}[#]{this.Lines.Get("letter-title")}";
        state.LastLetterDay = tomorrow;
        this.Memory.Save();
        this.InvalidateMail();
        Game1.player.mailbox.Add(key);
    }

    private IEnumerable<string> GetSituations(MemoryState state)
    {
        int today = Game1.Date.TotalDays;
        yield return Game1.currentSeason;
        yield return "gift";
        foreach (int stage in Enumerable.Range(1, this.Bond.Stage))
            yield return $"stage{stage}";
        if (state.LastRefusedDay == today)
            yield return "refused";
        if (Game1.timeOfDay >= 2400)
            yield return "late";
        if (Game1.timeOfDay < 2000)
            yield return "early";
        if (Game1.isRaining)
            yield return "rain";
        if (Game1.isSnowing)
            yield return "snow";
        if (state.NightsMet >= Voice.CountedNights && state.LastTalkDay == today)
            yield return "count";
        if (state.LastTalkDay == today)
            yield return "talked";
        if (state.LastOutsideDay == today && state.LastPlace is not null)
            yield return "place";
        if (Game1.player.isMarriedOrRoommates())
            yield return "married";
    }
}
