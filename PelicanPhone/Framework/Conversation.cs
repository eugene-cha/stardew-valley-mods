using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewValley;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>플레이어가 보내는 답과 사진, 그리고 주민의 반응.</summary>
internal sealed class Conversation
{
    /// <summary>하루에 한 번 오르는 호감도. 직접 대화(20)의 절반이다.</summary>
    private const int FriendshipBonus = 10;

    /// <summary>답장이 오는 시각의 규칙 (분). 선물 답장과 같다: 10분~4시간 뒤, 새벽 1시 20분까지.</summary>
    private const int MinReplyDelay = 10;
    private const int MaxReplyDelay = 4 * 60;
    private const int LastReply = 25 * 60 + 20;

    /// <summary>그보다 늦게 보내면 다음 날 아침에 답한다 (오전 7~10시).</summary>
    private const int MorningStart = 7 * 60;
    private const int MorningEnd = 10 * 60;

    private readonly ITranslationHelper Translation;
    private readonly ChatLog Chats;
    private readonly VillagerLines Lines;

    /// <summary>주민마다 다른 답을 몇 번 봤는지.</summary>
    private readonly PerScreen<Dictionary<string, int>> Rounds = new(() => new());

    public Conversation(ITranslationHelper translation, ChatLog chats, VillagerLines lines)
    {
        this.Translation = translation;
        this.Chats = chats;
        this.Lines = lines;
    }

    /// <summary>주민의 연락에 고를 수 있는 답 네 가지. 이미 답했거나 답할 연락이 없으면 비어 있다.</summary>
    public List<(string Text, Action Send)> GetChoices(NPC npc)
    {
        var choices = new List<(string, Action)>();
        if (this.Chats.GetTopicMessage(npc.Name) is not { Topic: { } topic } message)
            return choices;

        // 메시지마다 다른 답에서 시작하고, 화면을 다시 열어도 그대로다
        int start = (int)((uint)Game1.hash.GetDeterministicHashCode($"{npc.Name} {message.Day} {message.Time}") % 1000);
        int round = this.Rounds.Value.GetValueOrDefault(npc.Name);
        void Add(string kind, string mood, int index)
        {
            List<string> texts = this.GetUnsentTexts(npc, $"choice.{kind}");
            string text = texts[(start + index) % texts.Count];
            choices.Add((text, () => this.Answer(npc, text, mood)));
        }

        if (topic is "eve" or "birthday")
        {
            for (int i = 0; i < 4; i++)
                Add(topic, topic, round * 4 + i);
            return choices;
        }
        Add($"{topic}.warm", "warm", round);
        Add($"{topic}.ask", "ask", round);
        if (Friends.IsPartner(npc) && round % 2 == 0)
            Add("love", "love", round / 2);
        else
            Add($"{topic}.joke", "joke", round);
        Add($"{topic}.cool", "cool", round);
        return choices;
    }

    /// <summary>다른 답을 보여준다. 모두 보면 처음으로 돌아온다.</summary>
    public void ShowOtherChoices(string npcName)
    {
        this.Rounds.Value[npcName] = this.Rounds.Value.GetValueOrDefault(npcName) + 1;
    }

    /// <summary>1번부터 이어지는 답 중 이 대화방에서 최근에 보내지 않은 것. 모두 보냈으면 전부다.</summary>
    private List<string> GetUnsentTexts(NPC npc, string key)
    {
        var texts = new List<string>();
        for (int i = 1; this.Translation.Get($"{key}.{i}").HasValue(); i++)
            texts.Add(Tone.Get(this.Translation, npc, $"{key}.{i}"));
        List<string> unsent = texts.Where(text => this.Chats.GetChat(npc.Name).All(message => !message.FromMe || message.Text != text)).ToList();
        return unsent.Count > 0 ? unsent : texts;
    }

    /// <summary>카메라로 찍은 사진을 보낸다. 반응은 나중에 온다.</summary>
    public void SendPhoto(NPC npc, Photo photo)
    {
        this.Chats.AddMine(npc.Name, "", photo);
        this.PlanReply(npc, "", photo);
        this.AddBonus(npc);
    }

    private void Answer(NPC npc, string text, string mood)
    {
        this.Chats.AddMine(npc.Name, text, null);
        this.Chats.ClearTopic(npc.Name);
        this.Rounds.Value.Remove(npc.Name);
        this.PlanReply(npc, mood, null);
        if (mood != "cool")
            this.AddBonus(npc);
    }

    /// <summary>시간이 된 답장을 대화방에 넣는다.</summary>
    /// <returns>답장한 주민의 이름.</returns>
    public List<string> ReceiveReplies()
    {
        var senders = new List<string>();
        int today = Game1.Date.TotalDays;
        foreach (PendingReply reply in this.Chats.Replies.Where(reply => reply.Day < today || (reply.Day == today && reply.Time <= Game1.timeOfDay)).ToArray())
        {
            if (Game1.getCharacterFromName(reply.NpcName) is not { } npc)
            {
                this.Chats.CancelReply(reply);
                continue;
            }
            this.Chats.ReceiveReply(reply, reply.Photo is null ? this.Lines.Pick(npc, "answer", reply.Mood) : this.Lines.PickPhotoReaction(npc, reply.Photo));
            senders.Add(npc.Name);
        }
        return senders;
    }

    private void PlanReply(NPC npc, string mood, Photo? photo)
    {
        int day = Game1.Date.TotalDays;
        int now = Utility.ConvertTimeToMinutes(Game1.timeOfDay);
        (int min, int max) = (now + MinReplyDelay, Math.Min(now + MaxReplyDelay, LastReply));
        if (min > LastReply)
        {
            day++;
            (min, max) = (MorningStart, MorningEnd);
        }
        // 여러 번 보냈으면 보낸 순서대로 답한다
        foreach (PendingReply earlier in this.Chats.Replies.Where(reply => reply.NpcName == npc.Name && reply.Day == day))
            min = Math.Max(min, Utility.ConvertTimeToMinutes(earlier.Time));

        int minutes = min + Game1.random.Next((max - min) / 10 + 1) * 10;
        this.Chats.AddReply(new PendingReply { NpcName = npc.Name, Day = day, Time = minutes / 60 * 100 + minutes % 60, Mood = mood, Photo = photo });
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
