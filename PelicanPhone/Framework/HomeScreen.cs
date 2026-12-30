using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>시계와 앱이 있는 첫 화면. 화면 모양마다 배치가 다르다.</summary>
internal sealed class HomeScreen
{
    private const int Margin = 16;
    private const int Gap = 12;
    private const int Columns = 3;
    private const int IconSize = 48;

    // 맑은 카드의 배치
    private const int AppSize = 76;
    private const int AppRowHeight = 132;
    private const int MinAppRowHeight = 118;
    private const int SummaryHeight = 116;
    private const int BarHeight = 32;

    // 파스텔 위젯의 배치. 창이 낮으면 같은 비율로 줄인다.
    private const int ClockHeight = 190;
    private const int WideHeight = 162;
    private const int TileHeight = 160;
    private const int SettingsHeight = 60;

    private static readonly Color BadgeColor = new(201, 59, 53);

    private readonly ITranslationHelper Translation;
    private readonly ChatLog Chats;
    private readonly Extensions Extensions;
    private Rectangle Screen;

    /// <summary>맑은 카드의 앱 상자와 요약 상자. 창이 낮아 자리가 없으면 요약은 비어 있다.</summary>
    private Rectangle AppCard;
    private Rectangle Summary;

    /// <summary>파스텔 위젯의 생일 조각.</summary>
    private Rectangle BirthdayTile;

    // 그릴 때마다 구하지 않고 모아 두는 값
    private Dictionary<PhoneApp, int> Badges = new();
    private string Today = "";
    private string Tomorrow = "";
    private Rectangle WeatherIcon;
    private (NPC Npc, int Days)? Birthday;
    private string LastMessage = "";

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
        this.Today = DayPlanner.GetWeatherName(this.Translation, today);
        this.Tomorrow = DayPlanner.GetWeatherName(this.Translation, tomorrow);
        this.WeatherIcon = DayPlanner.GetWeatherIcon(today);
        this.Birthday = Friends.GetNextBirthday();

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
        int rowCount = (apps.Length + Columns - 1) / Columns;
        int rowHeight = Math.Clamp((this.Screen.Height - 120 - BarHeight) / rowCount, MinAppRowHeight, AppRowHeight);
        int cardHeight = rowCount * rowHeight + Margin;
        this.AppCard = new Rectangle(this.Screen.X + Margin, this.Screen.Bottom - BarHeight - cardHeight, this.Screen.Width - Margin * 2, cardHeight);

        var summary = new Rectangle(this.AppCard.X, this.Screen.Y + 168, this.AppCard.Width, SummaryHeight);
        if (summary.Bottom + Gap <= this.AppCard.Y)
            this.Summary = summary;

