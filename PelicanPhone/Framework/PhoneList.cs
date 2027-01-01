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
    private const int Inset = 16;

    private const int Gap = 10;
    private const int CardGap = 16;
    private const int CardPadding = 10;
    private const int TopPadding = 10;
    private const int MinRowHeight = 60;
    private const int DateHeight = 36;
    private const int IconSize = 40;
    private const int FaceSize = 54;
    private const int BubblePadding = 18;
    private const int BubbleTextWidth = 284;

    /// <summary>말풍선과 시각 사이.</summary>
    private const int TimeGap = 8;

    private const int PhotoGap = 6;
    private const int IconRowHeight = 84;
    private const int PillHeight = 44;
    private const int PillIconSize = 28;
    private const int StepButtonSize = 48;
    private const int StepValueWidth = 148;
    private const int CellsPerRow = 7;
    private const int ThumbnailsPerRow = 3;
    private const int HeartWidth = 26;

    /// <summary>스크롤한 뒤 막대를 보여주는 시간(밀리초).</summary>
    private const int ScrollBarTime = 1200;

    private static readonly Rectangle HeartIcon = new(211, 428, 7, 6);

    /// <param name="Width">옆으로 늘어놓은 버튼의 폭. 0이면 목록의 폭을 다 쓴다.</param>
    /// <param name="Card">줄이 들어 있는 카드의 번호. 카드 밖이면 -1.</param>
    /// <param name="HasDivider">위의 줄과 선으로 나눌지.</param>
    /// <param name="ColorIndex">돌아가며 쓰는 색의 번호.</param>
    private readonly record struct Entry(PhoneRow Row, string[] Lines, string SubText, int Y, int Height, int X = 0, int Width = 0, int Card = -1, bool HasDivider = false, int ColorIndex = 0);

    private readonly List<Entry> Entries = new();
    private readonly List<(int Y, int Height, Color Color)> Cards = new();

    /// <summary>맨 위에서 내려온 거리.</summary>
    public int Scroll { get; private set; }

    private long ScrolledAt = -ScrollBarTime;

    /// <summary>모든 줄의 높이.</summary>
    public int ContentHeight { get; private set; }

    /// <summary>맨 아래 줄과 끝 사이. 홈 막대가 덮는 만큼 비운다.</summary>
    public int BottomPadding { get; init; }

    /// <summary>목록이 보이는 자리.</summary>
    public Rectangle Bounds { get; private set; }

    /// <summary>맨 아래까지 내려왔는지.</summary>
    public bool IsAtEnd => this.Scroll >= this.MaxScroll;

    private int MaxScroll => Math.Max(0, this.ContentHeight - this.Bounds.Height);

    private static PhoneTheme Theme => PhoneTheme.Current;
    private static float SmallScale => Theme.IsPixel ? 0.75f : 0.83f;
    private static float BodyScale => Theme.IsPixel ? 0.85f : 1f;
    private static float PillScale => Theme.IsPixel ? 1f : 0.87f;
    private static int ButtonMargin => Theme.IsPixel ? Margin : Margin + 2;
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
            y += CardGap;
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
            else if (row.Style is not (RowStyle.Photo or RowStyle.Pill))
                CloseCard();

            // 이어지는 버튼은 자리가 있으면 바로 앞 버튼의 옆에 놓는다
            (int left, int buttonWidth) = this.GetButtonPlace(rows, i);
            if (row.Style is RowStyle.Pill or RowStyle.Action or RowStyle.Cell or RowStyle.Thumbnail && previous?.Style == row.Style && this.Entries[^1].X < left)
                y = this.Entries[^1].Y;

            Entry entry = this.Arrange(row, y) with
            {
                X = left,
                Width = buttonWidth,
                Card = cardY < 0 ? -1 : this.Cards.Count - 1,
                HasDivider = !Theme.IsPixel && row.Style is RowStyle.Normal or RowStyle.Stepper && previous?.Style is RowStyle.Normal or RowStyle.Stepper,
                ColorIndex = row.Style == RowStyle.Choice ? choices++ : 0
            };
            this.Entries.Add(entry);
            y += entry.Height;
        }
        CloseCard();
        this.ContentHeight = y + this.BottomPadding;
        this.Scroll = scrollToEnd ? this.MaxScroll : 0;
    }

    public void ScrollBy(int amount)
    {
        this.Scroll = Math.Clamp(this.Scroll + amount, 0, this.MaxScroll);
        this.ScrolledAt = Environment.TickCount64;
    }

    public void ScrollTo(int scroll)
    {
        this.Scroll = Math.Clamp(scroll, 0, this.MaxScroll);
    }

    /// <summary>격자에서 그 사진이 보이지 않으면 가운데에 오게 한다.</summary>
    public void ShowPhoto(Photo photo)
    {
        Entry entry = this.Entries.Find(entry => entry.Row?.Photo == photo);
        if (entry.Row is not null && (entry.Y < this.Scroll || entry.Y + entry.Height > this.Scroll + this.Bounds.Height - this.BottomPadding))
            this.ScrollTo(entry.Y - (this.Bounds.Height - entry.Height) / 2);
    }

    public PhoneRow? GetRowAt(int x, int y)
    {
        return this.GetEntryAt(x, y).Row;
    }

    /// <summary>그 자리를 누르면 할 일.</summary>
    public Action? GetActionAt(int x, int y)
    {
        Entry entry = this.GetEntryAt(x, y);
        // 답 고르기와 카드 밖의 제목은 오른쪽의 글만 눌린다
        if ((entry.Row?.Style == RowStyle.ReplyTitle || entry.Row?.Style == RowStyle.Header && entry.Card < 0) && x < this.Bounds.Center.X)
            return null;
        if (entry.Row is { Style: RowStyle.Photo, OnClick: null } photo)
            return x < this.Bounds.Center.X ? photo.OnPrevious : photo.OnNext;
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
                case RowStyle.Thumbnail:
                    this.DrawThumbnail(b, row, area, isHovered);
                    break;
                case RowStyle.Button:
                    this.DrawButton(b, row, area, Theme.Accent, Color.White, isHovered);
                    break;
                case RowStyle.Choice:
                    this.DrawButton(b, row, area, Theme.ChoiceColors[entry.ColorIndex % Theme.ChoiceColors.Length], Theme.Text, isHovered);
                    break;
                case RowStyle.Pill:
                    this.DrawPill(b, entry, area, isHovered);
                    break;
                case RowStyle.Action:
                    this.DrawAction(b, row, area, isHovered);
                    break;
                case RowStyle.Cell:
                    this.DrawCell(b, row, area, isHovered);
                    break;
                case RowStyle.ReplyTitle:
                    PhoneDraw.Text(b, row.Text, area.X + Margin + 8, area.Y + 22, Theme.SubText, scale: 0.9f);
                    int textX = area.Right - Margin - 14 - (int)PhoneDraw.GetTextWidth(row.Detail!, 0.9f);
                    Color titleColor = isHovered && Game1.getMouseX() > area.Center.X ? Theme.Accent : Theme.Text;
                    PhoneDraw.Text(b, row.Detail!, textX, area.Y + 22, titleColor, scale: 0.9f);
                    PhoneDraw.RefreshIcon(b, new Point(textX - 19, area.Y + 22), titleColor);
                    break;
                case RowStyle.Stepper:
                    this.DrawStepper(b, entry, area);
                    break;
                case RowStyle.Header when entry.Card < 0:
                    this.DrawLines(b, entry.Lines, area.X + Margin + 4, area.Center.Y - (entry.Lines.Length - 1) * LineHeight / 2, Theme.SubText);
                    if (row.Detail is not null && this.IsInside(area.Center.Y))
                        PhoneDraw.Text(b, row.Detail, area.Right - Margin - 8, area.Center.Y, row.OnClick is null ? Theme.SubText : isHovered && Game1.getMouseX() > area.Center.X ? Theme.Accent : Theme.Text, alignRight: true, scale: 0.9f);
                    break;
                default:
                    this.DrawRow(b, entry, area, isHovered);
                    break;
            }
        }

        if (this.MaxScroll > 0 && Environment.TickCount64 - this.ScrolledAt < ScrollBarTime)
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
        return this.Entries.Find(entry => contentY >= entry.Y && contentY < entry.Y + entry.Height && (entry.Width == 0 || x - this.Bounds.X >= entry.X && x - this.Bounds.X < entry.X + entry.Width));
    }

    private Rectangle GetArea(Entry entry)
    {
        return new Rectangle(this.Bounds.X + entry.X, this.Bounds.Y + entry.Y - this.Scroll, entry.Width > 0 ? entry.Width : this.Bounds.Width, entry.Height);
    }

    /// <summary>옆으로 늘어놓는 버튼의 왼쪽과 폭. 다른 줄은 둘 다 0이다.</summary>
    private (int X, int Width) GetButtonPlace(List<PhoneRow> rows, int index)
    {
        PhoneRow row = rows[index];
        if (row.Style == RowStyle.Action)
        {
            int first = index, last = index;
            while (first > 0 && rows[first - 1].Style == RowStyle.Action)
                first--;
            while (last < rows.Count - 1 && rows[last + 1].Style == RowStyle.Action)
                last++;
            int count = last - first + 1;
            int actionWidth = (this.Bounds.Width - ButtonMargin * 2 - Gap * (count - 1)) / count;
            return (ButtonMargin + (actionWidth + Gap) * (index - first), actionWidth);
        }
        if (row.Style == RowStyle.Cell)
        {
            int first = rows.FindIndex(other => other.Style == RowStyle.Cell);
            int cellWidth = (this.Bounds.Width - ButtonMargin * 2 - Gap * (CellsPerRow - 1)) / CellsPerRow;
            return (ButtonMargin + (cellWidth + Gap) * ((index - first) % CellsPerRow), cellWidth);
        }
        if (row.Style == RowStyle.Thumbnail)
        {
            int size = Photo.GetImageArea(0, 0, Photo.ThumbnailUnit).Width;
            int left = (this.Bounds.Width - size * ThumbnailsPerRow - Gap * (ThumbnailsPerRow - 1)) / 2;
            int next = index > 0 && rows[index - 1].Style == RowStyle.Thumbnail ? this.Entries[^1].X + size + Gap : left;
            return (next + size > this.Bounds.Width - left ? left : next, size);
        }
        if (row.Style != RowStyle.Pill)
            return (0, 0);

        int width = row.PillIcon != PillIcon.None ? PillHeight : (int)PhoneDraw.GetTextWidth(row.Text, PillScale) + 36 + (row.CursorIcon is null ? 0 : PillIconSize + Gap);
        int x = Margin + Inset;
        if (index > 0 && rows[index - 1].Style == RowStyle.Pill)
        {
            Entry previous = this.Entries[^1];
            if (previous.X + previous.Width + Gap + width <= this.Bounds.Width - Margin - Inset)
                x = previous.X + previous.Width + Gap;
        }
        return (x, width);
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
                return new Entry(row, Array.Empty<string>(), "", y, Photo.GetImageArea(0, 0, 2).Height + PhotoGap);
            case RowStyle.Thumbnail:
                return new Entry(row, Array.Empty<string>(), "", y, Photo.GetImageArea(0, 0, Photo.ThumbnailUnit).Height + Gap);
            case RowStyle.Button or RowStyle.Choice or RowStyle.Action or RowStyle.Cell:
                return new Entry(row, Array.Empty<string>(), "", y, ButtonHeight + Gap);
            case RowStyle.Pill:
                return new Entry(row, Array.Empty<string>(), "", y, PillHeight + 8);
            case RowStyle.ReplyTitle:
                return new Entry(row, Array.Empty<string>(), "", y, PillHeight + Gap);
            case RowStyle.Stepper:
                return new Entry(row, PhoneDraw.Wrap(row.Text, width - StepValueWidth - StepButtonSize * 2), "", y, Math.Max(72, LineHeight * 2));
            case RowStyle.Received or RowStyle.Sent:
                // 글자가 크면 시각이 들어갈 만큼 말풍선을 좁힌다
                int timeWidth = row.Detail is null ? 0 : (int)PhoneDraw.GetTextWidth(row.Detail, SmallScale) + TimeGap;
                int textWidth = Math.Min(BubbleTextWidth, this.Bounds.Width - (Margin + 2 + BubblePadding) * 2 - timeWidth);
                string[] bubbleLines = PhoneDraw.Wrap(row.Text, textWidth - (row.ItemId is null ? 0 : IconSize + 12));
                int textHeight = Math.Max(row.ItemId is null ? 0 : IconSize, bubbleLines.Length * LineHeight);
                return new Entry(row, bubbleLines, "", y, textHeight + 24 + Gap);
        }

        if (row.Photo is not null)
            width -= Photo.Width + Gap;
        else if (HasIcon(row))
            width -= GetIconWidth(row) + 12;
        if (row.Detail is not null)
            width -= GetDetailWidth(row) + Gap;

        float scale = GetScale(row);
        string[] lines = PhoneDraw.Wrap(row.Text, width, scale);
        // 사진 아래의 본문처럼 글만 있는 줄은 위아래를 더 띄우지 않는다
        int height = Math.Max(row.IsSmall && !HasIcon(row) ? 0 : row.Style == RowStyle.Header && row.Npc is not null ? FaceSize + 12 : MinRowHeight, lines.Length * PhoneDraw.GetLineHeight(scale) + (row.SubText is null ? 0 : PhoneDraw.GetLineHeight(SmallScale)) + (row.Style == RowStyle.Header ? 4 : 16));
        if (row.Photo is not null)
            height = Math.Max(height, Photo.Height + 12);
        if (row.DetailIcon is not null)
            height = Math.Max(height, IconRowHeight);
        return new Entry(row, lines, PhoneDraw.Shorten((row.SubText ?? "").Replace('\n', ' '), width - GetHeartsWidth(row), SmallScale), y, height);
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
            textX += GetIconWidth(row) + 12;
        }

        float scale = GetScale(row);
        int lineHeight = PhoneDraw.GetLineHeight(scale);
        int subHeight = row.SubText is null ? 0 : PhoneDraw.GetLineHeight(SmallScale);
        int textHeight = entry.Lines.Length * lineHeight + subHeight;
        bool isHint = row.OnTyped is not null && row.TypedText == "";
        int firstLineY = area.Center.Y - textHeight / 2 + lineHeight / 2;
        this.DrawLines(b, entry.Lines, textX, firstLineY, isHint ? Theme.SubText : null, scale, row.Style == RowStyle.Header);
        if (row.OnTyped is not null)
            this.DrawCaret(b, textX + (isHint ? 0 : (int)PhoneDraw.GetTextWidth(entry.Lines[^1], scale) + 2), isHint ? firstLineY : firstLineY + (entry.Lines.Length - 1) * lineHeight, lineHeight);
        if (row.SubText is not null)
        {
            int lineY = area.Center.Y + textHeight / 2 - subHeight / 2;
            int subTextX = textX + GetHeartsWidth(row);
            for (int i = 0; i < row.Hearts; i++)
            {
                if (this.IsInside(lineY))
                    PhoneDraw.Sprite(b, Game1.mouseCursors, HeartIcon, new Point(textX + 11, lineY), 21);
                textX += HeartWidth;
            }
            this.DrawLines(b, new[] { entry.SubText }, subTextX, lineY, Theme.SubText, SmallScale);
        }
        if (row.Detail is null || !this.IsInside(area.Center.Y))
            return;
        if (row.DetailIcon is { } icon)
            DrawLabeledIcon(b, icon, row.Detail, content.Right - GetDetailWidth(row) / 2, area.Center.Y - 18, area.Center.Y + 22, 32, row.IsFaded ? 0.35f : 1f);
        else
            PhoneDraw.Text(b, row.Detail, content.Right, area.Center.Y, Theme.SubText, alignRight: true, scale: PillScale);
    }

    /// <summary>글을 쓸 자리에 깜빡이는 막대를 그린다.</summary>
    private void DrawCaret(SpriteBatch b, int x, int centerY, int lineHeight)
    {
        if (Environment.TickCount64 % 1000 < 500 && this.IsInside(centerY))
            PhoneDraw.Fill(b, new Rectangle(x, centerY - lineHeight * 2 / 5, 3, lineHeight * 4 / 5), Theme.Accent);
    }

    private void DrawPhoto(SpriteBatch b, Entry entry, Rectangle area)
    {
        // 테두리를 바탕색으로 그려 사진만 보이게 한다. 위쪽 테두리는 윗줄의 글을 덮지 않을 만큼만 그린다.
        Color background = this.GetBackground(entry);
        var frame = new Rectangle(area.Center.X - Photo.Width, area.Y + PhotoGap - Photo.Border * 2, Photo.Width * 2, Photo.Height * 2);
        entry.Row.Photo?.Draw(b, frame.X, frame.Y, 2, Rectangle.Intersect(new Rectangle(area.X, area.Y, area.Width, frame.Bottom - area.Y), this.Bounds), background);
        Rectangle image = Photo.GetImageArea(frame.X, frame.Y, 2);
        if (!Theme.IsPixel)
            PhoneDraw.CornerMask(b, image, background, 16, this.Bounds);
        if (!this.IsInside(image.Center.Y))
            return;

        // 앞뒤 사진으로 넘기는 버튼. 사진의 왼쪽 반과 오른쪽 반 어디를 눌러도 넘어간다.
        int mouseX = Game1.getMouseX();
        foreach ((Action? action, bool pointsLeft) in new[] { (entry.Row.OnPrevious, true), (entry.Row.OnNext, false) })
        {
            if (action is null)
                continue;
            bool isHovered = image.Contains(mouseX, Game1.getMouseY()) && mouseX < image.Center.X == pointsLeft;
            var button = new Rectangle(pointsLeft ? image.X + 10 : image.Right - 10 - StepButtonSize, image.Center.Y - StepButtonSize / 2, StepButtonSize, StepButtonSize);
            PhoneDraw.Panel(b, button, Color.White * (isHovered ? 0.95f : 0.7f), Theme.IsPixel ? 12 : StepButtonSize / 2);
            PhoneDraw.Chevron(b, button.Center, Theme.Text, pointsLeft);
        }
    }

    private void DrawThumbnail(SpriteBatch b, PhoneRow row, Rectangle area, bool isHovered)
    {
        Rectangle image = Photo.GetImageArea(0, 0, Photo.ThumbnailUnit);
        row.Photo!.Draw(b, area.X - image.X, area.Y - image.Y, Photo.ThumbnailUnit, this.Bounds, Theme.Screen);
        image = new Rectangle(area.X, area.Y, image.Width, image.Height);
        if (isHovered || row.IsHighlighted)
            PhoneDraw.Fill(b, Rectangle.Intersect(image, this.Bounds), Color.White * (row.IsHighlighted ? 0.45f : 0.2f));
        PhoneDraw.CornerMask(b, image, Theme.Screen, 12, this.Bounds);
        // 지우려고 고른 사진에는 체크를 붙인다
        var check = new Rectangle(image.Right - 38, image.Bottom - 38, 32, 32);
        if (row.IsHighlighted && this.IsInside(check.Center.Y))
        {
            PhoneDraw.Panel(b, check, Theme.Accent, Theme.IsPixel ? 12 : 16, this.Bounds);
            PhoneDraw.PillIcon(b, PillIcon.Saved, check.Center, Color.White);
        }
    }

    /// <summary>오른쪽에 보여줄 말의 폭.</summary>
    private static int GetDetailWidth(PhoneRow row)
    {
        return (int)PhoneDraw.GetTextWidth(row.Detail!, row.DetailIcon is null ? PillScale : SmallScale);
    }

    private static void DrawLabeledIcon(SpriteBatch b, Rectangle icon, string label, int centerX, int iconY, int labelY, int size, float opacity)
    {
        PhoneDraw.Sprite(b, Game1.mouseCursors, icon, new Point(centerX, iconY), size, opacity);
        PhoneDraw.CenteredText(b, label, centerX, labelY, Theme.SubText * opacity, SmallScale);
    }

    private void DrawPill(SpriteBatch b, Entry entry, Rectangle area, bool isHovered)
    {
        PhoneRow row = entry.Row;
        var pill = new Rectangle(area.X, area.Y + 2, area.Width, PillHeight);
        // 켜진 버튼: 좋아요는 분홍색, 아이콘이 없는 나눠 보기는 강조색
        bool isChosen = row.IsHighlighted && row.CursorIcon is null;
        Color color = isChosen ? Theme.Accent : row.IsHighlighted ? Theme.Liked : entry.Card < 0 ? Color.White : Theme.Quiet;
        PhoneDraw.Panel(b, pill, isHovered && row.OnClick is not null ? Color.Lerp(color, Theme.Accent, 0.12f) : color, Theme.IsPixel ? 12 : PillHeight / 2, this.Bounds);
        if (!this.IsInside(pill.Center.Y))
            return;
        Color textColor = isChosen ? Color.White : Theme.Text;
        if (row.PillIcon != PillIcon.None)
        {
            PhoneDraw.PillIcon(b, row.PillIcon, pill.Center, textColor);
            return;
        }
        int x = pill.X + 18;
        if (row.CursorIcon is { } icon)
        {
            PhoneDraw.Sprite(b, Game1.mouseCursors, icon, new Point(x + PillIconSize / 2, pill.Center.Y), PillIconSize);
            x += PillIconSize + Gap;
        }
        PhoneDraw.Text(b, row.Text, x, pill.Center.Y, textColor, scale: PillScale);
    }

    private void DrawAction(SpriteBatch b, PhoneRow row, Rectangle area, bool isHovered)
    {
        var button = new Rectangle(area.X, area.Y, area.Width, ButtonHeight);
        PhoneDraw.Panel(b, button, isHovered ? Color.Lerp(Theme.Action, Color.White, 0.3f) : Theme.Action, Theme.IsPixel ? 20 : ButtonHeight / 2, this.Bounds);
        if (!this.IsInside(button.Center.Y))
            return;
        const int iconWidth = 42;
        int textWidth = Math.Min((int)PhoneDraw.GetTextWidth(row.Text), button.Width - iconWidth - Inset * 2);
        int x = button.Center.X - (iconWidth + textWidth) / 2;
        if (row.HasRefreshIcon)
            PhoneDraw.RefreshIcon(b, new Point(x + 16, button.Center.Y), Theme.ActionText);
        else
            PhoneDraw.Sprite(b, Game1.mouseCursors, row.CursorIcon!.Value, new Point(x + 16, button.Center.Y), 32);
        PhoneDraw.Text(b, row.Text, x + iconWidth, button.Center.Y, Theme.ActionText, maxWidth: textWidth);
    }

    private void DrawCell(SpriteBatch b, PhoneRow row, Rectangle area, bool isHovered)
    {
        var cell = new Rectangle(area.X, area.Y, area.Width, ButtonHeight);
        Color color = row.IsHighlighted ? Theme.Accent : isHovered ? Color.Lerp(Color.White, Theme.Accent, 0.12f) : Color.White;
        PhoneDraw.Panel(b, cell, color, 14, this.Bounds);
        if (this.IsInside(cell.Center.Y))
            PhoneDraw.CenteredText(b, row.Text, cell.Center.X, cell.Center.Y, row.IsHighlighted ? Color.White : Theme.Text, maxWidth: cell.Width - 8);
    }

    private void DrawButton(SpriteBatch b, PhoneRow row, Rectangle area, Color color, Color textColor, bool isHovered)
    {
        var button = new Rectangle(area.X + ButtonMargin, area.Y, area.Width - ButtonMargin * 2, ButtonHeight);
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
        int iconWidth = row.ItemId is null ? 0 : IconSize + 12;
        int width = (int)entry.Lines.Max(line => PhoneDraw.GetTextWidth(line)) + iconWidth + BubblePadding * 2;
        var bubble = new Rectangle(isSent ? area.Right - Margin - 2 - width : area.X + Margin + 2, area.Y + Gap / 2, width, area.Height - Gap);
        PhoneDraw.Panel(b, bubble, isSent ? Theme.Sent : Color.White, 20, this.Bounds);
        if (row.ItemId is not null)
            this.DrawItem(b, row.ItemId, bubble.X + BubblePadding, bubble.Center.Y);
        this.DrawLines(b, entry.Lines, bubble.X + BubblePadding + iconWidth, bubble.Center.Y - entry.Lines.Length * LineHeight / 2 + LineHeight / 2);

        int timeY = bubble.Bottom - PhoneDraw.GetLineHeight(SmallScale) / 2 - 2;
        if (row.Detail is not null && this.IsInside(timeY))
            PhoneDraw.Text(b, row.Detail, isSent ? bubble.X - TimeGap : bubble.Right + TimeGap, timeY, Theme.SubText, alignRight: isSent, scale: SmallScale);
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

    /// <summary>글이나 아이콘이 휴대폰 밖으로 삐져나가지 않는 자리인지. 조금 걸친 것은 제목 막대와 휴대폰의 테두리가 덮는다.</summary>
    private bool IsInside(int centerY)
    {
        return centerY > this.Bounds.Y - IconSize / 2 && centerY < this.Bounds.Bottom - IconSize / 4;
    }

    private static float GetScale(PhoneRow row)
    {
        return row.IsSmall ? BodyScale : row.Style == RowStyle.Header && row.Npc is not null && !Theme.IsPixel ? 1.09f : 1f;
    }

    private static bool HasIcon(PhoneRow row)
    {
        return row.Npc is not null || row.ItemId is not null || row.CursorIcon is not null;
    }

    /// <summary>작은 글 앞의 하트가 차지하는 폭.</summary>
    private static int GetHeartsWidth(PhoneRow row)
    {
        return row.Hearts > 0 ? row.Hearts * HeartWidth + 6 : 0;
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
