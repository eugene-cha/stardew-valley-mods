using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewValley;

namespace EugeneCha.PelicanPhoneNews.Framework;

/// <summary>소식 앱의 화면을 채운다.</summary>
internal sealed class NewsPages
{
    private static readonly Rectangle FullHeart = new(211, 428, 7, 6);
    private static readonly Rectangle EmptyHeart = new(218, 428, 7, 6);

    /// <summary>내 글의 가장 긴 길이.</summary>
    private const int MaxLength = 100;

    private readonly ITranslationHelper Translation;
    private readonly IPelicanPhoneApi Phone;
    private readonly VillageNews News;

    /// <summary>쓰고 있는 글. 올리기 전에 화면을 나가도 남아 있다.</summary>
    private sealed class Draft
    {
        public string Text = "";
        public string? Photo;

        /// <summary>사진만 올릴 때 글 대신 쓸, 찍은 장소.</summary>
        public string Place = "";
    }

    private readonly PerScreen<Draft> Writing = new(() => new());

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

        screen.AddButton(this.Translation.Get("write.open"), () => this.OpenWriting(screen));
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

    /// <summary>카메라로 찍은 사진을 붙여 글을 쓴다.</summary>
    /// <param name="place">찍은 장소.</param>
    public void WriteWithPhoto(IPhoneScreen screen, string photo, string place)
    {
        this.Writing.Value.Photo = photo;
        this.Writing.Value.Place = place;
        this.OpenWriting(screen);
    }

    private void OpenWriting(IPhoneScreen screen)
    {
        screen.Open(this.Translation.Get("write.title"), this.BuildWriting);
    }

    private void BuildWriting(IPhoneScreen screen)
    {
        Draft draft = this.Writing.Value;
        screen.AddTextInput(draft.Text, this.Translation.Get("write.hint"), MaxLength, text => draft.Text = text);
        if (draft.Photo is not null)
        {
            screen.AddPhoto(draft.Photo);
            screen.AddSmallButton(this.Translation.Get("write.remove-photo"), onClick: () =>
            {
                draft.Photo = null;
                screen.Refresh();
            });
        }
        else if (this.Phone.GetMyPhotos().Length > 0)
            screen.AddSmallButton(this.Translation.Get("write.add-photo"), onClick: () => screen.Open(this.Translation.Get("write.choose-photo"), this.BuildPhotoChoices));

        // 쓴 것이 없으면 올릴 수 없다
        if (draft.Photo is null && string.IsNullOrWhiteSpace(draft.Text))
            return;
        screen.AddButton(this.Translation.Get("write.post"), () =>
        {
            this.News.PostMine(draft.Text.Trim(), draft.Photo, draft.Place);
            this.Writing.Value = new Draft();
            Game1.playSound("coin");
            screen.OpenApp("news");
        });
    }

    /// <summary>글에 붙일 사진을 고르면 쓰던 글로 돌아간다.</summary>
    private void BuildPhotoChoices(IPhoneScreen screen)
    {
        foreach (string photo in this.Phone.GetMyPhotos())
        {
            screen.AddPhotoChoice(photo, () =>
            {
                this.Writing.Value.Photo = photo;
                this.Writing.Value.Place = "";
                screen.GoBack();
            });
        }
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
        if (post.Text != "")
            screen.AddRow(post.Text, onClick: onClick, isSmall: true);

        if (!isMine)
        {
            screen.AddSmallButton(this.Translation.Get("news.like"), post.Liked ? FullHeart : EmptyHeart, () =>
            {
                this.News.ToggleLike(post);
                screen.Refresh();
            }, isActive: post.Liked);
        }
        screen.AddSmallButton(this.Translation.Get("news.count", new { count = VillageNews.GetComments(post).Count }), onClick: onClick);
        if (!isMine && post.Photo is not null)
            screen.AddSaveButton(post.Photo, post.Text, post.Day, post.Time);
    }
}
