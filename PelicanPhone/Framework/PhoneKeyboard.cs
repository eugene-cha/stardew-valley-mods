using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>글을 쓰는 줄이 있는 화면에서 키보드를 받는다. 게임의 글 상자에 글을 받고, 그리는 일은 목록이 한다.</summary>
internal sealed class PhoneKeyboard
{
    private TextBox? Box;
    private PhoneRow? Row;

    /// <summary>글을 쓰는 중인지. 이때는 글자 키가 단축키로 쓰이지 않아야 한다.</summary>
    public bool IsTyping => this.Row is not null;

    /// <summary>화면이 바뀌면 부른다. 글을 쓰는 줄이 있으면 키보드를 받고, 없으면 놓는다.</summary>
    /// <param name="row">글을 쓰는 줄.</param>
    public void Follow(PhoneRow? row)
    {
        this.Row = row;
        if (row is null)
        {
            if (this.Box is not null)
                this.Box.Selected = false;
            this.Box = null;
        }
        else if (this.Box is null)
        {
            this.Box = new TextBox(Game1.content.Load<Texture2D>("LooseSprites\\textBox"), null, Game1.smallFont, Game1.textColor)
            {
                limitWidth = false,
                textLimit = row.MaxLength,
                Text = row.TypedText,
                Selected = true
            };
        }
    }

    /// <summary>글을 쓰는 줄을 눌렀을 때 부른다. 게임패드이면 화면 키보드를 연다.</summary>
    public void Select()
    {
        if (this.Box is null)
            return;
        this.Box.Selected = true;
        if (Game1.options.gamepadControls && !Game1.lastCursorMotionWasMouse)
            Game1.showTextEntry(this.Box);
    }

    /// <summary>그사이 바뀐 글을 알린다. 게임 글꼴에 없는 글자는 <c>*</c>로 보이므로 뺀다.</summary>
    public void Update()
    {
        if (this.Box is null || this.Row is null || this.Box.Text == this.Row.TypedText)
            return;

        string text = string.Concat(this.Box.Text.Where(Game1.smallFont.Characters.Contains));
        if (text.Length > this.Row.MaxLength)
            text = text[..this.Row.MaxLength];
        if (text != this.Box.Text)
            this.Box.Text = text;
        if (text != this.Row.TypedText)
            this.Row.OnTyped!(text);
    }
}
