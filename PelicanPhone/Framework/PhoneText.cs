using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewValley;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>날짜와 시각을 화면에 보여줄 글로 바꾼다.</summary>
internal sealed class PhoneText
{
    private readonly ITranslationHelper Translation;

    public PhoneText(ITranslationHelper translation)
    {
        this.Translation = translation;
    }

    public static string FormatDate(int day)
    {
        return SDate.From(WorldDate.ForDaysPlayed(day)).ToLocaleString(withYear: false);
    }

    /// <summary>오전과 오후를 붙인 시각.</summary>
    public string FormatTime(int time)
    {
        // 게임의 시각은 새벽에 2400, 2500으로 이어진다
        string key = time % 2400 < 1200 ? "time.am" : "time.pm";
        return this.Translation.Get(key, new { time = Game1.getTimeOfDayString(time) });
    }
}
