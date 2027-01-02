using System.Text.RegularExpressions;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;
using StardewValley.TokenizableStrings;

namespace EugeneCha.PelicanPhoneNews.Framework;

/// <summary>가끔 올라오는 광고. 글은 <c>ad.광고주.번호</c>, 주민의 답글은 <c>ad.광고주.번호.주민</c>에 있다.</summary>
internal sealed class Ads
{
    /// <summary>하루에 광고가 올라올 확률과, 다음 광고까지 쉬는 날.</summary>
    private const int Chance = 35;
    private const int RestDays = 2;

    private readonly ITranslationHelper Translation;
    private readonly IPelicanPhoneApi Phone;

    public Ads(ITranslationHelper translation, IPelicanPhoneApi phone)
    {
        this.Translation = translation;
        this.Phone = phone;
    }

    /// <summary>오늘 올라올 광고. 대개는 없다.</summary>
    /// <param name="writers">답글을 달 수 있는, 만난 주민들.</param>
    public NewsPost? TryWrite(NewsState state, Random random, HashSet<string> writers, int time)
    {
        int today = Game1.Date.TotalDays;
        if (today - state.LastAdDay <= RestDays || random.Next(100) >= Chance)
            return null;

        List<Translation> ads = this.Translation.GetTranslations()
            .Where(ad => Regex.IsMatch(ad.Key, @"^ad\.[^.]+\.\d+$") && IsOpen(ad.Key.Split('.')[1]))
            .ToList();
        // 최근에 나오지 않은 광고주부터 고른다
        string? sponsor = ads.Select(ad => ad.Key.Split('.')[1]).Distinct()
            .Where(name => !state.RecentAds.TakeLast(3).Any(key => key.StartsWith($"ad.{name}.")))
            .OrderBy(_ => random.Next()).FirstOrDefault();
        List<Translation> candidates = ads.Where(ad => sponsor is not null && ad.Key.StartsWith($"ad.{sponsor}.")).ToList();
        if (candidates.Count == 0)
            return null;
        List<Translation> fresh = candidates.Where(ad => !state.RecentAds.Contains(ad.Key)).ToList();
        if (fresh.Count == 0)
        {
            // 다 본 광고주의 것은 처음부터 다시 쓴다
            state.RecentAds.RemoveAll(key => key.StartsWith($"ad.{sponsor}."));
            fresh = candidates;
        }

        Translation picked = fresh[random.Next(fresh.Count)];
        string[] text = picked.ToString().Split('|', StringSplitOptions.TrimEntries);
        string[] photo = text.Length > 1 ? text[1].Split(' ') : Array.Empty<string>();
        var post = new NewsPost
        {
            NpcName = $"{NewsPost.AdPrefix}{sponsor}",
            Text = text[0].Replace("{{movie}}", sponsor == "movie" ? TokenParser.ParseText(MovieTheater.GetMovieForDate(Game1.Date).Title) : ""),
            Photo = photo.Length == 0 ? null
                : photo[0].StartsWith('(') ? this.Phone.TakePhoto("", "item", time, photo[0], photo.ElementAtOrDefault(1))
                : this.Phone.TakePhoto("", "any", time, photo.ElementAtOrDefault(1), photo[0]),
            Day = today,
            Time = time
        };
        foreach (Translation comment in this.Translation.GetTranslations().Where(comment => comment.Key.StartsWith($"{picked.Key}.")))
        {
            string npcName = comment.Key.Split('.')[3];
            int commentTime = Utility.ModifyTime(time, random.Next(1, 13) * 10);
            if (writers.Contains(npcName))
                post.Comments.Add(new NewsComment { NpcName = npcName, Text = comment.ToString().Replace("@", Game1.player.Name), Day = today, Time = commentTime });
        }

        state.LastAdDay = today;
        state.RecentAds.Add(picked.Key);
        return post;
    }

    /// <summary>지금 영업하는 곳만 광고한다. 아직 모르는 장소를 미리 알려주지 않는다.</summary>
    private static bool IsOpen(string sponsor)
    {
        Farmer host = Game1.MasterPlayer;
        bool HasMail(string id) => host.mailReceived.Contains(id);
        bool isJojaOpen = HasMail("JojaMember") || !host.hasCompletedCommunityCenter();
        return sponsor switch
        {
            "joja" => isJojaOpen,
            "joja-online" => !isJojaOpen,
            "wizard" => Game1.player.friendshipData.ContainsKey("Wizard"),
            "casino" or "bus" => HasMail("ccVault") || HasMail("jojaVault"),
            "movie" => HasMail("ccMovieTheater") || HasMail("ccMovieTheaterJoja"),
            "resort" => HasMail("Island_Resort"),
            "ferry" => HasMail("willyBoatFixed"),
            "hatmouse" => Game1.player.mailReceived.Contains("hatter"),
            "qi" => Game1.player.hasClubCard,
            _ => true
        };
    }
}
