using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>시계와 앱이 있는 첫 화면. 화면 모양마다 배치가 다르다.</summary>
internal sealed class HomeScreen
{
    private const int Margin = 18;
    private const int Gap = 12;
    private const int Columns = 3;
    private const int IconSize = 48;

    // 맑은 하늘의 배치
    private const int CardMargin = 24;
    private const int CardPadding = 22;
    private const int AppSize = 76;
    private const int AppRowHeight = 124;
    private const int MinAppRowHeight = 116;
    private const int SummaryY = 178;
    private const int SummaryHeight = 132;
    private const int BarHeight = 39;

    // 픽셀 타일의 배치. 창이 낮으면 같은 비율로 줄인다.
    private const int ClockHeight = 184;
    private const int WideHeight = 156;
    private const int TileHeight = 150;
    private const int SettingsHeight = 58;

    private static readonly Color BadgeColor = new(201, 59, 53);

    private readonly ITranslationHelper Translation;
    private readonly ChatLog Chats;
    private readonly Extensions Extensions;
    private Rectangle Screen;

    /// <summary>맑은 하늘의 앱 상자와 요약 상자. 창이 낮아 자리가 없으면 요약은 비어 있다.</summary>
    private Rectangle AppCard;
    private Rectangle Summary;

    /// <summary>픽셀 타일의 생일 조각.</summary>
    private Rectangle BirthdayTile;

    // 그릴 때마다 구하지 않고 모아 두는 값
    private Dictionary<PhoneApp, int> Badges = new();
    private string Today = "";
    private string Tomorrow = "";
    private string TomorrowName = "";
    private Rectangle WeatherIcon;
    private (string Names, int Days)? Birthday;
    private string LastMessage = "";

    /// <summary>오늘 날씨의 게임 안 이름.</summary>
    public string Weather { get; private set; } = "";

    /// <summary>홈 화면을 연 시각. 구름과 긴 글은 이때부터 흐른다.</summary>
    public long OpenedAt { get; set; }

    /// <summary>맑은 하늘에서 한 줄에 놓은 앱의 수.</summary>
    private int CardColumns;

    /// <summary>홈 화면을 연 뒤 지난 시간(초).</summary>
    public double OpenTime => (Environment.TickCount64 - this.OpenedAt) / 1000.0;

    /// <summary>앱과 누르는 자리.</summary>
    public List<(PhoneApp App, Rectangle Bounds)> Apps { get; } = new();

    public HomeScreen(ITranslationHelper translation, ChatLog chats, Extensions extensions)
    {
        this.Translation = translation;
        this.Chats = chats;
        this.Extensions = extensions;
    }

    public string GetName(PhoneApp app)
    {
        return app.Extension is not null ? app.Extension.GetName() : this.Translation.Get($"app.{app.Id}");
    }

    /// <summary>화면에 보여줄 날씨, 생일, 메시지와 앱에 붙일 수를 다시 구한다.</summary>
    /// <param name="summarize">마지막 메시지를 한 줄로 바꾼다.</param>
    public void Refresh(Func<ChatMessage, string> summarize)
    {
        this.Badges = this.Extensions.Apps.ToDictionary(app => app, app => app.Extension!.GetBadge());
        this.Badges[PhoneApp.Messages] = this.Chats.CountUnread();

        (string today, string tomorrow) = DayPlanner.GetWeather();
        this.Today = this.Translation.Get($"home.today.{today}").Default(DayPlanner.GetWeatherName(this.Translation, today));
        this.Tomorrow = this.Translation.Get($"home.tomorrow.{tomorrow}").Default(DayPlanner.GetWeatherName(this.Translation, tomorrow));
        this.TomorrowName = DayPlanner.GetWeatherName(this.Translation, tomorrow);
        this.Weather = today;
        this.WeatherIcon = DayPlanner.GetWeatherIcon(today);
        this.Birthday = Friends.GetNextBirthday() is { } next ? (string.Join(", ", next.Npcs.Select(npc => npc.displayName)), next.Days) : null;

        (string npcName, List<ChatMessage> messages) = this.Chats.GetChats().FirstOrDefault();
        this.LastMessage = messages is null
            ? this.Translation.Get("messages.none")
            : $"{Game1.getCharacterFromName(npcName)?.displayName ?? npcName}: {summarize(messages[^1])}";
    }

