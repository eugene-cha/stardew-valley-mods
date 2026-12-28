using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;

namespace EugeneCha.GiftDelivery.Framework;

/// <summary>선택 화면에 보여줄 주민 한 명.</summary>
/// <param name="BlockReason">보낼 수 없는 이유. 보낼 수 있으면 <c>null</c>.</param>
/// <param name="Note">이름 아래에 보여줄 생일 안내.</param>
internal sealed record Recipient(NPC Npc, string? BlockReason, string? Note);

/// <summary>선물 받을 주민을 고르는 화면.</summary>
internal sealed class RecipientMenu : IClickableMenu
{
    private const int Columns = 5;
    private const int Rows = 3;
    private const int CellWidth = 172;
    private const int CellHeight = 164;
    private const int Padding = 32;
    private const int HeaderHeight = 64;
    private const int PreviousId = 1000;
    private const int NextId = 1001;

    private readonly string Title;
    private readonly List<Recipient> Recipients;
    private readonly Action<NPC> OnSelected;
    private readonly List<ClickableComponent> Cells = new();
    private ClickableTextureComponent PreviousButton = null!;
    private ClickableTextureComponent NextButton = null!;
    private int Page;
    private string? HoverText;

    private int PageCount => Math.Max(1, (this.Recipients.Count + Columns * Rows - 1) / (Columns * Rows));

    public RecipientMenu(string title, List<Recipient> recipients, Action<NPC> onSelected)
    {
        this.Title = title;
        this.Recipients = recipients;
        this.OnSelected = onSelected;
        this.UpdateLayout();
        if (Game1.options.SnappyMenus)
            this.snapToDefaultClickableComponent();
    }

