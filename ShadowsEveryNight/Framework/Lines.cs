using StardewModdingAPI;
using StardewValley;

namespace EugeneCha.ShadowsEveryNight.Framework;

/// <summary>번역 파일에서 그림자의 말을 고른다. 키는 <c>종류.상황.번호</c>이고, 그림자가 여자일 때 다르게 쓸 글은 뒤에 <c>.her</c>가 붙는다.</summary>
internal sealed class Lines
{
    /// <summary>종류마다 다시 쓰지 않고 기억할 말의 수.</summary>
    private const int MaxRecent = 40;

    /// <summary>지금 상황에 맞는 말을 고를 확률. 나머지는 언제나 할 수 있는 말이다.</summary>
    private const int SituationChance = 60;

    private const string HerSuffix = ".her";

    private readonly ITranslationHelper Translation;
    private readonly Memory Memory;
    private readonly Disguise Disguise;

    public Lines(ITranslationHelper translation, Memory memory, Disguise disguise)
    {
        this.Translation = translation;
        this.Memory = memory;
        this.Disguise = disguise;
    }

    public string Get(string key)
    {
        if (!this.Disguise.IsHer)
            return this.Translation.Get(key);
        Translation her = this.Translation.Get(key + HerSuffix);
        return her.HasValue() ? her : Disguise.Rewrite(this.Translation.Get(key));
    }

    /// <summary>최근에 하지 않은 말을 하나 고른다.</summary>
    /// <param name="type">말의 종류 (<c>talk</c>, <c>bubble</c>, <c>letter</c>).</param>
    /// <param name="situations">지금 맞는 상황들.</param>
    /// <returns>키와 글. 이 언어로 쓴 글이 없으면 <c>null</c>.</returns>
    public (string Key, string Text)? Pick(string type, params string[] situations)
    {
        var fitting = this.GetFresh(situations.Select(situation => $"{type}.{situation}."));
        var always = this.GetFresh(new[] { $"{type}.any." });
        if (fitting.Count == 0 && always.Count == 0)
            return this.PickAndRemember(this.GetOldest(situations.Append("any").Select(situation => $"{type}.{situation}.")));
        return this.PickAndRemember(fitting.Count > 0 && (always.Count == 0 || Game1.random.Next(100) < SituationChance) ? fitting : always);
    }

    /// <summary>키가 이렇게 시작하고 끝나는 글에서만 고른다. 오래전에 쓴 것부터 쓴다.</summary>
    public (string Key, string Text)? PickFrom(string prefix, string suffix = "")
    {
        return this.PickLeastRecent(this.GetLines(new[] { prefix }).Where(line => line.Key.EndsWith(suffix)).ToList());
    }

    /// <summary>키가 이 가운데 하나로 시작하고 지금 쓸 수 있는 글에서만 고른다.</summary>
    public (string Key, string Text)? PickFrom(string[] prefixes, Func<string, bool> canUse)
    {
        return this.PickLeastRecent(this.GetLines(prefixes).Where(line => canUse(line.Text)).ToList());
    }

    /// <summary>한 주민의 글에서만 고른다. 키는 <c>종류.주민.상황.번호</c>이다.</summary>
    public (string Key, string Text)? PickFrom(string type, string npcName, string[] situations)
    {
        return this.PickLeastRecent(this.GetLines(situations.Select(situation => $"{type}.{npcName}.{situation}.")));
    }

    private (string Key, string Text)? PickLeastRecent(List<(string Key, string Text)> lines)
    {
        List<string> recent = this.Memory.Get().RecentLines;
        List<(string Key, string Text)> fresh = lines.Where(line => !recent.Contains(line.Key)).ToList();
        return this.PickAndRemember(fresh.Count > 0 ? fresh : lines.OrderBy(line => recent.IndexOf(line.Key)).Take(1).ToList());
    }

    private (string Key, string Text)? PickAndRemember(List<(string Key, string Text)> lines)
    {
        if (lines.Count == 0)
            return null;

        var line = lines[Game1.random.Next(lines.Count)];
        List<string> recent = this.Memory.Get().RecentLines;
        recent.Remove(line.Key);
        recent.Add(line.Key);
        string type = line.Key[..(line.Key.IndexOf('.') + 1)];
        List<string> sameType = recent.Where(key => key.StartsWith(type)).ToList();
        if (sameType.Count > MaxRecent)
            recent.Remove(sameType[0]);
        this.Memory.Save();
        return line;
    }

    private List<(string Key, string Text)> GetLines(IEnumerable<string> prefixes)
    {
        return this.Translation.GetTranslations()
            .Where(line => !line.Key.EndsWith(HerSuffix) && prefixes.Any(prefix => line.Key.StartsWith(prefix)))
            .Select(line => (line.Key, Text: this.Get(line.Key)))
            .ToList();
    }

    private List<(string Key, string Text)> GetFresh(IEnumerable<string> prefixes)
    {
        List<string> recent = this.Memory.Get().RecentLines;
        return this.GetLines(prefixes).Where(line => !recent.Contains(line.Key)).ToList();
    }

    /// <summary>모두 최근에 썼을 때, 가장 오래전에 쓴 절반.</summary>
    private List<(string Key, string Text)> GetOldest(IEnumerable<string> prefixes)
    {
        List<string> recent = this.Memory.Get().RecentLines;
        List<(string Key, string Text)> lines = this.GetLines(prefixes);
        return lines.OrderBy(line => recent.IndexOf(line.Key)).Take((lines.Count + 1) / 2).ToList();
    }
}