    public PhoneApp? GetAppAt(int x, int y)
    {
        if (this.Summary.Contains(x, y))
            return PhoneApp.Today;
        if (this.BirthdayTile.Contains(x, y))
            return PhoneApp.Friends;
        return this.Apps.Find(entry => entry.Bounds.Contains(x, y)).App;
    }

    public void UpdateLayout(Rectangle screen)
    {
        this.Screen = screen;
        this.Apps.Clear();
        this.Summary = this.BirthdayTile = this.AppCard = default;
        if (PhoneTheme.Current.IsPixel)
            this.LayOutWidgets();
        else
            this.LayOutCards();
    }

    /// <param name="wallpaper">화면을 배경화면으로 채운다.</param>
    public void Draw(SpriteBatch b, Action<Rectangle> drawWallpaper)
    {
        drawWallpaper(this.Screen);
        if (PhoneTheme.Current.IsPixel)
            this.DrawWidgets(b);
        else
            this.DrawCards(b);
    }

    private void LayOutCards()
    {
        PhoneApp[] apps = new[] { PhoneApp.Tasks, PhoneApp.Today, PhoneApp.Friends, PhoneApp.Messages, PhoneApp.Camera, PhoneApp.Album }
            .Concat(this.Extensions.Apps)
            .Append(PhoneApp.Settings)
            .ToArray();
        // 네 줄이 되면 날씨와 생일을 보여줄 자리가 없어서, 앱이 많으면 한 줄에 네 개씩 놓는다
        this.CardColumns = apps.Length > Columns * 3 ? 4 : Columns;
        int rowCount = (apps.Length + this.CardColumns - 1) / this.CardColumns;
        int rowHeight = Math.Clamp((this.Screen.Height - 100 - BarHeight - CardPadding) / rowCount, MinAppRowHeight, AppRowHeight);
        int cardHeight = rowCount * rowHeight + CardPadding + 4;
        this.AppCard = new Rectangle(this.Screen.X + CardMargin, this.Screen.Bottom - BarHeight - cardHeight, this.Screen.Width - CardMargin * 2, cardHeight);

        var summary = new Rectangle(this.AppCard.X, this.Screen.Y + SummaryY, this.AppCard.Width, SummaryHeight);
        if (summary.Bottom + Gap <= this.AppCard.Y)
            this.Summary = summary;

        int columnWidth = (this.AppCard.Width - Margin * 2) / this.CardColumns;
        for (int i = 0; i < apps.Length; i++)
        {
            int x = this.AppCard.X + Margin + columnWidth * (i % this.CardColumns) + (columnWidth - AppSize) / 2;
            int y = this.AppCard.Y + CardPadding + rowHeight * (i / this.CardColumns);
            this.Apps.Add((apps[i], new Rectangle(x, y, AppSize, AppSize)));
        }
    }

