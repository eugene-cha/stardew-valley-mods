using StardewModdingAPI;
using StardewValley;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>주민이 보낼 말을 고른다.</summary>
/// <remarks>주민 전용 글(번역 키 <c>주제.주민.종류.번호</c>)이 없으면 공통 글(<c>주제.종류.번호</c>)을 쓴다.</remarks>
internal sealed class VillagerLines
{
    private readonly ITranslationHelper Translation;
    private readonly ChatLog Chats;

    public VillagerLines(ITranslationHelper translation, ChatLog chats)
    {
        this.Translation = translation;
        this.Chats = chats;
    }

    /// <param name="extraKind">함께 고를 다른 종류의 전용 글.</param>
    public string Pick(NPC npc, string subject, string kind, string? extraKind = null)
    {
        List<string> choices = this.GetVariants($"{subject}.{npc.Name}.{kind}");
        if (extraKind is not null)
            choices.AddRange(this.GetVariants($"{subject}.{npc.Name}.{extraKind}"));
        if (choices.Count == 0)
            choices = this.GetVariants($"{subject}.{kind}");

        // 대화방에 남아 있는 말은 되도록 피한다
        choices = choices.Select(text => text.Replace("@", Game1.player.Name)).ToList();
        List<string> fresh = choices.Where(text => this.Chats.GetChat(npc.Name).All(message => message.Text != text)).ToList();
        if (fresh.Count > 0)
            choices = fresh;
        return choices[Game1.random.Next(choices.Count)];
    }

    /// <summary>카메라로 찍은 사진을 본 주민의 말.</summary>
    public string PickPhotoReaction(NPC npc, Photo photo)
    {
        return this.Pick(npc, "photo", photo.People.Contains(npc.Name) ? "me" : "any");
    }

    /// <summary>1번부터 이어지는 번역을 모두 가져온다.</summary>
    private List<string> GetVariants(string key)
    {
        var variants = new List<string>();
        for (int i = 1; this.Translation.Get($"{key}.{i}") is var text && text.HasValue(); i++)
            variants.Add(text);
        return variants;
    }
}
