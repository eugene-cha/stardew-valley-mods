using Microsoft.Xna.Framework;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>휴대폰의 화면 모양. 설정 앱에서 고른다.</summary>
internal sealed class PhoneTheme
{
    /// <summary>둥근 흰 카드와 게임의 글꼴.</summary>
    public static readonly PhoneTheme Cards = new()
    {
        Id = "cards",
        Body = new Color(30, 42, 44),
        Screen = new Color(230, 240, 237),
        Text = new Color(31, 58, 54),
        SubText = new Color(83, 109, 103),
        Accent = new Color(47, 111, 98),
        Highlight = new Color(255, 245, 222),
        Quiet = new Color(238, 244, 242),
        Sent = new Color(201, 233, 191),
        CardColors = new[] { Color.White },
        ChoiceColors = new[] { new Color(227, 243, 221) },
        AppTint = 0.17f
    };

    /// <summary>모서리를 픽셀로 깎은 파스텔 조각과 픽셀 글꼴. 홈 화면에 날씨, 생일, 메시지가 보인다.</summary>
    public static readonly PhoneTheme Widgets = new()
    {
        Id = "widgets",
        IsPixel = true,
        Body = new Color(176, 171, 226),
        Screen = new Color(246, 242, 253),
        Text = new Color(59, 58, 90),
        SubText = new Color(104, 101, 139),
        Accent = new Color(108, 101, 179),
        Highlight = new Color(255, 230, 150),
        Quiet = new Color(255, 255, 255),
        Sent = new Color(255, 228, 153),
        CardColors = new[] { new Color(255, 238, 208), new Color(211, 233, 252), new Color(255, 221, 227), new Color(221, 243, 202), new Color(230, 221, 255) },
        ChoiceColors = new[] { new Color(214, 241, 190), new Color(200, 228, 255), new Color(255, 232, 186), new Color(225, 230, 241) },
        AppTint = 0.23f
    };

    public static readonly PhoneTheme[] All = { Cards, Widgets };

    public static PhoneTheme Current { get; set; } = Cards;

    /// <summary>설정에 저장하고 번역 키에 쓰는 이름.</summary>
    public string Id { get; private init; } = "";

    /// <summary>모서리와 글자를 픽셀 모양으로 그리는지.</summary>
    public bool IsPixel { get; private init; }

    /// <summary>휴대폰 몸체.</summary>
    public Color Body { get; private init; }

    /// <summary>앱의 바탕.</summary>
    public Color Screen { get; private init; }

    public Color Text { get; private init; }
    public Color SubText { get; private init; }

    /// <summary>누르는 버튼.</summary>
    public Color Accent { get; private init; }

    /// <summary>눈에 띄게 보여줄 줄.</summary>
    public Color Highlight { get; private init; }

    /// <summary>덜 중요한 버튼.</summary>
    public Color Quiet { get; private init; }

    /// <summary>내가 보낸 말풍선.</summary>
    public Color Sent { get; private init; }

    /// <summary>카드의 색. 여러 개면 돌아가며 쓴다.</summary>
    public Color[] CardColors { get; private init; } = Array.Empty<Color>();

    /// <summary>고를 수 있는 답의 색. 여러 개면 돌아가며 쓴다.</summary>
    public Color[] ChoiceColors { get; private init; } = Array.Empty<Color>();

    /// <summary>파스텔 위젯에서 생일을 보여주는 조각의 색.</summary>
    public Color BirthdayColor { get; } = new(255, 212, 221);

    /// <summary>앱 색의 진하기. 0이면 흰색이다.</summary>
    private float AppTint { get; init; }

    /// <summary>앱의 색에서 밝은 파스텔 색을 만든다. 아이콘의 바탕이나 제목 막대에 쓴다.</summary>
    public Color GetAppColor(PhoneApp app)
    {
        float min = Math.Min(app.Color.R, Math.Min(app.Color.G, app.Color.B));
        float range = Math.Max(app.Color.R, Math.Max(app.Color.G, app.Color.B)) - min;
        // 회색에 가까운 색은 그대로 옅은 회색이 되게 한다
        float tint = this.AppTint * Math.Min(1f, range / 60f);
        int Lighten(float channel) => (int)(252 * (1f - tint * (1f - (channel - min) / Math.Max(1f, range))));
        return new Color(Lighten(app.Color.R), Lighten(app.Color.G), Lighten(app.Color.B));
    }

    public static PhoneTheme Get(string id)
    {
        return Array.Find(All, theme => theme.Id == id) ?? Cards;
    }
}
