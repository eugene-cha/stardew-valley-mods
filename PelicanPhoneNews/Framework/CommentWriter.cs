using System.Text.RegularExpressions;
using StardewModdingAPI;
using StardewValley;

namespace EugeneCha.PelicanPhoneNews.Framework;

/// <summary>플레이어의 글에 주민이 달 답글을 고른다.</summary>
/// <remarks>글에서 낱말을 찾아 주제를 정하고(<c>comment.words.주제</c>), 주민의 말투에 맞는 답글(<c>comment.말투.주제.번호</c>)이나 전용 답글(<c>comment.주민.번호</c>)을 쓴다. 주제가 없는 언어에서는 <c>comment.any.번호</c>만 쓴다.</remarks>
internal sealed class CommentWriter
{
    private const int PhotoReactionChance = 50;
    private const int TopicChance = 70;

    /// <summary>먼저 찾은 주제를 쓴다. 슬픈 글에 엉뚱한 답글이 달리지 않게 앞에 둔다.</summary>
    private static readonly string[] Topics = { "sad", "tired", "love", "food", "fish", "mine", "animal", "farm", "weather", "question", "happy" };

    private readonly ITranslationHelper Translation;
    private readonly IPelicanPhoneApi Phone;

    public CommentWriter(ITranslationHelper translation, IPelicanPhoneApi phone)
    {
        this.Translation = translation;
        this.Phone = phone;
    }

    /// <summary>글에 주민의 이름이 나오는지. 다른 낱말의 가운데에 든 글자는 이름이 아니다.</summary>
    public static bool IsMentioned(NPC npc, string text)
    {
        return Regex.IsMatch(text, $@"(?<!\p{{L}}){Regex.Escape(npc.displayName)}(?![A-Za-z])");
    }

    /// <param name="text">플레이어가 쓴 글. 사진만 올렸으면 비어 있다.</param>
    /// <param name="isInPhoto">사진에 이 주민이 찍혔는지.</param>
    /// <param name="used">최근에 달린 답글. 다른 것이 있으면 쓰지 않는다.</param>
    public string Write(NPC npc, string text, string? photo, bool isInPhoto, HashSet<string> used)
    {
        string? topic = IsMentioned(npc, text) ? "me" : Topics.FirstOrDefault(topic => this.GetWords($"comment.words.{topic}").Any(text.Contains));
        bool isSerious = topic is "sad" or "tired";
        if (photo is not null && (text == "" || isInPhoto || (!isSerious && Game1.random.Next(100) < PhotoReactionChance)))
            return this.Phone.GetPhotoReaction(npc.Name, photo);

        List<string> own = this.GetLines($"comment.{npc.Name}");
        List<string> onTopic = topic is null || this.HasTone(npc, "own") ? new() : this.GetLines($"comment.{this.GetTone(npc, own.Count > 0)}.{topic}");
        List<string> lines = onTopic.Count > 0 && (isSerious || own.Count == 0 || Game1.random.Next(100) < TopicChance) ? onTopic : own;
        if (lines.Count == 0)
            lines = this.GetLines("comment.any");

        return Pick(lines, used);
    }

    /// <summary>제 글에 달린 플레이어의 답글에 답하는 말. 전용 답글만 쓰는 주민은 <c>comment.주민.answer.번호</c>, 나머지는 말투에 맞는 <c>comment.말투.answer.번호</c>를 쓴다.</summary>
    public string WriteAnswer(NPC npc, string text, HashSet<string> used)
    {
        string kind = text.Contains('?') ? "answer-question" : "answer";
        List<string> lines = this.GetLines($"comment.{npc.Name}.answer");
        if (lines.Count == 0)
            lines = this.GetLines($"comment.{this.GetTone(npc, this.GetLines($"comment.{npc.Name}").Count > 0)}.{kind}");
        if (lines.Count == 0)
            lines = this.GetLines("comment.any.answer");
        return Pick(lines, used);
    }

    /// <summary>배우자가 올린 집안일에 다는 축하. 말투에 맞는 <c>comment.말투.family.번호</c>를 쓰고, 전용 답글만 쓰는 주민은 달지 않는다.</summary>
    public string? WriteToFamily(NPC npc, HashSet<string> used)
    {
        if (this.HasTone(npc, "own"))
            return null;
        List<string> lines = this.GetLines($"comment.{this.GetTone(npc, this.GetLines($"comment.{npc.Name}").Count > 0)}.family");
        if (lines.Count == 0)
            lines = this.GetLines("comment.any.family");
        return lines.Count == 0 ? null : Pick(lines, used);
    }

    private static string Pick(List<string> lines, HashSet<string> used)
    {
        List<string> fresh = lines.Where(line => !used.Contains(line)).ToList();
        if (fresh.Count > 0)
            lines = fresh;
        return lines[Game1.random.Next(lines.Count)];
    }

    /// <summary>주민의 말투. 모르는 모드의 주민은 존댓말을 쓴다.</summary>
    private string GetTone(NPC npc, bool isKnown)
    {
        return this.HasTone(npc, "old") ? "old" : !isKnown || this.HasTone(npc, "polite") ? "polite" : "casual";
    }

    private bool HasTone(NPC npc, string tone)
    {
        return this.GetWords($"comment.tones.{tone}").Contains(npc.Name);
    }

    private string[] GetWords(string key)
    {
        Translation words = this.Translation.Get(key);
        return words.HasValue() ? words.ToString().Split(',') : Array.Empty<string>();
    }

    private List<string> GetLines(string prefix)
    {
        var lines = new List<string>();
        while (this.Translation.Get($"{prefix}.{lines.Count + 1}") is var line && line.HasValue())
            lines.Add(line);
        return lines;
    }
}