        int columnWidth = this.AppCard.Width / Columns;
        for (int i = 0; i < apps.Length; i++)
        {
            int x = this.AppCard.X + columnWidth * (i % Columns) + (columnWidth - AppSize) / 2;
            int y = this.AppCard.Y + Margin + rowHeight * (i / Columns);
            this.Apps.Add((apps[i], new Rectangle(x, y, AppSize, AppSize)));
        }
    }

    private void LayOutWidgets()
    {
        PhoneApp[] small = new[] { PhoneApp.Tasks, PhoneApp.Friends, PhoneApp.Camera, PhoneApp.Album }
            .Concat(this.Extensions.Apps)
            .ToArray();
        int smallRows = (small.Length + Columns - 1) / Columns;
        int width = this.Screen.Width - Margin * 2;
        int available = this.Screen.Height - Margin * 2 - Gap * (smallRows + 2);
        float scale = Math.Min(1f, available / (float)(ClockHeight + WideHeight + TileHeight * smallRows + SettingsHeight));
        int x = this.Screen.X + Margin;
        int y = this.Screen.Y + Margin;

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
        int left = this.AppCard.X + Gap;
        int textWidth = this.AppCard.Width - Gap * 2;
        bool isTall = this.AppCard.Y - this.Screen.Y >= 160;
        PhoneDraw.Text(b, Game1.getTimeOfDayString(Game1.timeOfDay), left, this.Screen.Y + (isTall ? 76 : 40), Color.White, scale: isTall ? 2.8f : 2f, maxWidth: textWidth, shadow: true);
        PhoneDraw.Text(b, Utility.getDateString(), left, this.Screen.Y + (isTall ? 136 : 88), Color.White, maxWidth: textWidth, shadow: true);

        if (this.Summary.Height > 0)
        {
            PhoneDraw.Panel(b, this.Summary, this.IsHovered(this.Summary) ? Color.White : Color.White * 0.92f, 26);
            int textX = this.Summary.X + 72;
            int maxWidth = this.Summary.Right - Margin - textX;
            int lineY = this.Summary.Y + this.Summary.Height / 4 + 2;
            PhoneDraw.Sprite(b, Game1.mouseCursors, this.WeatherIcon, new Point(this.Summary.X + 40, lineY), 40);
            PhoneDraw.Text(b, this.Translation.Get("home.weather", new { today = this.Today, tomorrow = this.Tomorrow }), textX, lineY, theme.Text, maxWidth: maxWidth);
            lineY = this.Summary.Bottom - this.Summary.Height / 4 - 2;
            PhoneDraw.Sprite(b, Game1.mouseCursors, PhonePages.GiftIcon, new Point(this.Summary.X + 40, lineY), 36);
            PhoneDraw.Text(b, this.GetBirthdayText(), textX, lineY, theme.Text, maxWidth: maxWidth);
        }

        PhoneDraw.Panel(b, this.AppCard, Color.White * 0.94f, 30);
        foreach ((PhoneApp app, Rectangle bounds) in this.Apps)
        {
            PhoneDraw.Panel(b, bounds, this.GetTileColor(app, bounds), 22);
            app.DrawIcon(b, bounds.Center, IconSize);
            PhoneDraw.CenteredText(b, this.GetName(app), bounds.Center.X, bounds.Bottom + 20, theme.Text, maxWidth: this.AppCard.Width / Columns - 8);
            this.DrawBadge(b, app, bounds.Right - 6, bounds.Y + 6);
        }
        PhoneDraw.Panel(b, new Rectangle(this.Screen.Center.X - 60, this.Screen.Bottom - BarHeight / 2 - 3, 120, 6), Color.White, 3);
    }

    private void DrawWidgets(SpriteBatch b)
    {
        foreach ((PhoneApp app, Rectangle bounds) in this.Apps)
        {
            PhoneDraw.Panel(b, bounds, this.GetTileColor(app, bounds), 20);
            if (app == PhoneApp.Today)
                this.DrawClockTile(b, bounds);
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

    private void DrawClockTile(SpriteBatch b, Rectangle tile)
    {
        PhoneTheme theme = PhoneTheme.Current;
        const int weatherWidth = 140;
        int left = tile.X + 20;
        int width = tile.Width - weatherWidth - 48;
        PhoneDraw.Text(b, Game1.getTimeOfDayString(Game1.timeOfDay), left, tile.Y + tile.Height * 2 / 5, theme.Text, scale: (tile.Height >= 150 ? 2.8f : 1.9f) / PhoneDraw.TextScale, maxWidth: width, isBold: true);
        PhoneDraw.Text(b, Utility.getDateString(), left, tile.Bottom - tile.Height / 5, theme.Text, maxWidth: width);

        int centerX = tile.Right - 16 - weatherWidth / 2;
        PhoneDraw.Sprite(b, Game1.mouseCursors, this.WeatherIcon, new Point(centerX, tile.Y + tile.Height * 2 / 5), tile.Height >= 150 ? 96 : 72);
        PhoneDraw.CenteredText(b, this.Translation.Get("home.tomorrow", new { weather = this.Tomorrow }), centerX, tile.Bottom - tile.Height / 5, theme.Text, maxWidth: weatherWidth);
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
            ? (birthday.Npc.displayName, birthday.Days == 0 ? this.Translation.Get("home.birthday.today").ToString() : this.Translation.Get("home.birthday.soon", new { days = birthday.Days }).ToString())
            : (this.Translation.Get("home.birthday.week").ToString(), this.Translation.Get("home.birthday.none").ToString());
        PhoneDraw.Text(b, name, left, bottomY - lineHeight, theme.Text, maxWidth: width - 2, isBold: true);
        PhoneDraw.Text(b, text, left, bottomY, theme.Text, maxWidth: width);
    }

    private void DrawMessageTile(SpriteBatch b, Rectangle tile)
    {
        PhoneTheme theme = PhoneTheme.Current;
        int lineHeight = PhoneDraw.GetLineHeight();
        int left = tile.X + 16;
        int titleY = tile.Y + 12 + Math.Max(lineHeight, 32) / 2;
        PhoneApp.Messages.DrawIcon(b, new Point(left + 22, titleY + 2), 44);
        PhoneDraw.Text(b, this.GetName(PhoneApp.Messages), left + 58, titleY, theme.Text, maxWidth: tile.Width - 130, isBold: true);
        this.DrawBadge(b, PhoneApp.Messages, tile.Right - 32, titleY);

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
        PhoneDraw.Panel(b, new Rectangle(centerX - 17, centerY - 17, 34, 34), BadgeColor, 17);
        PhoneDraw.CenteredText(b, count > 9 ? "9+" : count.ToString(), centerX, centerY, Color.White, scale: Math.Min(1f, 1f / PhoneDraw.TextScale), maxWidth: 28);
    }

    private string GetBirthdayText()
    {
        if (this.Birthday is not { } birthday)
            return this.Translation.Get("friends.no-birthdays");
        return this.Translation.Get(birthday.Days == 0 ? "home.birthday-today" : "home.birthday-soon", new { npc = birthday.Npc.displayName, days = birthday.Days });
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
