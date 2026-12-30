using StardewModdingAPI;
using StardewValley;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>플레이어의 말투. 게임 이벤트에서 고르는 답처럼 상대에 따라 반말과 존댓말을 가린다.</summary>
internal static class Tone
{
    /// <summary>또래나 아이가 아니어도 게임과 모드의 이벤트에서 반말을 쓰는 주민.</summary>
    private static readonly HashSet<string> CasualNames = new()
    {
        "Clint",
        "Susan", "Martin", "SVE_Henchman",
        "Anton", "Paula", "Faye", "Bryle", "Zayne", "Ariah", "Irene", "Daia", "Jio"
    };

    /// <summary>주민에게 하는 말. 반말은 번역 키 뒤에 <c>.casual</c>이 붙고, 없으면 하나로 쓴다.</summary>
    public static string Get(ITranslationHelper translation, NPC npc, string key)
    {
        Translation casual = translation.Get($"{key}.casual");
        return IsCasual(npc) && casual.HasValue() ? casual : translation.Get(key);
    }

    /// <summary>배우자, 또래인 연애 상대, 아이들에게는 반말을 쓴다. 게임 이벤트가 이 기준과 다른 주민은 이름으로 가린다.</summary>
    private static bool IsCasual(NPC npc)
    {
        if (npc.Name == Game1.player.spouse || CasualNames.Contains(npc.Name))
            return true;
        return npc.Name != "Olivia" && (npc.datable.Value || npc.Age == NPC.child);
    }
}
