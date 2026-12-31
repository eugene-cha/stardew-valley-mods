using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>게임 화면을 찍는 카메라. 휴대폰이 그려지기 전의 화면을 읽으므로 휴대폰은 찍히지 않는다.</summary>
internal sealed class Camera
{
    /// <summary>게임 그림의 한 픽셀은 화면에서 네 픽셀이다.</summary>
    private const int PixelSize = 4;

    /// <summary>저장하는 그림의 크기. 배경화면으로 쓸 수 있게 세로로 길다.</summary>
    private const int ImageWidth = 160;
    private const int ImageHeight = 274;

    /// <summary>배경화면에서 앱 아이콘에 가리지 않도록 찍는 대상을 두는 높이.</summary>
    private const int FocusHeight = 215;

    /// <summary>플레이어의 포즈: 번역 키, 게임의 농부 그림 번호, 보는 방향.</summary>
    private static readonly (string Id, int Frame, int Direction)[] Poses =
    {
        ("stand", 0, Game1.down),
        ("wave", 3, Game1.down),
        ("smile", 102, Game1.down),
        ("cheer", 57, Game1.down),
        ("surprise", 94, Game1.down),
        ("harp", 98, Game1.down),
        ("crouch", 95, Game1.down),
        ("side", 6, Game1.right),
        ("back", 12, Game1.up)
    };

    private int PoseIndex;

    /// <summary>지금 포즈의 번역 키.</summary>
    public string Pose => Poses[this.PoseIndex].Id;

    /// <summary>말을 타거나 앉아 있거나 물에 있으면 그 모습 그대로 찍는다.</summary>
    public static bool CanPose => !Game1.player.isRidingHorse() && !Game1.player.IsSitting() && !Game1.player.swimming.Value && !Game1.player.bathingClothes.Value;

    private Color[] Pixels = Array.Empty<Color>();
    private Point Size;
    private Texture2D? View;
    private int FramesToWait;
    private bool FocusNext;

    /// <summary>찍을 곳의 가운데 (게임 그림의 픽셀 단위).</summary>
    private Point Focus;

    /// <summary>화면에 보이는 주민과 위치.</summary>
    private readonly List<(string Name, Point Position)> People = new();

    /// <summary>찍을 화면을 읽었는지.</summary>
    public bool IsReady => this.View is not null;

    /// <summary>플레이어가 카메라를 보고 서게 한 뒤 화면을 새로 읽는다.</summary>
    public void Start()
    {
        this.View?.Dispose();
        this.View = null;
        this.PoseIndex = 0;
        this.FocusNext = true;
        // 돌아선 모습이 그려진 다음 화면을 읽는다
        this.FramesToWait = 2;
    }

    /// <summary>포즈를 바꾼다. 새 모습을 읽을 때까지는 앞의 모습을 보여준다.</summary>
    public void ChangePose(int step)
    {
        this.PoseIndex = (this.PoseIndex + step + Poses.Length) % Poses.Length;
        this.FramesToWait = 2;
    }

    /// <summary>게임 화면을 그리기 직전에 호출한다. 멀티플레이에서는 그사이에도 자세가 풀리므로 그릴 때마다 정한다.</summary>
    public void OnWorldDrawing()
    {
        if (this.FramesToWait > 0 && CanPose)
            SetPose(Poses[this.PoseIndex].Frame, Poses[this.PoseIndex].Direction);
    }

    private static void SetPose(int frame, int direction)
    {
        Game1.player.faceDirection(direction);
        Game1.player.FarmerSprite.setCurrentSingleFrame(frame);
    }

    /// <summary>게임 화면을 다 그린 뒤 호출한다.</summary>
    public void OnWorldDrawn(SpriteBatch b)
    {
        if (this.FramesToWait == 0 || --this.FramesToWait > 0)
            return;

        // 아직 그려지지 않은 그림을 모두 그리게 한 뒤 읽는다
        b.End();
        this.ReadScreen(b.GraphicsDevice);
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);

        if (CanPose)
            SetPose(Poses[0].Frame, Poses[0].Direction);

