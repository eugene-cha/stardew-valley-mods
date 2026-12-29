using System.Text.RegularExpressions;
using StardewModdingAPI;
using StardewValley;
using SObject = StardewValley.Object;

namespace EugeneCha.GiftDelivery.Framework;

/// <summary>주민의 말투와 선물에 대한 기분에 맞는 답장을 고른다.</summary>
/// <remarks>
/// 1. 주민 전용 답장 (번역 키 <c>reply.주민.기분.번호</c>)
/// 2. 전용 답장이 없으면 그 주민이 게임에서 선물을 받을 때 하는 말. 모드로 추가된 주민도 자기 말투로 답한다.
/// 3. 둘 다 없으면 누구에게나 어울리는 공통 답장
/// </remarks>
internal sealed class ReplyWriter
{
    private readonly ITranslationHelper Translation;

    public ReplyWriter(ITranslationHelper translation)
    {
        this.Translation = translation;
    }

    public string Write(Farmer player, PlayerState state, NPC npc, SObject gift)
    {
        int taste = npc.getGiftTasteForThisItem(gift);
        string mood = GetMood(npc, gift);

        List<string> choices = this.GetVariants($"reply.{npc.Name}.{mood}");
        if (choices.Count > 0 && mood is "love" or "like" or "birthday" && IsPartner(player, npc))
            choices.AddRange(this.GetVariants($"reply.{npc.Name}.partner"));
        if (choices.Count == 0 && GetGameReaction(player, npc, gift, taste) is { } reaction)
            choices.Add(reaction);
        if (choices.Count == 0)
            choices = this.GetVariants($"reply.{mood}");

        // 같은 주민이 똑같은 답장을 연달아 보내지 않게 한다
        if (choices.Count > 1 && state.LastReplies.TryGetValue(npc.Name, out string? last))
            choices.Remove(last);

        string text = choices[Game1.random.Next(choices.Count)];
        state.LastReplies[npc.Name] = text;
        return text.Replace("@", player.Name);
    }

    /// <summary>선물에 대한 기분. 답장의 번역 키에 쓴다.</summary>
    public static string GetMood(NPC npc, SObject gift)
    {
        string mood = npc.getGiftTasteForThisItem(gift) switch
        {
            NPC.gift_taste_love or 7 => "love", // 7: 스타드롭 차
            NPC.gift_taste_like => "like",
            NPC.gift_taste_dislike => "dislike",
            NPC.gift_taste_hate => "hate",
            _ => "neutral"
        };
        return mood is not ("dislike" or "hate") && GiftRules.IsBirthday(npc, Game1.Date.TotalDays) ? "birthday" : mood;
    }

    private static bool IsPartner(Farmer player, NPC npc)
    {
        return player.friendshipData.TryGetValue(npc.Name, out Friendship friendship)
            && (friendship.IsDating() || friendship.IsEngaged() || friendship.IsMarried());
    }

    /// <summary>1번부터 이어지는 번역을 모두 가져온다.</summary>
    private List<string> GetVariants(string key)
    {
        var variants = new List<string>();
        for (int i = 1; this.Translation.Get($"{key}.{i}") is var text && text.HasValue(); i++)
            variants.Add(text);
        return variants;
    }

    /// <summary>게임에서 선물을 직접 건넸을 때의 대사를 편지에 쓸 수 있는 글로 바꾼다.</summary>
    private static string? GetGameReaction(Farmer player, NPC npc, SObject gift, int taste)
    {
        Dialogue? dialogue = npc.GetGiftReaction(player, gift, taste);
        if (dialogue is null)
            return null;

        string text = dialogue.ReplacePlayerEnteredStrings(string.Join(" ", dialogue.dialogues.Select(line => line.Text)));
        text = Regex.Replace(text, @"\$[a-zA-Z0-9]+", ""); // 표정 명령 ($h, $s 등)
        text = Regex.Replace(text.Replace('^', ' '), @"\s+", " ").Trim();
        return text.Length > 0 ? text : null;
    }
}
