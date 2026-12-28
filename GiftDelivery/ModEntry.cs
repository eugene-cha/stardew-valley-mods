using EugeneCha.GiftDelivery.Framework;
using HarmonyLib;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;

namespace EugeneCha.GiftDelivery;

/// <summary>모드의 시작점.</summary>
internal sealed class ModEntry : Mod
{
    private static ModEntry Instance = null!;

    private GiftService Service = null!;
    private MailboxSender MailboxSender = null!;
    private GiftDeliveryApi Api = null!;

    public override void Entry(IModHelper helper)
    {
        Instance = this;
        this.Service = new GiftService(this.ModManifest.UniqueID, helper, this.Monitor);
        this.MailboxSender = new MailboxSender(this.Service, helper.Translation);
        this.Api = new GiftDeliveryApi(this.Service);

        helper.Events.Content.AssetRequested += this.OnAssetRequested;
        helper.Events.GameLoop.SaveLoaded += (_, _) => this.Service.InvalidateMail();
        helper.Events.GameLoop.DayStarted += (_, _) => this.Service.StartDay();
        helper.Events.GameLoop.TimeChanged += (_, _) => this.Service.Process(endOfDay: false);
        helper.Events.GameLoop.DayEnding += (_, _) => this.Service.Process(endOfDay: true);
        helper.Events.Display.MenuChanged += this.OnMenuChanged;
        helper.ConsoleCommands.Add("gift_status", "Lists the gifts which are in transit or waiting for a reply.", this.PrintStatus);

        new Harmony(this.ModManifest.UniqueID).Patch(
            original: AccessTools.Method(typeof(GameLocation), nameof(GameLocation.mailbox)),
            prefix: new HarmonyMethod(typeof(ModEntry), nameof(Before_Mailbox))
        );
    }

    public override object GetApi()
    {
        return this.Api;
    }

    /// <summary>우편함이 비어 있고 선물을 들고 있을 때만 발송 화면을 연다. 읽을 편지가 있으면 편지가 먼저다.</summary>
    /// <returns>게임의 원래 동작을 실행할지 여부.</returns>
    private static bool Before_Mailbox()
    {
        try
        {
            return Game1.mailbox.Count > 0 || !Instance.MailboxSender.TryOpen();
        }
        catch (Exception ex)
        {
            Instance.Monitor.Log($"Failed to open the gift menu.\n{ex}", LogLevel.Error);
            return true;
        }
    }

    private void OnAssetRequested(object? sender, AssetRequestedEventArgs e)
    {
        if (e.NameWithoutLocale.IsEquivalentTo("Data/mail"))
            e.Edit(asset => this.Service.AddLettersTo(asset.AsDictionary<string, string>().Data));
    }

    private void OnMenuChanged(object? sender, MenuChangedEventArgs e)
    {
        if (Context.IsWorldReady && e.OldMenu is LetterViewerMenu letter)
            this.Service.OnLetterClosed(letter);
    }

    private void PrintStatus(string command, string[] args)
    {
        if (!Context.IsWorldReady)
        {
            this.Monitor.Log("Load a save first.", LogLevel.Info);
            return;
        }

        List<Parcel> parcels = this.Service.GetState().Parcels;
        if (parcels.Count == 0)
            this.Monitor.Log("No gifts in progress.", LogLevel.Info);
        foreach (Parcel parcel in parcels)
        {
            int days = parcel.ArrivalDay - Game1.Date.TotalDays;
            this.Monitor.Log(
                $"{parcel.NpcName} via {parcel.Channel}: day +{days}, arrival {Format(parcel.ArrivalTime)}, reply {Format(parcel.ReplyTime)}{(parcel.Delivered ? " (delivered)" : "")}",
                LogLevel.Info
            );
        }

        static string Format(int minutes) => $"{minutes / 60:00}:{minutes % 60:00}";
    }
}