    public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds)
    {
        this.UpdateLayout();
    }

    public override void snapToDefaultClickableComponent()
    {
        this.currentlySnappedComponent = this.getComponentWithID(0);
        this.snapCursorToCurrentSnappedComponent();
    }

    public override void receiveLeftClick(int x, int y, bool playSound = true)
    {
        if (this.PreviousButton.containsPoint(x, y))
            this.ChangePage(-1);
        else if (this.NextButton.containsPoint(x, y))
            this.ChangePage(1);
        else if (this.GetRecipientAt(x, y) is { } recipient)
        {
            if (recipient.BlockReason is not null)
            {
                Game1.playSound("cancel");
                return;
            }

            Game1.playSound("smallSelect");
            this.exitThisMenuNoSound();
            this.OnSelected(recipient.Npc);
        }
        else
            base.receiveLeftClick(x, y, playSound);
    }

    public override void receiveScrollWheelAction(int direction)
    {
        this.ChangePage(direction > 0 ? -1 : 1);
    }

    public override void performHoverAction(int x, int y)
    {
        base.performHoverAction(x, y);
        this.PreviousButton.tryHover(x, y);
        this.NextButton.tryHover(x, y);
        this.HoverText = this.GetRecipientAt(x, y)?.BlockReason;
    }

    public override void draw(SpriteBatch b)
    {
        b.Draw(Game1.fadeToBlackRect, Game1.graphics.GraphicsDevice.Viewport.Bounds, Color.Black * 0.5f);
        drawTextureBox(b, this.xPositionOnScreen, this.yPositionOnScreen, this.width, this.height, Color.White);
        string title = this.PageCount > 1 ? $"{this.Title} {this.Page + 1}/{this.PageCount}" : this.Title;
        DrawCentered(b, title, this.xPositionOnScreen + this.width / 2, this.yPositionOnScreen + Padding, this.width - Padding * 4 - 128, Game1.textColor);

        foreach (ClickableComponent cell in this.Cells)
        {
            if (this.GetRecipient(cell.myID) is not { } recipient)
                continue;

            bool enabled = recipient.BlockReason is null;
            if (enabled && cell.containsPoint(Game1.getMouseX(), Game1.getMouseY()))
                b.Draw(Game1.staminaRect, cell.bounds, Color.Wheat * 0.6f);

            float opacity = enabled ? 1f : 0.35f;
            int centerX = cell.bounds.Center.X;
            Rectangle source = recipient.Npc.getMugShotSourceRect();
            var portrait = new Vector2(centerX - source.Width * 2, cell.bounds.Y + 4);
            b.Draw(recipient.Npc.Sprite.Texture, portrait, source, Color.White * opacity, 0f, Vector2.Zero, 4f, SpriteEffects.None, 0.9f);

            int textWidth = cell.bounds.Width - 8;
            DrawCentered(b, recipient.Npc.displayName, centerX, cell.bounds.Y + 100, textWidth, Game1.textColor * opacity);
            if (recipient.Note is not null)
                DrawCentered(b, recipient.Note, centerX, cell.bounds.Y + 130, textWidth, Color.Crimson * opacity);
        }

        if (this.Page > 0)
            this.PreviousButton.draw(b);
        if (this.Page < this.PageCount - 1)
            this.NextButton.draw(b);

        base.draw(b);
        if (this.HoverText is not null)
            drawHoverText(b, this.HoverText, Game1.smallFont);
        this.drawMouse(b);
    }

    private void UpdateLayout()
    {
        int menuWidth = Columns * CellWidth + Padding * 2;
        int menuHeight = Rows * CellHeight + HeaderHeight + Padding * 2;
        Vector2 position = Utility.getTopLeftPositionForCenteringOnScreen(menuWidth, menuHeight);
        this.initialize((int)position.X, (int)position.Y, menuWidth, menuHeight, showUpperRightCloseButton: true);

        this.Cells.Clear();
        for (int i = 0; i < Columns * Rows; i++)
        {
            int column = i % Columns;
            int row = i / Columns;
            var bounds = new Rectangle(
                this.xPositionOnScreen + Padding + column * CellWidth,
                this.yPositionOnScreen + Padding + HeaderHeight + row * CellHeight,
                CellWidth,
                CellHeight
            );
            this.Cells.Add(new ClickableComponent(bounds, $"cell{i}")
            {
                myID = i,
                leftNeighborID = column > 0 ? i - 1 : -1,
                rightNeighborID = column < Columns - 1 ? i + 1 : -1,
                upNeighborID = row > 0 ? i - Columns : (column < Columns / 2 ? PreviousId : NextId),
                downNeighborID = row < Rows - 1 ? i + Columns : -1
            });
        }

        // 화살표는 창 안쪽에 둔다. 창 바깥 클릭은 다른 모드가 가로챌 수 있다.
        int arrowY = this.yPositionOnScreen + Padding - 8;
        this.PreviousButton = new ClickableTextureComponent(new Rectangle(this.xPositionOnScreen + Padding, arrowY, 48, 44), Game1.mouseCursors, new Rectangle(352, 495, 12, 11), 4f)
        {
            myID = PreviousId,
            rightNeighborID = NextId,
            downNeighborID = 0
        };
        this.NextButton = new ClickableTextureComponent(new Rectangle(this.xPositionOnScreen + this.width - Padding - 64, arrowY, 48, 44), Game1.mouseCursors, new Rectangle(365, 495, 12, 11), 4f)
        {
            myID = NextId,
            leftNeighborID = PreviousId,
            rightNeighborID = upperRightCloseButton_ID,
            downNeighborID = Columns - 1
        };

        this.allClickableComponents = new List<ClickableComponent>(this.Cells) { this.PreviousButton, this.NextButton };
        if (this.upperRightCloseButton is not null)
        {
            this.upperRightCloseButton.myID = upperRightCloseButton_ID;
            this.upperRightCloseButton.downNeighborID = Columns - 1;
            this.upperRightCloseButton.leftNeighborID = NextId;
            this.allClickableComponents.Add(this.upperRightCloseButton);
        }
    }

    private void ChangePage(int change)
    {
        int page = Math.Clamp(this.Page + change, 0, this.PageCount - 1);
        if (page == this.Page)
            return;

        this.Page = page;
        this.HoverText = null;
        Game1.playSound("shwip");
    }

    private Recipient? GetRecipientAt(int x, int y)
    {
        ClickableComponent? cell = this.Cells.Find(p => p.containsPoint(x, y));
        return cell is null ? null : this.GetRecipient(cell.myID);
    }

    private Recipient? GetRecipient(int cell)
    {
        return this.Recipients.ElementAtOrDefault(this.Page * Columns * Rows + cell);
    }

    /// <summary>글자를 가운데 정렬하고, 폭을 넘으면 줄여서 그린다.</summary>
    private static void DrawCentered(SpriteBatch b, string text, int centerX, int y, int maxWidth, Color color)
    {
        Vector2 size = Game1.smallFont.MeasureString(text);
        float scale = Math.Min(1f, maxWidth / size.X);
        b.DrawString(Game1.smallFont, text, new Vector2(centerX - size.X * scale / 2, y), color, 0f, Vector2.Zero, scale, SpriteEffects.None, 1f);
    }
}