    private void LayOutWidgets()
    {
        PhoneApp[] small = new[] { PhoneApp.Tasks, PhoneApp.Friends }
            .Concat(this.Extensions.Apps.AsEnumerable().Reverse())
            .Append(PhoneApp.Camera)
            .Append(PhoneApp.Album)
            .ToArray();
        int smallRows = (small.Length + Columns - 1) / Columns;
        int width = this.Screen.Width - Margin * 2;
        int available = this.Screen.Height - Margin * 2 - 4 - Gap * (smallRows + 2);
        float scale = Math.Min(1f, available / (float)(ClockHeight + WideHeight + TileHeight * smallRows + SettingsHeight));
        int x = this.Screen.X + Margin;
        int y = this.Screen.Y + Margin + 4;

        int height = (int)(ClockHeight * scale);
        this.Apps.Add((PhoneApp.Today, new Rectangle(x, y, width, height)));
        y += height + Gap;

        height = (int)(WideHeight * scale);
        int narrow = (width - Gap * (Columns - 1)) / Columns;
        this.BirthdayTile = new Rectangle(x, y, narrow, height);
        this.Apps.Add((PhoneApp.Messages, new Rectangle(x + narrow + Gap, y, width - narrow - Gap, height)));
        y += height + Gap;

        height = (int)(TileHeight * scale);
        for (int row = 0, first = 0; row < smallRows; row++)
        {
            // 셋으로 나누어떨어지지 않으면 줄마다 고르게 나눠 폭을 채운다
            int count = (small.Length - first + smallRows - row - 1) / (smallRows - row);
            int tileWidth = (width - Gap * (count - 1)) / count;
            for (int i = 0; i < count; i++)
                this.Apps.Add((small[first + i], new Rectangle(x + (tileWidth + Gap) * i, y, tileWidth, height)));
            first += count;
            y += height + Gap;
        }

        height = (int)(SettingsHeight * scale);
        this.Apps.Add((PhoneApp.Settings, new Rectangle(x, this.Screen.Bottom - Margin - height, width, height)));
    }

    private void DrawCards(SpriteBatch b)
    {
        PhoneTheme theme = PhoneTheme.Current;
        int left = this.AppCard.X + 8;
        int textWidth = this.AppCard.Width - 16;
        bool isTall = this.AppCard.Y - this.Screen.Y >= 170;
        PhoneDraw.Text(b, Game1.getTimeOfDayString(Game1.timeOfDay), left, this.Screen.Y + (isTall ? 82 : 42), Color.White, scale: (isTall ? 3.3f : 2.1f) / PhoneDraw.TextScale, maxWidth: textWidth, shadow: true);
        PhoneDraw.Text(b, Utility.getDateString(), left, this.Screen.Y + (isTall ? 140 : 82), Color.White, scale: 1.05f, maxWidth: textWidth, shadow: true);

        if (this.Summary.Height > 0)
        {
            PhoneDraw.Panel(b, this.Summary, this.IsHovered(this.Summary) ? theme.Quiet : Color.White, 24);
            int iconX = this.Summary.X + 44;
            int textX = this.Summary.X + 82;
            int maxWidth = this.Summary.Right - 12 - textX;
            PhoneDraw.Sprite(b, Game1.mouseCursors, this.WeatherIcon, new Point(iconX, this.Summary.Y + 32), 48);
            PhoneDraw.Marquee(b, this.Translation.Get("home.weather", new { today = this.Today, tomorrow = this.Tomorrow }), textX, maxWidth, this.Summary.Y + 32, theme.Text, this.OpenTime);
            PhoneDraw.Fill(b, new Rectangle(this.Summary.X + 20, this.Summary.Y + 60, this.Summary.Width - 40, 2), theme.Quiet);
            PhoneDraw.Sprite(b, Game1.mouseCursors, PhonePages.GiftIcon, new Point(iconX, this.Summary.Y + 95), 42);
            PhoneDraw.Marquee(b, this.GetBirthdayText(), textX, maxWidth, this.Summary.Y + 95, theme.Text, this.OpenTime);
        }

        PhoneDraw.Panel(b, this.AppCard, Color.White * 0.94f, 30);
        foreach ((PhoneApp app, Rectangle bounds) in this.Apps)
        {
            PhoneDraw.Panel(b, bounds, this.GetTileColor(app, bounds), 22);
            app.DrawIcon(b, bounds.Center, IconSize);
            PhoneDraw.CenteredText(b, this.GetName(app), bounds.Center.X, bounds.Bottom + 19, theme.Text, scale: 0.96f, maxWidth: this.AppCard.Width / this.CardColumns - 8);
            this.DrawBadge(b, app, bounds.Right - 7, bounds.Y + 7);
        }
        PhoneDraw.Panel(b, new Rectangle(this.Screen.Center.X - 60, this.Screen.Bottom - 25, 120, 5), Color.White, 3);
    }

