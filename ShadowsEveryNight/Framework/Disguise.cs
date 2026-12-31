using System.Text.RegularExpressions;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;

namespace EugeneCha.ShadowsEveryNight.Framework;

/// <summary>남자 플레이어 앞에 나타나는 그림자의 여자 모습. 초상화는 원본 위에 머리와 얼굴만 덮고, 걸어 다니는 그림은 통째로 바꾸고, 글의 "그"를 "그녀"로 바꾼다.</summary>
internal sealed class Disguise
{
    private const string PortraitAsset = "Portraits/Shadow";
    private const string SpriteAsset = "Characters/Shadow";
    private const string DialogueAsset = "Characters/Dialogue/Shadow";

    private static readonly (Regex Pattern, string Text)[] Pronouns =
    {
        (new Regex("(?<![가-힣])그(?=(가|의|는|도|를|에게)(?![가-힣]))"), "그녀"),
        (new Regex(@"\bhe\b"), "she"),
        (new Regex(@"\b(him|his)\b"), "her")
    };

    private readonly IModHelper Helper;

    public Disguise(IModHelper helper)
    {
        this.Helper = helper;
    }

    /// <summary>지금 그림자가 여자인지. 세이브를 불러온 뒤 하루가 시작될 때마다 정한다.</summary>
    public bool IsHer { get; private set; }

    public void StartDay()
    {
        if (Game1.player.IsMale == this.IsHer)
            return;

        this.IsHer = Game1.player.IsMale;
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
            e.Edit(asset => this.Draw(asset, "portrait", PatchMode.Overlay), AssetEditPriority.Late);
        else if (e.NameWithoutLocale.IsEquivalentTo(SpriteAsset))
            e.Edit(asset => this.Draw(asset, "sprite", PatchMode.Replace), AssetEditPriority.Late);
        else if (e.NameWithoutLocale.IsEquivalentTo(DialogueAsset))
            e.Edit(asset => RewriteAll(asset.AsDictionary<string, string>().Data), AssetEditPriority.Late);
    }

    private void Draw(IAssetData asset, string fileName, PatchMode mode)
    {
        asset.AsImage().PatchImage(this.Helper.ModContent.Load<IRawTextureData>($"assets/{fileName}.png"), patchMode: mode);
    }

    private static void RewriteAll(IDictionary<string, string> lines)
    {
        foreach (string key in lines.Keys.ToList())
            lines[key] = Rewrite(lines[key]);
    }
}
