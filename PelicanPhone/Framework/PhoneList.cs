using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.ItemTypeDefinitions;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>앱 안의 스크롤되는 목록. 줄을 카드로 묶어 배치하고 그린다.</summary>
internal sealed class PhoneList
{
    /// <summary>카드와 화면 끝 사이.</summary>
    private const int Margin = 16;

    /// <summary>카드와 그 안의 글 사이.</summary>
    private const int Inset = 20;

    private const int Gap = 12;
    private const int TopPadding = 10;
    private const int CardPadding = 6;
    private const int MinRowHeight = 60;
    private const int DateHeight = 44;
    private const int IconSize = 40;
    private const int FaceSize = 52;
    private const int BubblePadding = 14;
    private const int BubbleTextWidth = 240;
    private const float SmallScale = 0.75f;
    private const float BodyScale = 0.85f;
    private const int IconRowHeight = 84;
    private const int IconButtonHeight = 52;
    private const int IconLabelHeight = 36;
    private const int StepButtonSize = 48;
    private const int StepValueWidth = 148;

    private static readonly Rectangle HeartIcon = new(211, 428, 7, 6);

    /// <param name="Card">줄이 들어 있는 카드의 번호. 카드 밖이면 -1.</param>
    /// <param name="HasDivider">위의 줄과 선으로 나눌지.</param>
    /// <param name="ColorIndex">돌아가며 쓰는 색의 번호.</param>
    private readonly record struct Entry(PhoneRow Row, string[] Lines, string SubText, int Y, int Height, int Card = -1, bool HasDivider = false, int ColorIndex = 0);

    private readonly List<Entry> Entries = new();
    private readonly List<(int Y, int Height, Color Color)> Cards = new();
    private int Scroll;
    private int ContentHeight;

    /// <summary>목록이 보이는 자리.</summary>
    public Rectangle Bounds { get; private set; }

    private int MaxScroll => Math.Max(0, this.ContentHeight - this.Bounds.Height);

    private static PhoneTheme Theme => PhoneTheme.Current;
    private static int LineHeight => PhoneDraw.GetLineHeight();

    /// <summary>버튼의 높이. 글자가 크면 함께 커진다.</summary>
    private static int ButtonHeight => Math.Max(54, LineHeight + 14);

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
        this.Cards.Clear();
        int y = TopPadding;
        int cardY = -1;
        int choices = 0;

        void CloseCard()
        {
            if (cardY < 0)
                return;
            y += CardPadding;
            this.Cards[^1] = this.Cards[^1] with { Height = y - cardY };
            cardY = -1;
            y += Gap;
        }
        void OpenCard(Color? color)
        {
            CloseCard();
            cardY = y;
            this.Cards.Add((y, 0, color ?? Theme.CardColors[this.Cards.Count % Theme.CardColors.Length]));
            y += CardPadding;
        }