    private void DrawWidgets(SpriteBatch b)
    {
        foreach ((PhoneApp app, Rectangle bounds) in this.Apps)
        {
            PhoneDraw.Panel(b, bounds, this.GetTileColor(app, bounds), 20);
            if (app == PhoneApp.Today)
                this.DrawClockTile(b, bounds, this.GetTileColor(app, bounds));
            else if (app == PhoneApp.Messages)
                this.DrawMessageTile(b, bounds);
            else if (app == PhoneApp.Settings)
            {
                int textWidth = (int)PhoneDraw.GetTextWidth(this.GetName(app));
                int x = bounds.Center.X - (textWidth + 44) / 2;
                app.DrawIcon(b, new Point(x + 16, bounds.Center.Y), 32);
                PhoneDraw.Text(b, this.GetName(app), x + 44, bounds.Center.Y, PhoneTheme.Current.Text);
            }
            else
            {
                int labelY = bounds.Bottom - (bounds.Height >= 120 ? 30 : 20);
                app.DrawIcon(b, new Point(bounds.Center.X, (bounds.Y + labelY - 10) / 2), IconSize);
                PhoneDraw.CenteredText(b, this.GetName(app), bounds.Center.X, labelY, PhoneTheme.Current.Text, maxWidth: bounds.Width - Gap);
                this.DrawBadge(b, app, bounds.Right - 26, bounds.Y + 26);
            }
        }
        this.DrawBirthdayTile(b, this.BirthdayTile);
    }

    private void DrawClockTile(SpriteBatch b, Rectangle tile, Color color)
    {
        PhoneTheme theme = PhoneTheme.Current;
        if (WeatherEffect.IsEnabled)
            WeatherEffect.Draw(b, new Rectangle(tile.X + 8, tile.Y + 8, tile.Width - 16, tile.Height - 16), this.Weather, Environment.TickCount64 / 1000.0, isOnTile: true);

        const int weatherWidth = 140;
        int left = tile.X + 20;
        int width = tile.Width - weatherWidth - 48;
        PhoneDraw.Text(b, Game1.getTimeOfDayString(Game1.timeOfDay), left, tile.Y + tile.Height * 2 / 5, theme.Text, scale: (tile.Height >= 150 ? 2.8f : 1.9f) / PhoneDraw.TextScale, maxWidth: width, isBold: true);

        // 비와 눈이 작은 글자의 획처럼 보이지 않게 글자 뒤를 비운다
        string date = Utility.getDateString();
        int centerX = tile.Right - 16 - weatherWidth / 2;
        int lineHeight = PhoneDraw.GetLineHeight();
        int lineY = tile.Bottom - tile.Height / 5 - lineHeight / 2;
        PhoneDraw.Fill(b, new Rectangle(left - 4, lineY, Math.Min((int)PhoneDraw.GetTextWidth(date), width) + 8, lineHeight), color);
        PhoneDraw.Fill(b, new Rectangle(centerX - weatherWidth / 2 - 4, lineY, weatherWidth + 8, lineHeight), color);
        PhoneDraw.Text(b, date, left, tile.Bottom - tile.Height / 5, theme.Text, maxWidth: width);

        PhoneDraw.Sprite(b, Game1.mouseCursors, this.WeatherIcon, new Point(centerX, tile.Y + tile.Height * 2 / 5), tile.Height >= 150 ? 96 : 72);
        PhoneDraw.Marquee(b, this.Translation.Get("home.tomorrow", new { weather = this.TomorrowName }), centerX - weatherWidth / 2, weatherWidth, tile.Bottom - tile.Height / 5, theme.Text, this.OpenTime, isCentered: true);
    }

