using EugeneCha.ShadowsEveryNight.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;

namespace EugeneCha.ShadowsEveryNight;

/// <summary>모드의 시작점. 원본 모드의 파일은 고치지 않고, 게임에 나온 그림자를 움직이고 말을 더한다.</summary>
internal sealed class ModEntry : Mod
{
    private Night Night = null!;
    private Follower Follower = null!;
    private Voice Voice = null!;
    private Letters Letters = null!;

    public override void Entry(IModHelper helper)
    {
        var memory = new Memory($"{this.ModManifest.UniqueID}/State", this.Monitor);
        var lines = new Lines(helper.Translation, memory);
        this.Night = new Night(helper.ReadConfig<ModConfig>());
        this.Follower = new Follower(helper.Reflection);
        this.Voice = new Voice(lines, memory);
        this.Letters = new Letters(this.ModManifest.UniqueID, this.Night, helper, lines, memory);

        helper.Events.Content.AssetRequested += this.OnAssetRequested;
        helper.Events.GameLoop.SaveLoaded += (_, _) => this.Letters.InvalidateMail();
        helper.Events.GameLoop.DayStarted += this.OnDayStarted;
        helper.Events.GameLoop.DayEnding += (_, _) => this.Letters.WriteForTomorrow();
        helper.Events.GameLoop.UpdateTicked += this.OnUpdateTicked;
        helper.Events.Display.MenuChanged += this.OnMenuChanged;
    }

    private void OnAssetRequested(object? sender, AssetRequestedEventArgs e)
    {
        if (e.NameWithoutLocale.IsEquivalentTo("Data/mail"))
            e.Edit(asset => this.Letters.AddTo(asset.AsDictionary<string, string>().Data));
    }

    private void OnDayStarted(object? sender, DayStartedEventArgs e)
    {
        this.Voice.StartDay();
        if (Context.IsMainPlayer)
            this.Follower.StartDay();
    }

    private void OnUpdateTicked(object? sender, UpdateTickedEventArgs e)
    {
        if (!Context.IsWorldReady || !Game1.shouldTimePass() || !e.IsMultipleOf(20) || !this.Night.IsActive())
            return;

        // 그림자는 호스트가 움직이고, 말은 플레이어마다 따로 듣는다
        if (Context.IsMainPlayer)
            this.Follower.Update();
        this.Voice.Update();
    }

    private void OnMenuChanged(object? sender, MenuChangedEventArgs e)
    {
        if (Context.IsWorldReady && e.NewMenu is DialogueBox && Night.IsStranger(Game1.currentSpeaker))
            this.Voice.OnTalked();
    }
}
