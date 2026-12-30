using StardewModdingAPI;
using StardewValley;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>플레이어가 보내는 답과 사진, 그리고 주민의 반응.</summary>
internal sealed class Conversation
{
    /// <summary>하루에 한 번 오르는 호감도. 직접 대화(20)의 절반이다.</summary>
    private const int FriendshipBonus = 10;

    private readonly ITranslationHelper Translation;
    private readonly ChatLog Chats;
    private readonly VillagerLines Lines;

    public Conversation(ITranslationHelper translation, ChatLog chats, VillagerLines lines)
    {
        this.Translation = translation;
        this.Chats = chats;
        this.Lines = lines;
    }

    /// <summary>주민의 연락에 고를 수 있는 답. 이미 답했거나 답할 연락이 없으면 비어 있다.</summary>
    public List<(string Text, Action Send)> GetChoices(NPC npc)
    {
        var choices = new List<(string, Action)>();
        if (this.Chats.GetTopic(npc.Name) is not { } topic)
            return choices;

        for (int i = 1; i <= 2; i++)
        {
            // 생일 이야기는 두 답이 모두 반갑고, 나머지는 두 번째가 시큰둥한 답이다
            string mood = topic is "eve" or "birthday" ? topic : i == 1 ? "warm" : "cool";
            string text = Tone.Get(this.Translation, npc, $"choice.{topic}.{i}");
            choices.Add((text, () => this.Answer(npc, text, mood)));
        }
        return choices;
    }

    /// <summary>카메라로 찍은 사진을 보내고 반응을 받는다.</summary>
    public void SendPhoto(NPC npc, Photo photo)
    {
        this.Chats.AddMine(npc.Name, "", photo);
        this.Chats.AddMessage(npc.Name, this.Lines.Pick(npc, "photo", photo.People.Contains(npc.Name) ? "me" : "any"), null);
        this.AddBonus(npc);
    }

    private void Answer(NPC npc, string text, string mood)
    {
        this.Chats.AddMine(npc.Name, text, null);
        this.Chats.ClearTopic(npc.Name);
        this.Chats.AddMessage(npc.Name, this.Lines.Pick(npc, "answer", mood), null);
        if (mood != "cool")
            this.AddBonus(npc);
    }

    /// <summary>오늘 아직 오르지 않았으면 호감도를 조금 올린다.</summary>
    public void AddBonus(NPC npc)
    {
        if (this.Chats.LastBonusDay == Game1.Date.TotalDays)
            return;

        Game1.player.changeFriendship(FriendshipBonus, npc);
        this.Chats.LastBonusDay = Game1.Date.TotalDays;
    }
}
