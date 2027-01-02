using EugeneCha.PelicanPhoneErrands.Framework;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;

namespace EugeneCha.PelicanPhoneErrands;

/// <summary>모드의 시작점.</summary>
internal sealed class ModEntry : Mod
{
    private Errands Errands = null!;

    public override void Entry(IModHelper helper)
    {
        helper.Events.GameLoop.GameLaunched += this.OnGameLaunched;
    }

    private void OnGameLaunched(object? sender, GameLaunchedEventArgs e)
    {
        ITranslationHelper translation = this.Helper.Translation;
        IPelicanPhoneApi phone = this.Helper.ModRegistry.GetApi<IPelicanPhoneApi>("EugeneCha.PelicanPhone")!;
        this.Errands = new Errands(this.ModManifest.UniqueID, translation, phone, HelpWantedBoard.TryConnect(this.Helper.ModRegistry, this.Monitor));
        var pages = new ErrandPages(translation, this.Errands, new ItemSources(translation, phone));

        var exclamationMark = new Rectangle(403, 496, 5, 14);
        phone.AddApp("errands", () => translation.Get("app.errands"), new Color(168, 118, 74), exclamationMark, this.Errands.CountNews, pages.BuildApp);
        phone.AddTasks(pages.BuildTasks);
        phone.AddChatRows(pages.BuildChat);
        phone.AddReminder(this.GetLastDayText);

        // 특별 의뢰 게시판은 월요일마다 바뀐다
        this.Helper.Events.GameLoop.DayStarted += (_, _) =>
        {
            if (Game1.Date.DayOfMonth % 7 == 1 && Errands.GetNewSpecialOrders().Count > 0)
                phone.Notify(translation.Get("hud.special-board"));
        };
    }

    /// <summary>오늘이 마지막인 의뢰를 알리는 말.</summary>
    private string? GetLastDayText()
    {
        string[] names = this.Errands.GetLastDay().Select(quest => Errands.GetClient(quest)?.displayName ?? quest.questTitle)
            .Concat(Errands.GetSpecialOrders().Where(order => order.GetDaysLeft() == 1).Select(order => order.GetName()))
            .ToArray();
        return names.Length > 0 ? this.Helper.Translation.Get("hud.last-day", new { names = string.Join(", ", names) }).ToString() : null;
    }
}
