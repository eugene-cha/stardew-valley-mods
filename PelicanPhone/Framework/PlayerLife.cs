using StardewValley;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>플레이어에게 생긴 큰일(연애 시작, 결혼, 아이)을 아침마다 알아낸다. 소문이 퍼지듯 그날 하루 주민들이 이야기한다.</summary>
internal static class PlayerLife
{
    /// <summary>큰일의 종류. 연락과 소식의 번역 키에 쓴다.</summary>
    public const string Dating = "dating";
    public const string Wedding = "wedding";
    public const string Baby = "baby";

    /// <summary>오늘 이야기할 큰일. 없으면 <c>null</c>.</summary>
    public static string? GetToday(ChatLog chats)
    {
        if (chats.Life is not { } life || life.Day != Game1.Date.TotalDays)
            chats.Life = life = Check(chats.Life);
        return life.Event;
    }

    /// <summary>어제까지와 달라진 것을 찾는다. 모드를 처음 켠 날에는 기억만 해 둔다.</summary>
    private static LifeState Check(LifeState? last)
    {
        var partners = new List<string>();
        foreach (string name in Game1.player.friendshipData.Keys)
        {
            Friendship friendship = Game1.player.friendshipData[name];
            // 크로버스처럼 함께 사는 친구는 결혼이 아니다
            if (friendship.IsRoommate())
                continue;
            if (friendship.IsDating() || friendship.IsEngaged() || friendship.IsMarried())
                partners.Add($"{Dating}:{name}");
            if (friendship.IsMarried())
                partners.Add($"{Wedding}:{name}");
        }

        var life = new LifeState { Day = Game1.Date.TotalDays, Partners = partners, Children = Game1.player.getChildrenCount() };
        if (last is not null)
        {
            List<string> added = partners.Except(last.Partners).ToList();
            life.Event = added.Exists(entry => entry.StartsWith(Wedding)) ? Wedding
                : life.Children > last.Children ? Baby
                : added.Count > 0 ? Dating
                : null;
        }
        return life;
    }
}

/// <summary>마지막으로 확인한 플레이어의 연인과 아이.</summary>
public sealed class LifeState
{
    public int Day { get; set; }

    /// <summary><c>종류:주민</c> (예: <c>dating:Haley</c>).</summary>
    public List<string> Partners { get; set; } = new();

    public int Children { get; set; }

    /// <summary>그날 이야기할 큰일.</summary>
    public string? Event { get; set; }
}
