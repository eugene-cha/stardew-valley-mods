using StardewValley;
using StardewValley.Characters;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>만난 주민과 생일 정보를 구한다.</summary>
internal static class Friends
{
    /// <summary>생일을 미리 보여줄 날 수.</summary>
    public const int BirthdayRange = 7;

    /// <summary>만난 주민 중 선물을 받을 수 있는 주민을 가까운 순서로 구한다.</summary>
    public static List<NPC> GetAll()
    {
        Farmer player = Game1.player;
        return player.friendshipData.Keys
            .Select(name => Game1.getCharacterFromName(name))
            .Where(npc => npc is not null and not Child && npc.CanReceiveGifts() && !player.friendshipData[npc.Name].IsDivorced())
            .OrderByDescending(npc => player.friendshipData[npc.Name].Points)
            .ToList();
    }

    /// <summary>생일까지 남은 날. <see cref="BirthdayRange"/>보다 멀면 <c>null</c>.</summary>
    public static int? GetDaysToBirthday(NPC npc)
    {
        for (int days = 0; days <= BirthdayRange; days++)
        {
            WorldDate date = WorldDate.ForDaysPlayed(Game1.Date.TotalDays + days);
            if (npc.Birthday_Season == date.SeasonKey && npc.Birthday_Day == date.DayOfMonth)
                return days;
        }
        return null;
    }

    /// <summary>가장 가까운 생일. <see cref="BirthdayRange"/> 안에 없으면 <c>null</c>.</summary>
    public static (NPC Npc, int Days)? GetNextBirthday()
    {
        return GetAll()
            .Select(npc => (Npc: npc, Days: GetDaysToBirthday(npc)))
            .Where(entry => entry.Days is not null)
            .OrderBy(entry => entry.Days)
            .Select(entry => ((NPC, int)?)(entry.Npc, entry.Days!.Value))
            .FirstOrDefault();
    }

    /// <summary>사귀거나 결혼한 사이인지.</summary>
    public static bool IsPartner(NPC npc)
    {
        return Game1.player.friendshipData.TryGetValue(npc.Name, out Friendship friendship)
            && (friendship.IsDating() || friendship.IsEngaged() || friendship.IsMarried());
    }
}
