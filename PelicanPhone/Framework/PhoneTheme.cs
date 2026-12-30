using Microsoft.Xna.Framework;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>휴대폰의 화면 모양. 설정 앱에서 고른다.</summary>
internal sealed class PhoneTheme
{
    /// <summary>둥근 흰 카드와 게임의 글꼴.</summary>
    public static readonly PhoneTheme Cards = new()
    {
        Id = "cards",
        TextSize = 0.82f,
        LineSpacing = 0.92f,
        Body = new Color(28, 38, 58),
        Screen = new Color(240, 245, 251),
        Text = new Color(30, 46, 74),
        SubText = new Color(84, 102, 132),
        Accent = new Color(70, 128, 201),
        Highlight = new Color(255, 245, 222),
        Quiet = new Color(235, 242, 251),
        Sent = new Color(184, 217, 250),
        Liked = new Color(255, 225, 224),
        Action = new Color(255, 233, 191),
        ActionText = new Color(30, 46, 74),
        CardColors = new[] { Color.White },
        ChoiceColors = new[] { new Color(221, 236, 253) },
        AppColors = new()
        {
            ["tasks"] = new Color(221, 240, 210),
            ["today"] = new Color(255, 233, 191),
            ["friends"] = new Color(255, 221, 225),
            ["messages"] = new Color(211, 233, 251),
            ["camera"] = new Color(224, 228, 238),
            ["album"] = new Color(210, 237, 234),
            ["errands"] = new Color(246, 224, 204),
            ["news"] = new Color(230, 224, 250),
            ["settings"] = new Color(231, 233, 235)
        },
        AppTint = 0.17f
    };

    /// <summary>모서리를 픽셀로 깎은 색색의 조각과 픽셀 글꼴. 홈 화면에 날씨, 생일, 메시지가 보인다.</summary>
    public static readonly PhoneTheme Widgets = new()
    {
        Id = "widgets",
        IsPixel = true,
        Body = new Color(11, 35, 32),
        Screen = new Color(205, 231, 252),
        Text = new Color(23, 50, 45),
        SubText = new Color(62, 94, 87),
        Accent = new Color(15, 58, 51),
        Highlight = new Color(255, 216, 120),
        Quiet = Color.White,
        Sent = new Color(255, 201, 74),
        Liked = Color.White,
        Action = new Color(15, 58, 51),
        ActionText = Color.White,
        CardColors = new[] { new Color(255, 231, 184), new Color(160, 209, 248), new Color(255, 206, 214), new Color(217, 239, 190), new Color(222, 211, 255) },
        ChoiceColors = new[] { new Color(185, 226, 140), new Color(143, 208, 255), new Color(255, 231, 184), new Color(221, 229, 236) },
        AppColors = new()
        {
            ["tasks"] = new Color(185, 226, 140),
            ["today"] = new Color(255, 201, 74),
            ["friends"] = new Color(255, 231, 184),
            ["messages"] = new Color(143, 208, 255),
            ["camera"] = new Color(221, 229, 236),
            ["album"] = new Color(159, 224, 210),
            ["errands"] = new Color(242, 178, 122),
            ["news"] = new Color(201, 184, 255),
            ["settings"] = new Color(244, 247, 242)
        },
        AppTint = 0.3f
    };

    public static readonly PhoneTheme[] All = { Cards, Widgets };

    public static PhoneTheme Current { get; set; } = Cards;

    /// <summary>설정에 저장하고 번역 키에 쓰는 이름.</summary>
    public string Id { get; private init; } = "";

    /// <summary>모서리와 글자를 픽셀 모양으로 그리는지.</summary>
    public bool IsPixel { get; private init; }

    /// <summary>보통 크기 글의 배율. 1이면 게임 글꼴 그대로다.</summary>
    public float TextSize { get; private init; } = 1f;

    /// <summary>줄 간격의 배율.</summary>
    public float LineSpacing { get; private init; } = 1f;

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

    /// <summary>좋아요를 누른 버튼.</summary>
    public Color Liked { get; private init; }

    /// <summary>대화방 아래의 선물하기 같은 버튼과 그 글씨.</summary>
    public Color Action { get; private init; }
    public Color ActionText { get; private init; }

    /// <summary>카드의 색. 여러 개면 돌아가며 쓴다.</summary>
    public Color[] CardColors { get; private init; } = Array.Empty<Color>();

    /// <summary>고를 수 있는 답의 색. 여러 개면 돌아가며 쓴다.</summary>
    public Color[] ChoiceColors { get; private init; } = Array.Empty<Color>();

    /// <summary>파스텔 위젯에서 생일을 보여주는 조각의 색.</summary>
    public Color BirthdayColor { get; } = new(255, 157, 174);

    /// <summary>주민의 얼굴 뒤에 까는 색.</summary>
    public Color FaceColor { get; } = new(230, 224, 250);

    /// <summary>앱 아이콘의 바탕과 제목 막대의 색. 여기에 없는 앱은 앱의 색에서 만든다.</summary>
    private Dictionary<string, Color> AppColors { get; init; } = new();

    /// <summary>앱 색의 진하기. 0이면 흰색이다.</summary>
    private float AppTint { get; init; }

    /// <summary>아이콘의 바탕이나 제목 막대에 쓰는 밝은 색.</summary>
    public Color GetAppColor(PhoneApp app)
    {
        if (this.AppColors.TryGetValue(app.Id, out Color color))
            return color;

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
