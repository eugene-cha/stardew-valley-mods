using EugeneCha.PelicanPhoneRecap.Framework;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;

namespace EugeneCha.PelicanPhoneRecap;

/// <summary>모드의 시작점.</summary>
internal sealed class ModEntry : Mod
{
    public override void Entry(IModHelper helper)
    {
        helper.Events.GameLoop.GameLaunched += this.OnGameLaunched;
    }

    private void OnGameLaunched(object? sender, GameLaunchedEventArgs e)
    {
        ITranslationHelper translation = this.Helper.Translation;
        IPelicanPhoneApi phone = this.Helper.ModRegistry.GetApi<IPelicanPhoneApi>("EugeneCha.PelicanPhone")!;
        var log = new RecapLog(this.ModManifest.UniqueID, this.Monitor);
        var pages = new RecapPages(translation, phone, log);

        var goldCoin = new Rectangle(193, 373, 9, 10);
        phone.AddApp("recap", () => translation.Get("app.recap"), new Color(196, 148, 52), goldCoin, log.CountNew, pages.BuildApp);

        this.Helper.Events.GameLoop.DayStarted += (_, _) =>
        {
            if (log.Update() is { } finished)
                phone.Notify(translation.Get("hud.ready", new { season = pages.FormatSeason(finished.Season) }));
        };
    }
}
