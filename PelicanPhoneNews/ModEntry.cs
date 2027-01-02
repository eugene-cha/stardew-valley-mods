using EugeneCha.PelicanPhoneNews.Framework;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;

namespace EugeneCha.PelicanPhoneNews;

/// <summary>모드의 시작점.</summary>
internal sealed class ModEntry : Mod
{
    private IPelicanPhoneApi Phone = null!;
    private NewsLog Log = null!;
    private VillageNews News = null!;

    /// <summary>화면에 알린 친구의 글과 답글의 번호.</summary>
    private readonly PerScreen<HashSet<string>> Notified = new(() => new());

    public override void Entry(IModHelper helper)
    {
        helper.Events.GameLoop.GameLaunched += this.OnGameLaunched;
    }

    private void OnGameLaunched(object? sender, GameLaunchedEventArgs e)
    {
        ITranslationHelper translation = this.Helper.Translation;
        this.Phone = this.Helper.ModRegistry.GetApi<IPelicanPhoneApi>("EugeneCha.PelicanPhone")!;
        this.Log = new NewsLog(this.ModManifest.UniqueID, this.Monitor);
        this.News = new VillageNews(translation, this.Phone, this.Log);
        var pages = new NewsPages(translation, this.Phone, this.News);

        var heart = new Rectangle(211, 428, 7, 6);
        this.Phone.AddApp("news", () => translation.Get("app.news"), new Color(118, 116, 190), heart, this.News.CountNew, pages.BuildFeed);
        this.Phone.AddPhotoAction(() => translation.Get("photo.post"), photo => !this.News.IsPosted(photo), pages.WriteWithPhoto);
        this.Phone.KeepPhotos(() => this.Log.State.Posts.Concat(this.News.GetFriendPosts()).Select(post => post.Photo).OfType<string>());
        this.Phone.GiftReplyReceived += this.News.OnGiftReply;

        this.Helper.Events.GameLoop.SaveLoaded += (_, _) =>
        {
            this.Log.MoveOldNews();
            this.News.AddMissingIds();
            this.Notified.Value.Clear();
        };
        this.Helper.Events.GameLoop.DayStarted += (_, _) => this.News.PlanDay();
        this.Helper.Events.GameLoop.TimeChanged += this.OnTimeChanged;
    }

    /// <summary>방금 나에게 달린 답글과 친구가 올린 글을 알린다.</summary>
    private void OnTimeChanged(object? sender, TimeChangedEventArgs e)
    {
        string[] names = this.News.GetNewCommenters(e.OldTime).Select(NewsPages.GetDisplayName).ToArray();
        if (names.Length > 0)
            this.Phone.Notify(this.Helper.Translation.Get("hud.comment", new { names = string.Join(", ", names) }));

        this.News.FetchPhotos();
        var news = this.News.GetUnseenFriendItems().Where(item => this.Notified.Value.Add(item.Id)).ToList();
        foreach (bool isPost in new[] { true, false })
        {
            string[] friends = news.Where(item => item.IsPost == isPost).Select(item => item.FriendName).Distinct().ToArray();
            if (friends.Length > 0)
                this.Phone.Notify(this.Helper.Translation.Get(isPost ? "hud.friend-post" : "hud.friend-comment", new { names = string.Join(", ", friends) }));
        }
    }
}
