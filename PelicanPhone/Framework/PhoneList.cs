using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.ItemTypeDefinitions;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>앱 안의 스크롤되는 목록. 줄을 배치하고 그린다.</summary>
internal sealed class PhoneList
{
    private const int Padding = 16;
    private const int MinRowHeight = 56;
    private const int DateHeight = 44;
    private const int IconSize = 40;
    private const int BubblePadding = 14;
    private const int BubbleTextWidth = 240;
    private const int BubbleGap = 12;
    private const float SmallScale = 0.75f;
    private const float BodyScale = 0.85f;
    private const int IconRowHeight = 84;
    private const int IconButtonWidth = 72;
    private const int IconButtonHeight = 52;
    private const int IconLabelHeight = 36;

    private static readonly Color HeaderColor = new(62, 116, 143);
    private static readonly Color HighlightColor = new(255, 222, 205);
    private static readonly Color DetailColor = new(122, 92, 62);
    private static readonly Color SentColor = new(196, 226, 168);
    private static readonly Rectangle HeartIcon = new(211, 428, 7, 6);

    private readonly record struct Entry(PhoneRow Row, string[] Lines, string SubText, int Y, int Height);

    private readonly List<Entry> Entries = new();
    private int Scroll;
    private int ContentHeight;

    /// <summary>목록이 보이는 자리.</summary>
    public Rectangle Bounds { get; private set; }

    private int MaxScroll => Math.Max(0, this.ContentHeight - this.Bounds.Height);

    private static int LineHeight => PhoneDraw.GetLineHeight();

    /// <summary>버튼과 한 줄짜리 항목의 높이. 글자가 크면 함께 커진다.</summary>
    private static int RowHeight => Math.Max(MinRowHeight, LineHeight + Padding);

    /// <summary>자리를 옮기고 줄을 다시 배치한다.</summary>
    public void SetBounds(Rectangle bounds)
    {
        this.Bounds = bounds;
        int scroll = this.Scroll;
        this.SetRows(this.Entries.Select(entry => entry.Row).ToList());
        this.Scroll = Math.Clamp(scroll, 0, this.MaxScroll);
    }

    /// <param name="scrollToEnd">대화방처럼 맨 아래부터 보여줄지.</param>
    public void SetRows(List<PhoneRow> rows, bool scrollToEnd = false)
    {
        this.Entries.Clear();
        int y = 0;
        foreach (PhoneRow row in rows)
        {
            Entry entry = this.Arrange(row, y);
            this.Entries.Add(entry);
            y += entry.Height;
        }
        this.ContentHeight = y;
        this.Scroll = scrollToEnd ? this.MaxScroll : 0;
    }

    public void ScrollBy(int amount)
    {
        this.Scroll = Math.Clamp(this.Scroll + amount, 0, this.MaxScroll);
    }

    public PhoneRow? GetRowAt(int x, int y)
    {
        if (!this.Bounds.Contains(x, y))
            return null;

        int contentY = y - this.Bounds.Y + this.Scroll;
        return this.Entries.Find(entry => contentY >= entry.Y && contentY < entry.Y + entry.Height).Row;
    }