        for (int i = 0; i < rows.Count; i++)
        {
            PhoneRow row = rows[i];
            PhoneRow? previous = i > 0 ? rows[i - 1] : null;
            bool isPost = row.Style == RowStyle.Header && IsCardTitle(row, i + 1 < rows.Count ? rows[i + 1] : null);
            if (isPost)
                OpenCard(null);
            else if (row.Style is RowStyle.Normal or RowStyle.Stepper)
            {
                // 픽셀 모양은 줄마다 다른 색의 조각으로 나눈다. 글과 사진처럼 한 묶음인 것은 나누지 않는다.
                bool isSeparate = Theme.IsPixel && previous?.Style is RowStyle.Normal or RowStyle.Stepper;
                if (cardY < 0 || isSeparate)
                    OpenCard(Theme.IsPixel && row.IsHighlighted ? Theme.Highlight : null);
            }
            else if (row.Style is not (RowStyle.Photo or RowStyle.IconButton))
                CloseCard();
            if (row.Style == RowStyle.Choice && previous?.Style != RowStyle.Choice)
                y += Gap;

            Entry entry = this.Arrange(row, y) with
            {
                Card = cardY < 0 ? -1 : this.Cards.Count - 1,
                HasDivider = !Theme.IsPixel && row.Style is RowStyle.Normal or RowStyle.Stepper && previous?.Style is RowStyle.Normal or RowStyle.Stepper,
                ColorIndex = row.Style == RowStyle.Choice ? choices++ : 0
            };
            this.Entries.Add(entry);
            y += entry.Height;
        }
        CloseCard();
        this.ContentHeight = y + Gap;
        this.Scroll = scrollToEnd ? this.MaxScroll : 0;
    }

    public void ScrollBy(int amount)
    {
        this.Scroll = Math.Clamp(this.Scroll + amount, 0, this.MaxScroll);
    }

    public PhoneRow? GetRowAt(int x, int y)
    {
        return this.GetEntryAt(x, y).Row;
    }

    /// <summary>그 자리를 누르면 할 일.</summary>
    public Action? GetActionAt(int x, int y)
    {
        Entry entry = this.GetEntryAt(x, y);
        if (entry.Row is not { Style: RowStyle.Stepper } row)
            return entry.Row?.OnClick;

        // 버튼보다 조금 넓게 눌리게 한다
        (Rectangle previous, Rectangle next) = GetStepButtons(this.GetArea(entry));
        if (Math.Abs(x - next.Center.X) <= StepButtonSize * 2 / 3)
            return row.OnNext;
        return Math.Abs(x - previous.Center.X) <= StepButtonSize * 2 / 3 ? row.OnPrevious : null;
    }

    /// <summary>목록을 그린다. 위아래로 조금 넘친 줄은 제목 막대와 홈 버튼이 덮는다.</summary>
    public void Draw(SpriteBatch b)
    {
        foreach ((int y, int height, Color color) in this.Cards)
        {
            var card = new Rectangle(this.Bounds.X + Margin, this.Bounds.Y + y - this.Scroll, this.Bounds.Width - Margin * 2, height);
            if (Rectangle.Intersect(card, this.Bounds).Height > 0)
                PhoneDraw.Panel(b, card, color, 24, this.Bounds);
        }

        PhoneRow? hovered = this.GetRowAt(Game1.getMouseX(), Game1.getMouseY());
        foreach (Entry entry in this.Entries)
        {
            Rectangle area = this.GetArea(entry);
            if (Rectangle.Intersect(area, this.Bounds).Height <= 0)
                continue;

            PhoneRow row = entry.Row;
            bool isHovered = row == hovered;
            switch (row.Style)
            {
                case RowStyle.Date:
                    if (this.IsInside(area.Center.Y))
                        PhoneDraw.CenteredText(b, row.Text, area.Center.X, area.Center.Y, Theme.SubText, SmallScale);
                    break;
                case RowStyle.Received:
                case RowStyle.Sent:
                    this.DrawBubble(b, entry, area);
                    break;
                case RowStyle.Photo:
                    this.DrawPhoto(b, entry, area);
                    break;
                case RowStyle.Button:
                    this.DrawButton(b, row, area, Theme.Accent, Color.White, isHovered);
                    break;
                case RowStyle.QuietButton:
                    this.DrawButton(b, row, area, Theme.Quiet, Theme.Text, isHovered);
                    break;
                case RowStyle.Choice:
                    this.DrawButton(b, row, area, Theme.ChoiceColors[entry.ColorIndex % Theme.ChoiceColors.Length], Theme.Text, isHovered);
                    break;
                case RowStyle.IconButton:
                    this.DrawIconButton(b, row, area, isHovered);
                    break;
                case RowStyle.Stepper:
                    this.DrawStepper(b, entry, area);
                    break;
                case RowStyle.Header when entry.Card < 0:
                    this.DrawLines(b, entry.Lines, area.X + Margin + 4, area.Center.Y - (entry.Lines.Length - 1) * LineHeight / 2, Theme.SubText);
                    break;
                default:
                    this.DrawRow(b, entry, area, isHovered);
                    break;
            }
        }

        if (this.MaxScroll > 0)
        {
            int barHeight = Math.Max(32, this.Bounds.Height * this.Bounds.Height / this.ContentHeight);
            int barY = this.Bounds.Y + (this.Bounds.Height - barHeight) * this.Scroll / this.MaxScroll;
            PhoneDraw.Panel(b, new Rectangle(this.Bounds.Right - 10, barY, 6, barHeight), Theme.Accent * 0.5f, 3);
        }
    }

    /// <summary>카드의 첫 줄이 되는 제목인지. 나머지 제목은 카드 위에 따로 쓴다.</summary>
    private static bool IsCardTitle(PhoneRow row, PhoneRow? next)
    {
        return row.Npc is not null || next?.Style == RowStyle.Photo;
    }

    private Entry GetEntryAt(int x, int y)
    {
        if (!this.Bounds.Contains(x, y))
            return default;

        int contentY = y - this.Bounds.Y + this.Scroll;
        return this.Entries.Find(entry => contentY >= entry.Y && contentY < entry.Y + entry.Height);
    }

    private Rectangle GetArea(Entry entry)
    {
        return new Rectangle(this.Bounds.X, this.Bounds.Y + entry.Y - this.Scroll, this.Bounds.Width, entry.Height);
    }

    private Color GetBackground(Entry entry)
    {
        return entry.Card < 0 ? Theme.Screen : this.Cards[entry.Card].Color;
    }

    /// <summary>줄바꿈을 계산해 줄의 높이를 정한다.</summary>
    private Entry Arrange(PhoneRow row, int y)
    {
        int width = this.Bounds.Width - (Margin + Inset) * 2;
        switch (row.Style)
        {
            case RowStyle.Date:
                return new Entry(row, Array.Empty<string>(), "", y, Math.Max(DateHeight, LineHeight));
            case RowStyle.Photo:
                return new Entry(row, Array.Empty<string>(), "", y, Photo.Height * 2);
            case RowStyle.Button or RowStyle.QuietButton or RowStyle.Choice:
                return new Entry(row, Array.Empty<string>(), "", y, ButtonHeight + 10);
            case RowStyle.IconButton:
                return new Entry(row, Array.Empty<string>(), "", y, IconButtonHeight + IconLabelHeight + 8);
            case RowStyle.Stepper:
                return new Entry(row, PhoneDraw.Wrap(row.Text, width - StepValueWidth - StepButtonSize * 2), "", y, Math.Max(72, LineHeight * 2));
            case RowStyle.Received or RowStyle.Sent:
                // 글자가 크면 옆에 붙는 시각의 자리를 더 남긴다
                int bubbleTextWidth = BubbleTextWidth - Math.Max(0, (int)(BubbleTextWidth * 0.6f * (PhoneDraw.TextScale - 1f)));
                string[] bubbleLines = PhoneDraw.Wrap(row.Text, bubbleTextWidth);
                int textHeight = Math.Max(row.ItemId is null ? 0 : IconSize, bubbleLines.Length * LineHeight);
                return new Entry(row, bubbleLines, "", y, textHeight + BubblePadding * 2 + Gap);
        }

        if (row.Photo is not null)
            width -= Photo.Width + Gap;
        else if (HasIcon(row))
            width -= GetIconWidth(row) + Gap;
        if (row.Detail is not null)
            width -= GetDetailWidth(row) + Gap;

        float scale = GetScale(row);
        string[] lines = PhoneDraw.Wrap(row.Text, width, scale);
        int height = Math.Max(MinRowHeight, lines.Length * PhoneDraw.GetLineHeight(scale) + (row.SubText is null ? 0 : PhoneDraw.GetLineHeight(SmallScale)) + 16);
        if (row.Photo is not null)
            height = Math.Max(height, Photo.Height + 12);
        if (row.DetailIcon is not null)
            height = Math.Max(height, IconRowHeight);
        return new Entry(row, lines, PhoneDraw.Shorten((row.SubText ?? "").Replace('\n', ' '), width, SmallScale), y, height);
    }

    private void DrawRow(SpriteBatch b, Entry entry, Rectangle area, bool isHovered)
    {
        PhoneRow row = entry.Row;
        var content = new Rectangle(area.X + Margin + Inset, area.Y, area.Width - (Margin + Inset) * 2, area.Height);
        var highlight = new Rectangle(area.X + Margin + 6, area.Y + 1, area.Width - (Margin + 6) * 2, area.Height - 2);
        if (entry.HasDivider)
            PhoneDraw.Fill(b, Rectangle.Intersect(new Rectangle(content.X, area.Y - 1, content.Width, 2), this.Bounds), Theme.Quiet);
        if (row.IsHighlighted && !Theme.IsPixel)
            PhoneDraw.Panel(b, highlight, Theme.Highlight, 18, this.Bounds);
        if (row.OnClick is not null && isHovered)
            PhoneDraw.Panel(b, highlight, Theme.Accent * 0.1f, 18, this.Bounds);

        int textX = content.X;
        if (row.Photo is not null)
        {
            row.Photo.Draw(b, textX, area.Center.Y - Photo.Height / 2, 1, this.Bounds);
            textX += Photo.Width + Gap;
        }
        else if (HasIcon(row))
        {
            this.DrawIcon(b, row, textX, area.Center.Y);
            textX += GetIconWidth(row) + Gap;
        }

        float scale = GetScale(row);
        int lineHeight = PhoneDraw.GetLineHeight(scale);
        int subHeight = row.SubText is null ? 0 : PhoneDraw.GetLineHeight(SmallScale);
        int textHeight = entry.Lines.Length * lineHeight + subHeight;
        this.DrawLines(b, entry.Lines, textX, area.Center.Y - textHeight / 2 + lineHeight / 2, scale: scale, isBold: row.Style == RowStyle.Header);
        if (row.SubText is not null)
        {
            int lineY = area.Center.Y + textHeight / 2 - subHeight / 2;
            for (int i = 0; i < row.Hearts; i++)
            {
                if (this.IsInside(lineY))
                    PhoneDraw.Sprite(b, Game1.mouseCursors, HeartIcon, new Point(textX + 11, lineY), 21);
                textX += 26;
            }
            textX += row.Hearts > 0 ? 6 : 0;
            this.DrawLines(b, new[] { entry.SubText }, textX, lineY, Theme.SubText, SmallScale);
        }
        if (row.Detail is null || !this.IsInside(area.Center.Y))
            return;
        if (row.DetailIcon is { } icon)
            DrawLabeledIcon(b, icon, row.Detail, content.Right - GetDetailWidth(row) / 2, area.Center.Y - 18, area.Center.Y + 22, 32);
        else
            PhoneDraw.Text(b, row.Detail, content.Right, area.Center.Y, Theme.SubText, alignRight: true);
    }

    private void DrawPhoto(SpriteBatch b, Entry entry, Rectangle area)
    {
        // 카드 안에서는 테두리를 카드 색으로 그려 사진만 보이게 한다
        Color background = this.GetBackground(entry);
        var frame = new Rectangle(area.Center.X - Photo.Width, area.Y, Photo.Width * 2, Photo.Height * 2);
        entry.Row.Photo?.Draw(b, frame.X, frame.Y, 2, this.Bounds, entry.Card < 0 ? Color.White : background);
        if (Theme.IsPixel)
            return;
        if (entry.Card < 0)
            PhoneDraw.CornerMask(b, frame, background, 20, this.Bounds);
        else
            PhoneDraw.CornerMask(b, Photo.GetImageArea(frame.X, frame.Y, 2), background, 16, this.Bounds);
    }

    /// <summary>오른쪽에 보여줄 말의 폭.</summary>
    private static int GetDetailWidth(PhoneRow row)
    {
        return (int)PhoneDraw.GetTextWidth(row.Detail!, row.DetailIcon is null ? 1f : SmallScale);
    }

    private static void DrawLabeledIcon(SpriteBatch b, Rectangle icon, string label, int centerX, int iconY, int labelY, int size)
    {
        PhoneDraw.Sprite(b, Game1.mouseCursors, icon, new Point(centerX, iconY), size);
        PhoneDraw.CenteredText(b, label, centerX, labelY, Theme.SubText, SmallScale);
    }

    private void DrawIconButton(SpriteBatch b, PhoneRow row, Rectangle area, bool isHovered)
    {
        int iconY = area.Y + IconButtonHeight / 2;
        // 배경이 없으니 가리키면 아이콘을 키워 누를 수 있음을 알린다
        int size = isHovered && row.OnClick is not null ? IconSize + 8 : IconSize;
        if (this.IsInside(iconY))
            DrawLabeledIcon(b, row.CursorIcon!.Value, row.Text, area.Center.X, iconY, area.Y + IconButtonHeight + IconLabelHeight / 2, size);
    }

    private void DrawButton(SpriteBatch b, PhoneRow row, Rectangle area, Color color, Color textColor, bool isHovered)
    {
        var button = new Rectangle(area.X + Margin, area.Y, area.Width - Margin * 2, ButtonHeight);
        PhoneDraw.Panel(b, button, isHovered ? Color.Lerp(color, Color.White, 0.3f) : color, Theme.IsPixel ? 20 : ButtonHeight / 2, this.Bounds);
        if (this.IsInside(button.Center.Y))
            PhoneDraw.CenteredText(b, row.Text, button.Center.X, button.Center.Y, textColor, maxWidth: button.Width - Inset * 2);
    }

    private static (Rectangle Previous, Rectangle Next) GetStepButtons(Rectangle area)
    {
        int y = area.Center.Y - StepButtonSize / 2;
        int nextX = area.Right - Margin - Inset + 4 - StepButtonSize;
        return (new Rectangle(nextX - StepValueWidth - StepButtonSize, y, StepButtonSize, StepButtonSize), new Rectangle(nextX, y, StepButtonSize, StepButtonSize));
    }

    private void DrawStepper(SpriteBatch b, Entry entry, Rectangle area)
    {
        PhoneRow row = entry.Row;
        if (entry.HasDivider)
            PhoneDraw.Fill(b, Rectangle.Intersect(new Rectangle(area.X + Margin + Inset, area.Y - 1, area.Width - (Margin + Inset) * 2, 2), this.Bounds), Theme.Quiet);
        this.DrawLines(b, entry.Lines, area.X + Margin + Inset, area.Center.Y - (entry.Lines.Length - 1) * LineHeight / 2);

        (Rectangle previous, Rectangle next) = GetStepButtons(area);
        foreach ((Rectangle button, Action? action, bool pointsLeft) in new[] { (previous, row.OnPrevious, true), (next, row.OnNext, false) })
        {
            // 더 바꿀 수 없는 쪽은 흐리게 보여준다
            bool isHovered = action is not null && button.Contains(Game1.getMouseX(), Game1.getMouseY());
            PhoneDraw.Panel(b, button, isHovered ? Color.Lerp(Theme.Quiet, Theme.Accent, 0.25f) : Theme.Quiet, Theme.IsPixel ? 12 : StepButtonSize / 2, this.Bounds);
            if (this.IsInside(button.Center.Y))
                PhoneDraw.Chevron(b, button.Center, action is null ? Theme.SubText * 0.35f : Theme.Text, pointsLeft);
        }
        if (this.IsInside(area.Center.Y))
            PhoneDraw.CenteredText(b, row.Detail!, (previous.Right + next.X) / 2, area.Center.Y, Theme.Text, maxWidth: StepValueWidth - 8, isBold: true);
    }

    private void DrawBubble(SpriteBatch b, Entry entry, Rectangle area)
    {
        PhoneRow row = entry.Row;
        bool isSent = row.Style == RowStyle.Sent;
        int iconWidth = row.ItemId is null ? 0 : IconSize + BubblePadding;
        int width = (int)entry.Lines.Max(line => PhoneDraw.GetTextWidth(line)) + iconWidth + BubblePadding * 2 + 4;
        int x = isSent ? area.Right - Margin - width : area.X + Margin + FaceSize + 8;
        var bubble = new Rectangle(x, area.Y + Gap / 2, width, area.Height - Gap);

        if (!isSent && row.Npc is not null)
            this.DrawIcon(b, row, area.X + Margin, bubble.Y + FaceSize / 2);
        PhoneDraw.Panel(b, bubble, isSent ? Theme.Sent : Color.White, 20, this.Bounds);
        if (row.ItemId is not null)
            this.DrawItem(b, row.ItemId, bubble.X + BubblePadding, bubble.Center.Y);
        this.DrawLines(b, entry.Lines, bubble.X + BubblePadding + 2 + iconWidth, bubble.Center.Y - entry.Lines.Length * LineHeight / 2 + LineHeight / 2);

        if (row.Detail is not null && this.IsInside(bubble.Bottom - LineHeight / 2))
        {
            int timeX = isSent ? bubble.X - 8 : bubble.Right + 8;
            PhoneDraw.Text(b, row.Detail, timeX, bubble.Bottom - LineHeight / 2, Theme.SubText, alignRight: isSent, SmallScale);
        }
    }

    private void DrawLines(SpriteBatch b, string[] lines, int x, int centerY, Color? color = null, float scale = 1f, bool isBold = false)
    {
        foreach (string line in lines)
        {
            if (this.IsInside(centerY))
                PhoneDraw.Text(b, line, x, centerY, color ?? Theme.Text, scale: scale, isBold: isBold);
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

    private static bool HasIcon(PhoneRow row)
    {
        return row.Npc is not null || row.ItemId is not null || row.CursorIcon is not null;
    }

    private static int GetIconWidth(PhoneRow row)
    {
        return row.Npc is not null ? FaceSize : IconSize;
    }

    /// <summary>주민 얼굴이나 물건, 커서 그림을 그린다.</summary>
    private void DrawIcon(SpriteBatch b, PhoneRow row, int x, int centerY)
    {
        if (row.Npc is not null)
        {
            var area = new Rectangle(x, centerY - FaceSize / 2, FaceSize, FaceSize);
            if (this.IsInside(centerY))
                PhoneDraw.Face(b, row.Npc, area, this.Bounds);
        }
        else if (row.ItemId is not null)
            this.DrawItem(b, row.ItemId, x, centerY);
        else if (this.IsInside(centerY))
            PhoneDraw.Sprite(b, Game1.mouseCursors, row.CursorIcon!.Value, new Point(x + IconSize / 2, centerY), IconSize);
    }

    private void DrawItem(SpriteBatch b, string itemId, int x, int centerY)
    {
        if (!this.IsInside(centerY))
            return;

        ParsedItemData data = ItemRegistry.GetDataOrErrorItem(itemId);
        PhoneDraw.Sprite(b, data.GetTexture(), data.GetSourceRect(), new Point(x + IconSize / 2, centerY), IconSize);
    }
}