    private void DrawBirthdayTile(SpriteBatch b, Rectangle tile)
    {
        PhoneTheme theme = PhoneTheme.Current;
        PhoneDraw.Panel(b, tile, this.IsHovered(tile) ? Color.White : theme.BirthdayColor, 20);
        int lineHeight = PhoneDraw.GetLineHeight();
        int left = tile.X + 14;
        int width = tile.Width - 28;
        int bottomY = tile.Bottom - 10 - lineHeight / 2;
        if (tile.Height >= lineHeight * 2 + 56)
            PhoneDraw.Sprite(b, Game1.mouseCursors, PhonePages.GiftIcon, new Point(left + 21, tile.Y + 34), 42);
        (string name, string text) = this.Birthday is { } birthday
            ? (birthday.Names, birthday.Days == 0 ? this.Translation.Get("home.birthday.today").ToString() : this.Translation.Get("home.birthday.soon", new { days = birthday.Days }).ToString())
            : (this.Translation.Get("home.birthday.week").ToString(), this.Translation.Get("home.birthday.none").ToString());
        PhoneDraw.Marquee(b, name, left, width - 2, bottomY - lineHeight, theme.Text, this.OpenTime, isBold: true);
        PhoneDraw.Marquee(b, text, left, width, bottomY, theme.Text, this.OpenTime);
    }

    private void DrawMessageTile(SpriteBatch b, Rectangle tile)
    {
        PhoneTheme theme = PhoneTheme.Current;
        int lineHeight = PhoneDraw.GetLineHeight();
        int left = tile.X + 16;
        int titleY = tile.Y + 12 + Math.Max(lineHeight, 32) / 2;
        PhoneApp.Messages.DrawIcon(b, new Point(left + 22, titleY + 2), 44);
        int unread = this.Badges.GetValueOrDefault(PhoneApp.Messages);
        PhoneDraw.Text(b, unread > 0 ? $"{this.GetName(PhoneApp.Messages)} {unread}" : this.GetName(PhoneApp.Messages), left + 58, titleY, theme.Text, maxWidth: tile.Width - 90, isBold: true);

        // 남은 자리에 들어가는 만큼만 보여준다
        int top = titleY + Math.Max(lineHeight, 32) / 2 + 6;
        int count = Math.Max(1, (tile.Bottom - 6 - top) / lineHeight);
        string[] lines = PhoneDraw.Wrap(this.LastMessage.Replace('\n', ' '), tile.Width - 32);
        if (lines.Length > count)
            lines[count - 1] = PhoneDraw.Shorten(string.Join(' ', lines.Skip(count - 1)), tile.Width - 32);
        for (int i = 0; i < Math.Min(count, lines.Length); i++)
            PhoneDraw.Text(b, lines[i], left, top + lineHeight * i + lineHeight / 2, theme.Text);
    }

    private void DrawBadge(SpriteBatch b, PhoneApp app, int centerX, int centerY)
    {
        if (!this.Badges.TryGetValue(app, out int count) || count <= 0)
            return;
        PhoneDraw.Panel(b, new Rectangle(centerX - 15, centerY - 15, 30, 30), BadgeColor, PhoneTheme.Current.IsPixel ? 12 : 15);
        PhoneDraw.CenteredText(b, count > 9 ? "9+" : count.ToString(), centerX, centerY, Color.White, scale: 1f / PhoneDraw.TextScale, maxWidth: 24);
    }

    private string GetBirthdayText()
    {
        if (this.Birthday is not { } birthday)
            return this.Translation.Get("friends.no-birthdays");
        return this.Translation.Get(birthday.Days == 0 ? "home.birthday-today" : "home.birthday-soon", new { npc = birthday.Names, days = birthday.Days });
    }

    private Color GetTileColor(PhoneApp app, Rectangle bounds)
    {
        Color color = PhoneTheme.Current.GetAppColor(app);
        return this.IsHovered(bounds) ? Color.Lerp(color, Color.White, 0.5f) : color;
    }

    private bool IsHovered(Rectangle area)
    {
        return area.Contains(Game1.getMouseX(), Game1.getMouseY());
    }
}
