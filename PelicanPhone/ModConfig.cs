using StardewModdingAPI;
using StardewModdingAPI.Utilities;

namespace EugeneCha.PelicanPhone;

/// <summary>모드 설정.</summary>
public sealed class ModConfig
{
    /// <summary>휴대폰을 여닫는 키.</summary>
    public KeybindList OpenPhone { get; set; } = new(SButton.P);

    /// <summary>플레이어의 생일 (예: <c>spring 14</c>). 휴대폰의 설정 앱에서 생일을 고르지 않은 세이브에만 쓴다.</summary>
    public string Birthday { get; set; } = "";

    /// <summary>남은 할 일을 알려줄 시각 (예: 1800은 오후 6시). 0이면 알리지 않는다. 휴대폰의 설정 앱에서 바꾼다.</summary>
    public int ReminderTime { get; set; } = 1800;

    /// <summary>글자 크기의 배율. 휴대폰의 설정 앱에서 바꾼다.</summary>
    public float TextScale { get; set; } = 1f;

    /// <summary>고른 배경화면. 휴대폰의 설정 앱에서 바꾼다.</summary>
    public string Wallpaper { get; set; } = "sky";

    /// <summary>화면 모양: <c>cards</c>(맑은 하늘) 또는 <c>widgets</c>(픽셀 타일). 설정 앱에서 바꿀 수 있다.</summary>
    public string Theme { get; set; } = "cards";

    /// <summary>홈 화면에 비와 눈을 내리게 할지. 휴대폰의 설정 앱에서 바꾼다.</summary>
    public bool WeatherEffects { get; set; } = true;

    /// <summary>앱을 열 때 로딩 화면을 잠깐 보여줄지. 휴대폰의 설정 앱에서 바꾼다.</summary>
    public bool SplashScreen { get; set; } = true;
}
