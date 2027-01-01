namespace EugeneCha.ShadowsEveryNight;

/// <summary>모드 폴더의 <c>config.json</c>.</summary>
internal sealed class ModConfig
{
    /// <summary>그림자가 나타나는 시각 (예: 2000은 오후 8시).</summary>
    public int StartTime { get; set; } = 2000;

    /// <summary>아침에 편지가 올 확률 (0~100). 많이 가까워지기 전에는 이틀 이어서 오지 않는다.</summary>
    public int LetterChance { get; set; } = 40;
}
