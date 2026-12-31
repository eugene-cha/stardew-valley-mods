using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;

namespace EugeneCha.PelicanPhoneNews.Framework;

/// <summary>소식 앱의 화면을 채운다.</summary>
internal sealed class NewsPages
{
    private static readonly Rectangle FullHeart = new(211, 428, 7, 6);
    private static readonly Rectangle EmptyHeart = new(218, 428, 7, 6);

    private readonly ITranslationHelper Translation;
    private readonly IPelicanPhoneApi Phone;
    private readonly VillageNews News;

    public NewsPages(ITranslationHelper translation, IPelicanPhoneApi phone, VillageNews news)
    {
        this.Translation = translation;
        this.Phone = phone;
        this.News = news;
    }

    /// <summary>올라온 글을 최근 것부터 보여준다.</summary>
    public void BuildFeed(IPhoneScreen screen)
    {
        this.News.MarkSeen();

        List<NewsPost> posts = this.News.GetPosts();
        foreach (NewsPost post in posts)
            this.AddPost(screen, post, () => this.OpenPost(screen, post));
        if (posts.Count == 0)
            screen.AddRow(this.Translation.Get("news.none"));
    }

    /// <summary>글 하나와 답글을 연다.</summary>
    public void OpenPost(IPhoneScreen screen, NewsPost post)
    {
        screen.Open(this.Translation.Get("app.news"), page => this.BuildPost(page, post));
    }

    public static string GetDisplayName(string npcName)
    {
        return Game1.getCharacterFromName(npcName)?.displayName ?? npcName;
    }

    private void BuildPost(IPhoneScreen screen, NewsPost post)
    {
        this.AddPost(screen, post, null);

        screen.AddHeader(this.Translation.Get("news.comments"));
        List<NewsComment> comments = VillageNews.GetComments(post);
        foreach (NewsComment comment in comments)
            screen.AddRow(comment.Text, $"{GetDisplayName(comment.NpcName)}, {this.Phone.FormatTime(comment.Time)}", npcName: comment.NpcName, isSmall: true);
        if (comments.Count == 0)
            screen.AddRow(this.Translation.Get("news.no-comments"));
    }

    private void AddPost(IPhoneScreen screen, NewsPost post, Action? onClick)
    {
        bool isMine = post.NpcName == "";
        screen.AddHeader(
            isMine ? Game1.player.Name : GetDisplayName(post.NpcName),
            $"{this.Phone.FormatDate(post.Day)}, {this.Phone.FormatTime(post.Time)}",
            npcName: isMine ? null : post.NpcName,
            onClick: onClick);
        if (post.Photo is not null)
            screen.AddPhoto(post.Photo, onClick);
        screen.AddRow(post.Text, onClick: onClick, isSmall: true);

        if (!isMine)
        {
            screen.AddSmallButton(this.Translation.Get("news.like"), post.Liked ? FullHeart : EmptyHeart, post.Liked ? null : () =>
            {
                this.News.Like(post);
                screen.Refresh();
            }, isActive: post.Liked);
        }
        screen.AddSmallButton(this.Translation.Get("news.count", new { count = VillageNews.GetComments(post).Count }), onClick: onClick);
        if (!isMine && post.Photo is not null)
            screen.AddSaveButton(post.Photo, post.Text, post.Day, post.Time);
    }
}
