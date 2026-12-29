using StardewModdingAPI;
using StardewModdingAPI.Utilities;

namespace EugeneCha.PelicanPhone;

/// <summary>모드 설정.</summary>
public sealed class ModConfig
{
    /// <summary>휴대폰을 여닫는 키.</summary>
    public KeybindList OpenPhone { get; set; } = new(SButton.P);

    /// <summary>플레이어의 생일 (예: <c>spring 14</c>). 적어 두면 그날 친한 주민들이 축하 메시지를 보낸다.</summary>
    public string Birthday { get; set; } = "";

    /// <summary>고른 배경화면. 휴대폰의 배경화면 앱에서 바꾼다.</summary>
    public string Wallpaper { get; set; } = "day";
}