    /// <summary>목록을 그린다. 위아래로 조금 넘친 줄은 제목 막대와 홈 버튼이 덮는다.</summary>
    public void Draw(SpriteBatch b)
    {
        PhoneRow? hovered = this.GetRowAt(Game1.getMouseX(), Game1.getMouseY());
        foreach (Entry entry in this.Entries)
        {
            var area = new Rectangle(this.Bounds.X, this.Bounds.Y + entry.Y - this.Scroll, this.Bounds.Width, entry.Height);
            if (Rectangle.Intersect(area, this.Bounds).Height <= 0)
                continue;

            switch (entry.Row.Style)
            {
                case RowStyle.Date:
                    if (this.IsInside(area.Center.Y))
                        PhoneDraw.CenteredText(b, Game1.smallFont, entry.Row.Text, area.Center.X, area.Center.Y, DetailColor, SmallScale);
                    break;
                case RowStyle.Received:
                case RowStyle.Sent:
                    this.DrawBubble(b, entry, area);
                    break;
                case RowStyle.Photo:
                    entry.Row.Photo?.Draw(b, area.Center.X - Photo.Width, area.Y + Padding, 2, this.Bounds);
                    break;
                case RowStyle.Button:
                    this.DrawButton(b, entry.Row, area, HeaderColor, Color.White, entry.Row == hovered);
                    break;
                case RowStyle.IconButton:
                    this.DrawIconButton(b, entry.Row, area, entry.Row == hovered);
                    break;
                case RowStyle.Choice:
                    this.DrawButton(b, entry.Row, area, SentColor, Game1.textColor, entry.Row == hovered);
                    break;
                default:
                    this.DrawRow(b, entry, area, entry.Row == hovered);
                    break;
            }
        }

        if (this.MaxScroll > 0)
        {
            int barHeight = Math.Max(32, this.Bounds.Height * this.Bounds.Height / this.ContentHeight);
            int barY = this.Bounds.Y + (this.Bounds.Height - barHeight) * this.Scroll / this.MaxScroll;
            PhoneDraw.Fill(b, new Rectangle(this.Bounds.Right - 6, barY, 6, barHeight), HeaderColor * 0.8f);
        }
    }

    /// <summary>줄바꿈을 계산해 줄의 높이를 정한다.</summary>
    private Entry Arrange(PhoneRow row, int y)
    {
        switch (row.Style)
        {
            case RowStyle.Date:
                return new Entry(row, Array.Empty<string>(), "", y, Math.Max(DateHeight, LineHeight));
            case RowStyle.Photo:
                return new Entry(row, Array.Empty<string>(), "", y, Photo.Height * 2 + Padding);
            case RowStyle.Button or RowStyle.Choice:
                return new Entry(row, Array.Empty<string>(), "", y, RowHeight + Padding);
            case RowStyle.IconButton:
                return new Entry(row, Array.Empty<string>(), "", y, IconButtonHeight + IconLabelHeight + Padding);
            case RowStyle.Received or RowStyle.Sent:
                // 글자가 크면 옆에 붙는 시각의 자리를 더 남긴다
                int bubbleTextWidth = BubbleTextWidth - Math.Max(0, (int)(BubbleTextWidth * 0.6f * (PhoneDraw.TextScale - 1f)));
                string[] bubbleLines = Wrap(row.Text, bubbleTextWidth);
                int textHeight = Math.Max(row.ItemId is null ? 0 : IconSize, bubbleLines.Length * LineHeight);
                return new Entry(row, bubbleLines, "", y, textHeight + BubblePadding * 2 + BubbleGap);
        }

        int width = this.Bounds.Width - Padding * 2;
        if (row.Photo is not null)
            width -= Photo.Width + Padding;
        else if (HasIcon(row))
            width -= IconSize + Padding;
        if (row.Detail is not null)
            width -= GetDetailWidth(row) + Padding;

        float scale = GetScale(row);
        string[] lines = Wrap(row.Text, width, scale);
        int height = Math.Max(MinRowHeight, lines.Length * PhoneDraw.GetLineHeight(scale) + (row.SubText is null ? 0 : LineHeight) + Padding);
        if (row.Photo is not null)
            height = Math.Max(height, Photo.Height + Padding);
        if (row.DetailIcon is not null)
            height = Math.Max(height, IconRowHeight + LineHeight - Game1.smallFont.LineSpacing);
        return new Entry(row, lines, Shorten(row.SubText ?? "", width), y, height);
    }

