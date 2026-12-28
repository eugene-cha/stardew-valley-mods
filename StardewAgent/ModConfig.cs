using StardewModdingAPI;
using StardewModdingAPI.Utilities;

namespace EugeneCha.StardewAgent;

/// <summary>모드 설정.</summary>
public sealed class ModConfig
{
    /// <summary>휴대폰을 여닫는 키.</summary>
    public KeybindList OpenPhone { get; set; } = new(SButton.P);
}
