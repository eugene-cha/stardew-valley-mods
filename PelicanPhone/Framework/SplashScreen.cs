using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>앱을 열 때 잠깐 나오는 로딩 화면. 앱은 그 뒤에서 이미 열려 있다. 모든 움직임은 지난 시간에서 계산한다.</summary>
internal sealed class SplashScreen
{
    /// <summary>보여주는 시간(밀리초).</summary>
    private const int Duration = 1500;

    /// <summary>누른 아이콘에서 화면 전체로 펼쳐지는 시간.</summary>
    private const int OpenTime = 220;

    private const int PlateSize = 144;
    private const int IconUnits = 6;
    private const int DotSize = 12;
    private const int DotGap = 28;

    /// <summary>떠오르는 작은 아이콘이 시작하는 높이의 순서. 왼쪽부터이고, 옆의 것과 많이 다르게 섞었다.</summary>
    private static readonly int[] FloatingRows = { 4, 9, 1, 6, 11, 3, 8, 0, 5, 10, 2, 7 };

    private long StartedAt = -Duration;

    /// <summary>누른 앱 아이콘의 자리.</summary>
    private Rectangle Origin;

    private long Elapsed => Environment.TickCount64 - this.StartedAt;

    public bool IsShowing => this.Elapsed < Duration;

    /// <summary>아직 펼쳐지는 중이라 뒤의 홈 화면이 보이는지.</summary>
    public bool IsOpening => this.Elapsed < OpenTime;

    public void Start(Rectangle origin)
    {
        this.Origin = origin;
        this.StartedAt = Environment.TickCount64;
    }

    public void Skip()
    {
        this.StartedAt = -Duration;
    }

    public void Draw(SpriteBatch b, Rectangle screen, PhoneApp app, string name)
    {
        PhoneTheme theme = PhoneTheme.Current;
        Color background = theme.GetAppColor(app);
        long elapsed = this.Elapsed;
        if (elapsed < OpenTime)
        {
            float open = 1f - MathF.Pow(1f - GetProgress(elapsed, 0, OpenTime), 3);
            PhoneDraw.Panel(b, Lerp(this.Origin, screen, open), background, 22);
            return;
        }

        PhoneDraw.Fill(b, screen, background);
        DrawFloatingIcons(b, screen, app, elapsed);

        var center = new Point(screen.Center.X, screen.Center.Y - 60);
        for (int start = 420; start <= 940; start += 260)
            DrawRipple(b, center, GetProgress(elapsed, start, 520));

        // 아이콘은 조금 크게 튀어나왔다가 제자리로 돌아온다. 픽셀이 뭉개지지 않게 정수 배로만 키운다.
        float pop = EaseOutBack(GetProgress(elapsed, OpenTime, 360));
        PhoneDraw.Panel(b, GetSquare(center, (int)(PlateSize * pop)), Color.White, 36);
        int units = (int)MathF.Round(IconUnits * pop);
        if (units > 0)
            app.DrawIcon(b, center, units * 16);

        float appear = GetProgress(elapsed, 380, 220);
        int nameY = center.Y + PlateSize / 2 + 48 + (int)((1f - appear) * 16);
        PhoneDraw.CenteredText(b, name, center.X, nameY, theme.Text * appear, scale: 1.4f / Math.Max(1f, PhoneDraw.TextScale), maxWidth: screen.Width - 32);

        // 점이 차례로 뛰어오른다
        for (int i = 0; i < 3; i++)
        {
            float jump = Math.Max(0f, MathF.Sin(MathF.Tau * (elapsed / 600f - i * 0.16f)));
            var dot = new Point(center.X + (i - 1) * DotGap, center.Y + PlateSize / 2 + 110 - (int)(jump * 12));
            PhoneDraw.Panel(b, GetSquare(dot, DotSize), theme.Accent * (appear * (0.3f + 0.7f * jump)), DotSize / 2);
        }
    }

    /// <summary>앱의 작은 아이콘이 흔들리며 떠오른다. 위아래 끝에서는 흐려진다.</summary>
    private static void DrawFloatingIcons(SpriteBatch b, Rectangle screen, PhoneApp app, long elapsed)
    {
        float appear = GetProgress(elapsed, OpenTime, 250);
        for (int i = 0; i < FloatingRows.Length; i++)
        {
            float start = FloatingRows[i] / (float)FloatingRows.Length;
            float height = (start + elapsed / 1000f * (0.16f + i % 3 * 0.05f)) % 1f;
            float sway = MathF.Sin(elapsed / 260f + i * 2f) * 8f;
            // 이름을 가리지 않게 가운데는 비운다
            float across = 0.6f * i / (FloatingRows.Length - 1);
            if (i >= FloatingRows.Length / 2)
                across += 0.4f;
            int x = screen.X + 40 + (int)((screen.Width - 80) * across + sway);
            int y = screen.Bottom - 40 - (int)((screen.Height - 80) * height);
            app.DrawIcon(b, new Point(x, y), i % 3 == 0 ? 16 : 32, 0.4f * appear * MathF.Sin(MathF.PI * height));
        }
    }

    /// <summary>아이콘에서 퍼져 나가며 사라지는 물결.</summary>
    private static void DrawRipple(SpriteBatch b, Point center, float progress)
    {
        if (progress is > 0f and < 1f)
            PhoneDraw.Panel(b, GetSquare(center, PlateSize + (int)(progress * 130)), Color.White * (0.5f * (1f - progress)), 36);
    }

    /// <returns>0에서 1까지.</returns>
    private static float GetProgress(long elapsed, int start, int length)
    {
        return Math.Clamp((elapsed - start) / (float)length, 0f, 1f);
    }

    /// <summary>1을 조금 넘었다가 돌아온다.</summary>
    private static float EaseOutBack(float progress)
    {
        const float overshoot = 2.2f;
        float rest = progress - 1f;
        return 1f + (overshoot + 1f) * rest * rest * rest + overshoot * rest * rest;
    }

    private static Rectangle GetSquare(Point center, int size)
    {
        return new Rectangle(center.X - size / 2, center.Y - size / 2, size, size);
    }

    private static Rectangle Lerp(Rectangle from, Rectangle to, float amount)
    {
        int Between(int a, int z) => (int)(a + (z - a) * amount);
        return new Rectangle(Between(from.X, to.X), Between(from.Y, to.Y), Between(from.Width, to.Width), Between(from.Height, to.Height));
    }
}
