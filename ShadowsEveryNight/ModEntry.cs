using EugeneCha.ShadowsEveryNight.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;

namespace EugeneCha.ShadowsEveryNight;

/// <summary>모드의 시작점. 원본 모드의 파일은 고치지 않고, 게임에 나온 그림자의 모습을 바꾸고, 움직이고, 말을 더한다.</summary>
internal sealed class ModEntry : Mod
{
    private Disguise Disguise = null!;
    private Night Night = null!;
    private Strangers Strangers = null!;
    private Romance Romance = null!;
    private Bond Bond = null!;
    private Witness Witness = null!;
    private Diary Diary = null!;
    private Voice Voice = null!;
    private Letters Letters = null!;

    public override void Entry(IModHelper helper)
    {
        var memory = new Memory($"{this.ModManifest.UniqueID}/State", this.Monitor);
        this.Disguise = new Disguise(helper);
        var lines = new Lines(helper.Translation, memory, this.Disguise);
        this.Romance = new Romance(lines, memory);
        this.Bond = new Bond(lines, memory, this.Romance);
        this.Witness = new Witness(lines, memory, this.Bond, this.Romance);
        this.Night = new Night(helper.ReadConfig<ModConfig>());
        this.Strangers = new Strangers(helper, this.ModManifest.UniqueID);
        this.Diary = new Diary(lines, this.Bond, this.Romance);
        this.Voice = new Voice(lines, memory, this.Bond, this.Diary);
        this.Letters = new Letters(this.ModManifest.UniqueID, this.Night, helper, lines, memory, this.Bond, this.Diary);

        helper.Events.Content.AssetRequested += this.OnAssetRequested;
        helper.Events.GameLoop.SaveLoaded += (_, _) => this.Letters.InvalidateMail();
        helper.Events.GameLoop.DayStarted += this.OnDayStarted;
        helper.Events.GameLoop.DayEnding += this.OnDayEnding;
        helper.Events.GameLoop.UpdateTicked += this.OnUpdateTicked;
        helper.Events.Display.MenuChanged += this.OnMenuChanged;
    }

    private void OnAssetRequested(object? sender, AssetRequestedEventArgs e)
    {
        this.Disguise.OnAssetRequested(e);
        if (e.NameWithoutLocale.IsEquivalentTo("Data/mail"))
            e.Edit(asset => this.Letters.AddTo(asset.AsDictionary<string, string>().Data));
    }

    private void OnDayStarted(object? sender, DayStartedEventArgs e)
    {
        this.Disguise.StartDay();
        this.Diary.StartDay();
        this.Voice.StartDay();
        this.Bond.StartDay();
        this.Romance.StartDay();
        this.Witness.StartDay();
        if (Context.IsMainPlayer)
            this.Strangers.StartDay();
    }

    private void OnDayEnding(object? sender, DayEndingEventArgs e)
    {
        this.Letters.WriteForTomorrow();
        this.Romance.EndDay();
        if (Context.IsMainPlayer)
            this.Strangers.EndDay();
    }

    private void OnUpdateTicked(object? sender, UpdateTickedEventArgs e)
    {
        if (!Context.IsWorldReady || !e.IsMultipleOf(20))
            return;
        this.Diary.Update();
        this.Witness.Update();
        this.Romance.Update();
        if (!Game1.shouldTimePass())
            return;

        // 그림자는 호스트가 움직이고, 말은 플레이어마다 따로 듣는다. 호스트가 이벤트를 보는 동안에도 다른 플레이어의 그림자는 따라다닌다
        if (Context.IsMainPlayer && this.Night.IsNight())
            this.Strangers.Update();
        if (!this.Night.IsActive())
            return;
        Night.LetPass(Game1.currentLocation);
        this.Voice.Update();
        this.Bond.Update();
    }

    private void OnMenuChanged(object? sender, MenuChangedEventArgs e)
    {
        if (!Context.IsWorldReady)
            return;

        if (e.NewMenu is DialogueBox box)
        {
            NPC? speaker = box.characterDialogue?.speaker;
            this.Witness.OnTalkStarted(speaker);
            // 다른 플레이어의 그림자와 나눈 말은 세지 않는다. 대사는 이름이 같은 주민끼리 함께 쓰므로, 누구의 그림자인지는 말을 건 상대를 봐야 한다
            if (Night.IsStranger(speaker) && Game1.currentSpeaker is { } stranger && Night.IsMine(stranger))
                this.Voice.OnTalked();
        }
        else if (e.OldMenu is DialogueBox && e.NewMenu is null)
        {
            this.Witness.OnTalkEnded();
            if (this.Voice.EndTalk())
                this.Bond.OnTalkEnded();
        }
    }
}