    private void DrawRow(SpriteBatch b, Entry entry, Rectangle area, bool isHovered)
    {
        PhoneRow row = entry.Row;
        Rectangle visible = Rectangle.Intersect(area, this.Bounds);
        if (row.Style == RowStyle.Header)
            PhoneDraw.Fill(b, visible, Color.Lerp(HeaderColor, Color.White, 0.72f));
        else if (row.IsHighlighted)
            PhoneDraw.Fill(b, visible, HighlightColor);
        if (row.OnClick is not null && isHovered)
            PhoneDraw.Fill(b, visible, Color.Wheat * 0.7f);

        int textX = area.X + Padding;
        if (row.Photo is not null)
        {
            row.Photo.Draw(b, textX, area.Center.Y - Photo.Height / 2, 1, this.Bounds);
            textX += Photo.Width + Padding;
        }
        else if (HasIcon(row))
        {
            this.DrawIcon(b, row, textX, area.Center.Y);
            textX += IconSize + Padding;
        }

        float scale = GetScale(row);
        int lineHeight = PhoneDraw.GetLineHeight(scale);
        int textHeight = entry.Lines.Length * lineHeight + (row.SubText is null ? 0 : LineHeight);
        int lineY = area.Center.Y - textHeight / 2 + lineHeight / 2;
        this.DrawLines(b, entry.Lines, textX, lineY, scale: scale);
        if (row.SubText is not null)
        {
            lineY = area.Center.Y + textHeight / 2 - LineHeight / 2;
            for (int i = 0; i < row.Hearts; i++)
            {
                if (this.IsInside(lineY))
                    PhoneDraw.Sprite(b, Game1.mouseCursors, HeartIcon, new Point(textX + 11, lineY), 21);
                textX += 26;
            }
            textX += row.Hearts > 0 ? 6 : 0;
            this.DrawLines(b, new[] { entry.SubText }, textX, lineY, DetailColor, SmallScale);
        }
        if (row.Detail is null || !this.IsInside(area.Center.Y))
            return;
        if (row.DetailIcon is { } icon)
            DrawLabeledIcon(b, icon, row.Detail, area.Right - Padding - GetDetailWidth(row) / 2, area.Center.Y - 18, area.Center.Y + 22, 32);
        else
            PhoneDraw.Text(b, row.Detail, area.Right - Padding, area.Center.Y, DetailColor, alignRight: true);
    }

    /// <summary>오른쪽에 보여줄 말의 폭.</summary>
    private static int GetDetailWidth(PhoneRow row)
    {
        return (int)PhoneDraw.GetTextWidth(row.Detail!, row.DetailIcon is null ? 1f : SmallScale);
    }

    private static void DrawLabeledIcon(SpriteBatch b, Rectangle icon, string label, int centerX, int iconY, int labelY, int size)
    {
        PhoneDraw.Sprite(b, Game1.mouseCursors, icon, new Point(centerX, iconY), size);
        PhoneDraw.CenteredText(b, Game1.smallFont, label, centerX, labelY, DetailColor, SmallScale);
    }

    private void DrawIconButton(SpriteBatch b, PhoneRow row, Rectangle area, bool isHovered)
    {
        var button = new Rectangle(area.Center.X - IconButtonWidth / 2, area.Y + Padding / 2, IconButtonWidth, IconButtonHeight);
        // 배경이 없으니 가리키면 아이콘을 키워 누를 수 있음을 알린다
        int size = isHovered && row.OnClick is not null ? IconSize + 8 : IconSize;
        if (this.IsInside(button.Center.Y))
            DrawLabeledIcon(b, row.CursorIcon!.Value, row.Text, button.Center.X, button.Center.Y, button.Bottom + IconLabelHeight / 2, size);
    }

    private void DrawButton(SpriteBatch b, PhoneRow row, Rectangle area, Color color, Color textColor, bool isHovered)
    {
        var button = new Rectangle(area.X + Padding, area.Y + Padding / 2, area.Width - Padding * 2, area.Height - Padding);
        PhoneDraw.FillRounded(b, button, isHovered ? Color.Lerp(color, Color.White, 0.25f) : color, this.Bounds);
        if (this.IsInside(button.Center.Y))
            PhoneDraw.CenteredText(b, Game1.smallFont, row.Text, button.Center.X, button.Center.Y, textColor, maxWidth: button.Width - Padding);
    }

