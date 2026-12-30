using StardewModdingAPI;
using StardewValley;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>플레이어의 말투. 게임 이벤트에서 고르는 답처럼 상대에 따라 반말과 존댓말을 가린다.</summary>
internal static class Tone
{
    /// <summary>주민에게 하는 말. 반말은 번역 키 뒤에 <c>.casual</c>이 붙고, 없으면 하나로 쓴다.</summary>
    public static string Get(ITranslationHelper translation, NPC npc, string key)
    {
        Translation casual = translation.Get($"{key}.casual");
        return IsCasual(npc) && casual.HasValue() ? casual : translation.Get(key);
    }

    /// <summary>배우자, 또래인 연애 상대, 아이들에게는 반말을 쓴다. 게임 이벤트가 이 기준과 다른 주민은 이름으로 가린다.</summary>
    private static bool IsCasual(NPC npc)
    {
        if (npc.Name == Game1.player.spouse)
            return true;
        return npc.Name switch
        {
            "Clint" or "Susan" => true,
            "Olivia" => false,
            _ => npc.datable.Value || npc.Age == NPC.child
        };
    }
}
