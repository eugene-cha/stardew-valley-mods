using System.Text.RegularExpressions;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;

namespace EugeneCha.ShadowsEveryNight.Framework;

/// <summary>남자 플레이어 앞에 나타나는 그림자의 여자 모습. 원본의 그림 위에 머리와 얼굴만 덮고, 글의 "그"를 "그녀"로 바꾼다.</summary>
internal sealed class Disguise
{
    private const string PortraitAsset = "Portraits/Shadow";
    private const string SpriteAsset = "Characters/Shadow";
    private const string DialogueAsset = "Characters/Dialogue/Shadow";

    /// <summary>그늘 속의 눈이 비치기 시작하는 단계 (<see cref="Bond.Stage"/>).</summary>
    private const int EyesStage = 3;

    private static readonly (Regex Pattern, string Text)[] Pronouns =
    {
        (new Regex("(?<![가-힣])그(?=(가|의|는|도|를|에게)(?![가-힣]))"), "그녀"),
        (new Regex(@"\bhe\b"), "she"),
        (new Regex(@"\b(him|his)\b"), "her")
    };

    private readonly IModHelper Helper;
    private bool HasEyes;

    public Disguise(IModHelper helper)
    {
        this.Helper = helper;
    }

    /// <summary>지금 그림자가 여자인지. 세이브를 불러온 뒤 하루가 시작될 때마다 정한다.</summary>
    public bool IsHer { get; private set; }

    public void StartDay(int stage)
    {
        bool isHer = Game1.player.IsMale;
        bool hasEyes = isHer && stage >= EyesStage;
        if (isHer == this.IsHer && hasEyes == this.HasEyes)
            return;

        this.IsHer = isHer;
        this.HasEyes = hasEyes;
        this.Helper.GameContent.InvalidateCache(asset => new[] { PortraitAsset, SpriteAsset, DialogueAsset }.Any(name => asset.NameWithoutLocale.IsEquivalentTo(name)));
    }

    /// <summary>"그"를 "그녀"로 바꾼다.</summary>
    public static string Rewrite(string text)
    {
        return Pronouns.Aggregate(text, (result, pronoun) => pronoun.Pattern.Replace(result, pronoun.Text));
    }

    public void OnAssetRequested(AssetRequestedEventArgs e)
    {
        if (!this.IsHer)
            return;

        // 원본 모드가 그림과 대사를 넣은 뒤에 고친다
        if (e.NameWithoutLocale.IsEquivalentTo(PortraitAsset))
            e.Edit(asset => this.Cover(asset, this.HasEyes ? "portrait-close" : "portrait"), AssetEditPriority.Late);
        else if (e.NameWithoutLocale.IsEquivalentTo(SpriteAsset))
            e.Edit(asset => this.Cover(asset, "sprite"), AssetEditPriority.Late);
        else if (e.NameWithoutLocale.IsEquivalentTo(DialogueAsset))
            e.Edit(asset => RewriteAll(asset.AsDictionary<string, string>().Data), AssetEditPriority.Late);
    }

    private void Cover(IAssetData asset, string fileName)
    {
        asset.AsImage().PatchImage(this.Helper.ModContent.Load<IRawTextureData>($"assets/{fileName}.png"), patchMode: PatchMode.Overlay);
    }

    private static void RewriteAll(IDictionary<string, string> lines)
    {
        foreach (string key in lines.Keys.ToList())
            lines[key] = Rewrite(lines[key]);
    }
}
