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

    /// <summary>쓰고 있는 답글과, 답글을 달 글.</summary>
    private readonly PerScreen<(NewsPost? Post, string Text)> Commenting = new();

    /// <summary>지우기 화면이 뜬 직후에는 눌리지 않는 시간 (밀리초). 더블클릭으로 바로 지우지 않게 한다.</summary>
    private const int ConfirmDelay = 500;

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
        this.News.FetchPhotos();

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

    private void BuildPost(IPhoneScreen screen, NewsPost opened)
    {
        if (this.News.Refresh(opened) is not { } post)
        {
            screen.AddRow(this.Translation.Get("news.removed"));
            return;
        }
        this.AddPost(screen, post, null);
        // 광고주는 답하지 않고, 예전 버전을 쓰는 친구의 글에는 번호가 없어 답글을 달 수 없다
        if (!post.IsAd && (post.Friend is null || post.Id != ""))
            screen.AddSmallButton(this.Translation.Get("comment.open"), onClick: () => this.OpenCommenting(screen, post));
        if (post.IsMine)
            screen.AddSmallButton(this.Translation.Get("news.delete"), onClick: () => this.OpenDeleting(screen, "news.delete-question", "news.deleted-too", () =>
            {
                this.News.Remove(post);
                screen.OpenApp("news");
            }));

        screen.AddHeader(this.Translation.Get("news.comments"));
        List<NewsComment> comments = this.News.GetComments(post);
        foreach (NewsComment comment in comments)
        {
            bool isMine = comment.Writer?.Id == Game1.player.UniqueMultiplayerID;
            screen.AddRow(
                comment.Text,
                $"{comment.Writer?.Name ?? GetDisplayName(comment.NpcName)}, {this.GetTime(post, comment)}",
                isMine ? this.Translation.Get("news.delete").ToString() : null,
                comment.Writer is null ? comment.NpcName : null,
                onClick: !isMine ? null : () => this.OpenDeleting(screen, "comment.delete-question", null, () =>
                {
                    this.News.RemoveComment(post, comment);
                    screen.GoBack();
                }),
                isSmall: true);
        }
        if (comments.Count == 0)
            screen.AddRow(this.Translation.Get("news.no-comments"));
    }

    /// <summary>답글을 단 시각. 글과 다른 날에 달았으면 날짜도 쓴다.</summary>
    private string GetTime(NewsPost post, NewsComment comment)
    {
        string time = this.Phone.FormatTime(comment.Time);
        return comment.Day == post.Day ? time : $"{this.Phone.FormatDate(comment.Day)}, {time}";
    }

    private void OpenCommenting(IPhoneScreen screen, NewsPost post)
    {
        if (this.Commenting.Value.Post != post)
            this.Commenting.Value = (post, "");
        screen.Open(this.Translation.Get("comment.open"), page =>
        {
            string text = this.Commenting.Value.Text;
            page.AddTextInput(text, this.Translation.Get("comment.hint", new { name = this.GetWriterName(post) }), MaxLength, newText => this.Commenting.Value = (post, newText));
            if (string.IsNullOrWhiteSpace(text))
                return;
            page.AddButton(this.Translation.Get("write.post"), () =>
            {
                this.Commenting.Value = default;
                this.News.AddComment(post, text.Trim());
                Game1.playSound("coin");
                page.GoBack();
            });
        });
    }

    /// <summary>되돌릴 수 없으니 지우기 전에 한 번 더 묻는다.</summary>
    /// <param name="noteKey">질문 아래에 덧붙일 말.</param>
    private void OpenDeleting(IPhoneScreen screen, string questionKey, string? noteKey, Action onDeleted)
    {
        long shownAt = Environment.TickCount64;
        screen.Open(this.Translation.Get("news.delete"), page =>
        {
            page.AddRow(this.Translation.Get(questionKey), noteKey is null ? null : this.Translation.Get(noteKey).ToString());
            page.AddButton(this.Translation.Get("news.delete"), () =>
            {
                if (Environment.TickCount64 - shownAt < ConfirmDelay)
                    return;
                Game1.playSound("trashcan");
                onDeleted();
            });
            page.AddSmallButton(this.Translation.Get("news.keep"), onClick: page.GoBack);
        });
    }

    private string GetWriterName(NewsPost post)
    {
        if (post.IsAd)
            return this.Translation.Get($"{post.NpcName}.name");
        return post.Friend?.Name ?? (post.IsMine ? Game1.player.Name : GetDisplayName(post.NpcName));
    }

    /// <param name="onClick">글을 여는 일. 이미 연 화면이면 <c>null</c>이고, 답글 수를 보여주지 않는다.</param>
    private void AddPost(IPhoneScreen screen, NewsPost post, Action? onClick)
    {
        bool isVillager = post.NpcName != "" && !post.IsAd;
        screen.AddHeader(
            this.GetWriterName(post),
            $"{this.Phone.FormatDate(post.Day)}, {this.Phone.FormatTime(post.Time)}",
            post.Friend is not null ? this.Translation.Get("news.friend").ToString() : post.IsAd ? this.Translation.Get("news.ad").ToString() : null,
            npcName: isVillager ? post.NpcName : null,
            onClick: onClick);
        if (post.Photo is not null)
            screen.AddPhoto(post.Photo, onClick);
        if (post.Text != "")
            screen.AddRow(post.Text, onClick: onClick, isSmall: true);

        if (isVillager)
        {
            screen.AddSmallButton(this.Translation.Get("news.like"), post.Liked ? FullHeart : EmptyHeart, () =>
            {
                this.News.ToggleLike(post);
                screen.Refresh();
            }, isActive: post.Liked);
        }
        if (onClick is not null)
            screen.AddSmallButton(this.Translation.Get("news.count", new { count = this.News.GetComments(post).Count }), onClick: onClick);
        if (isVillager && post.Photo is not null)
            screen.AddSaveButton(post.Photo, post.Text, post.Day, post.Time);
    }
}