    private void DrawBubble(SpriteBatch b, Entry entry, Rectangle area)
    {
        PhoneRow row = entry.Row;
        bool isSent = row.Style == RowStyle.Sent;
        int iconWidth = row.ItemId is null ? 0 : IconSize + BubblePadding;
        int width = (int)entry.Lines.Max(line => PhoneDraw.GetTextWidth(line)) + iconWidth + BubblePadding * 2;
        int x = isSent ? area.Right - Padding - width : area.X + Padding + IconSize + BubbleGap;
        var bubble = new Rectangle(x, area.Y + BubbleGap / 2, width, area.Height - BubbleGap);

        if (!isSent && row.Npc is not null)
            this.DrawIcon(b, row, area.X + Padding, bubble.Y + IconSize / 2);
        PhoneDraw.FillRounded(b, bubble, isSent ? SentColor : Color.White, this.Bounds);
        if (row.ItemId is not null)
            this.DrawItem(b, row.ItemId, bubble.X + BubblePadding, bubble.Center.Y);
        this.DrawLines(b, entry.Lines, bubble.X + BubblePadding + iconWidth, bubble.Center.Y - entry.Lines.Length * LineHeight / 2 + LineHeight / 2);

        if (row.Detail is not null && this.IsInside(bubble.Bottom - LineHeight / 2))
        {
            int timeX = isSent ? bubble.X - 8 : bubble.Right + 8;
            PhoneDraw.Text(b, row.Detail, timeX, bubble.Bottom - LineHeight / 2, DetailColor, alignRight: isSent, SmallScale);
        }
    }

    private void DrawLines(SpriteBatch b, string[] lines, int x, int centerY, Color? color = null, float scale = 1f)
    {
        foreach (string line in lines)
        {
            if (this.IsInside(centerY))
                PhoneDraw.Text(b, line, x, centerY, color ?? Game1.textColor, scale: scale);
            centerY += PhoneDraw.GetLineHeight(scale);
        }
    }

    /// <summary>글이나 아이콘이 휴대폰 밖으로 삐져나가지 않는 자리인지. 조금 걸친 것은 제목 막대와 홈 버튼이 덮는다.</summary>
    private bool IsInside(int centerY)
    {
        return centerY > this.Bounds.Y - IconSize / 2 && centerY < this.Bounds.Bottom + IconSize / 2;
    }

    private static float GetScale(PhoneRow row)
    {
        return row.IsSmall ? BodyScale : 1f;
    }

    private static string[] Wrap(string text, int width, float scale = 1f)
    {
        width = (int)(width / (scale * PhoneDraw.TextScale));
        // 게임의 줄바꿈 계산은 글에 이미 있는 줄바꿈을 세지 않아 한 줄씩 맡긴다
        return text.Split('\n')
            .SelectMany(line => Game1.parseText(line, Game1.smallFont, width).Split('\n'))
            .Select(line => line.TrimEnd('\r'))
            .ToArray();
    }

    /// <summary>한 줄에 들어가지 않는 글의 뒤를 줄인다.</summary>
    private static string Shorten(string text, int width)
    {
        text = text.Replace('\n', ' ');
        if (PhoneDraw.GetTextWidth(text, SmallScale) <= width)
            return text;
        while (text.Length > 0 && PhoneDraw.GetTextWidth(text + "...", SmallScale) > width)
            text = text[..^1];
        return text + "...";
    }

    private static bool HasIcon(PhoneRow row)
    {
        return row.Npc is not null || row.ItemId is not null || row.CursorIcon is not null;
    }

    /// <summary>주민 얼굴이나 물건, 커서 그림을 그린다.</summary>
    private void DrawIcon(SpriteBatch b, PhoneRow row, int x, int centerY)
    {
        if (row.Npc is null && row.ItemId is not null)
        {
            this.DrawItem(b, row.ItemId, x, centerY);
            return;
        }
        if (!this.IsInside(centerY))
            return;

        Texture2D texture = Game1.mouseCursors;
        Rectangle source = row.CursorIcon ?? default;
        if (row.Npc is not null)
        {
            texture = row.Npc.Sprite.Texture;
            source = row.Npc.getMugShotSourceRect();
            source.Height = Math.Min(source.Height, source.Width);
        }
        PhoneDraw.Sprite(b, texture, source, new Point(x + IconSize / 2, centerY), IconSize);
    }

    private void DrawItem(SpriteBatch b, string itemId, int x, int centerY)
    {
        if (!this.IsInside(centerY))
            return;

        ParsedItemData data = ItemRegistry.GetDataOrErrorItem(itemId);
        PhoneDraw.Sprite(b, data.GetTexture(), data.GetSourceRect(), new Point(x + IconSize / 2, centerY), IconSize);
    }
}