        // 포즈만 바꿨으면 고른 곳을 그대로 찍는다
        if (this.FocusNext)
            this.Focus = GetCenter(Game1.player);
        this.FocusNext = false;
        this.People.Clear();
        foreach (NPC npc in Game1.currentLocation.characters)
        {
            if (npc.IsVillager && !npc.IsInvisible)
                this.People.Add((npc.Name, GetCenter(npc)));
        }
    }

    /// <summary>미리보기의 한 곳을 눌러 그곳을 가운데로 옮긴다.</summary>
    /// <param name="offsetX">미리보기 가운데에서 떨어진 거리 (게임 그림의 픽셀 단위).</param>
    public void MoveFocus(int offsetX, int offsetY)
    {
        Rectangle frame = Photo.GetFrame(this.Focus, this.Size);
        this.Focus = new Point(frame.Center.X + offsetX, frame.Center.Y + offsetY);
    }

    /// <summary>찍힐 모습을 미리 보여준다.</summary>
    public void DrawPreview(SpriteBatch b, Rectangle area)
    {
        if (this.View is not null)
            PhoneDraw.Pixels(b, this.View, Photo.GetFrame(this.Focus, this.Size), area.X, area.Y, 3, area);
    }

    /// <summary>사진을 찍어 파일로 남긴다. 저장하지 못하면 <c>null</c>.</summary>
    public Photo? Take()
    {
        Rectangle frame = Photo.GetFrame(this.Focus, this.Size);
        Point focus = frame.Center;
        int width = Math.Min(ImageWidth, this.Size.X);
        int height = Math.Min(ImageHeight, this.Size.Y);
        int left = Math.Clamp(focus.X - width / 2, 0, this.Size.X - width);
        int top = Math.Clamp(focus.Y - FocusHeight, 0, this.Size.Y - height);

        var image = new Color[width * height];
        for (int y = 0; y < height; y++)
            Array.Copy(this.Pixels, (top + y) * this.Size.X + left, image, y * width, width);

        if (PhotoFiles.Save(image, width, height) is not { } file)
            return null;
        return new Photo
        {
            Kind = Photo.Scene.Camera,
            File = file,
            FocusX = focus.X - left,
            FocusY = focus.Y - top,
            People = this.People.Where(person => frame.Contains(person.Position)).Select(person => person.Name).ToList()
        };
    }

    private void ReadScreen(GraphicsDevice device)
    {
        // 확대 비율이 100%가 아니면 게임은 화면을 따로 둔 그림에 먼저 그린다
        var target = device.GetRenderTargets().FirstOrDefault().RenderTarget as Texture2D;
        int width = target?.Width ?? device.PresentationParameters.BackBufferWidth;
        int height = target?.Height ?? device.PresentationParameters.BackBufferHeight;
        var screen = new Color[width * height];
        if (target is not null)
            target.GetData(screen);
        else
            device.GetBackBufferData(screen);

        // 네 픽셀마다 하나씩만 골라 게임 그림의 원래 크기로 줄인다
        int offsetX = Modulo(-Game1.viewport.X, PixelSize) + 1;
        int offsetY = Modulo(-Game1.viewport.Y, PixelSize) + 1;
        this.Size = new Point((width - offsetX) / PixelSize, (height - offsetY) / PixelSize);
        this.Pixels = new Color[this.Size.X * this.Size.Y];
        for (int y = 0; y < this.Size.Y; y++)
        {
            for (int x = 0; x < this.Size.X; x++)
            {
                Color color = screen[(y * PixelSize + offsetY) * width + x * PixelSize + offsetX];
                this.Pixels[y * this.Size.X + x] = new Color(color.R, color.G, color.B);
            }
        }
        this.View?.Dispose();
        this.View = new Texture2D(device, this.Size.X, this.Size.Y);
        this.View.SetData(this.Pixels);
    }

    /// <summary>화면에서 캐릭터 몸의 가운데 (게임 그림의 픽셀 단위).</summary>
    private static Point GetCenter(Character character)
    {
        Vector2 position = character.getLocalPosition(Game1.viewport);
        return new Point((int)(position.X + 32) / PixelSize, (int)position.Y / PixelSize);
    }

    private static int Modulo(int value, int divisor)
    {
        return (value % divisor + divisor) % divisor;
    }
}
