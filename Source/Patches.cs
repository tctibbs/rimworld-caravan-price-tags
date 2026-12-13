// The form caravan window shows what the destination buys: the value column becomes what they pay, items they won't buy are grey
// (optionally hidden), and a line under the buttons adds up what is packed. Without a trader to sell to, the lists stay as they were.
// The lists' widget also draws transport pods and split caravans: only the window being drawn (current) is changed.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PackWhatSells
{
    [StaticConstructorOnStartup]
    public static class Patches
    {
        const string Id = "tctibbs.packwhatsells";
        const float CountWidth = 240f, ValueWidth = 100f; // TransferableOneWayWidget.DoRow

        static readonly Color Pays = new Color(0.38f, 0.84f, 0.38f);
        static readonly Color Muted = new Color(0.5f, 0.53f, 0.59f);
        static readonly Color Warning = new Color(0.93f, 0.77f, 0.25f);
        static readonly Color Bad = new Color(0.91f, 0.34f, 0.35f);

        // Weak keys: a closed window, and the map behind it, is never kept in memory
        static readonly ConditionalWeakTable<Dialog_FormCaravan, TradeView> views = new ConditionalWeakTable<Dialog_FormCaravan, TradeView>();
        static readonly ConditionalWeakTable<TransferableOneWayWidget, TradeView> byList = new ConditionalWeakTable<TransferableOneWayWidget, TradeView>();
        static TradeView current;
        static bool onlyBought;

        static AccessTools.FieldRef<Dialog_FormCaravan, TransferableOneWayWidget> itemsTransfer;
        static AccessTools.FieldRef<Dialog_FormCaravan, PlanetTile> destinationTile;
        static AccessTools.FieldRef<Dialog_FormCaravan, Map> map;
        static AccessTools.FieldRef<Dialog_FormCaravan, bool> canChooseRoute;
        static AccessTools.FieldRef<TransferableOneWayWidget, bool> transferablesCached;
        static FieldInfo sections, sectionAll, sectionCached;

        static Patches()
        {
            Harmony harmony = new Harmony(Id);
            try
            {
                itemsTransfer = AccessTools.FieldRefAccess<Dialog_FormCaravan, TransferableOneWayWidget>("itemsTransfer");
                destinationTile = AccessTools.FieldRefAccess<Dialog_FormCaravan, PlanetTile>("destinationTile");
                map = AccessTools.FieldRefAccess<Dialog_FormCaravan, Map>("map");
                canChooseRoute = AccessTools.FieldRefAccess<Dialog_FormCaravan, bool>("canChooseRoute");
                transferablesCached = AccessTools.FieldRefAccess<TransferableOneWayWidget, bool>("transferablesCached");
                sections = Need(AccessTools.Field(typeof(TransferableOneWayWidget), "sections"), "sections");
                Type section = Need(AccessTools.Inner(typeof(TransferableOneWayWidget), "Section"), "Section");
                sectionAll = Need(AccessTools.Field(section, "transferables"), "Section.transferables");
                sectionCached = Need(AccessTools.Field(section, "cachedTransferables"), "Section.cachedTransferables");

                Type window = typeof(Dialog_FormCaravan), list = typeof(TransferableOneWayWidget);
                harmony.Patch(AccessTools.Method(window, "DoWindowContents"), prefix: Own(nameof(Begin)), finalizer: Own(nameof(End)));
                harmony.Patch(AccessTools.Method(window, "Notify_TransferablesChanged"), postfix: Own(nameof(CountsChanged)));
                harmony.Patch(AccessTools.Method(window, "DoBottomButtons"), postfix: Own(nameof(DrawTotal)));
                harmony.Patch(AccessTools.Method(list, "CacheTransferables"), postfix: Own(nameof(Filter)));
                harmony.Patch(AccessTools.Method(list, "OnGUI", new[] { typeof(Rect), typeof(bool).MakeByRefType() }), postfix: Own(nameof(DrawFilter)));
                harmony.Patch(AccessTools.Method(list, "DrawMarketValue"), prefix: Own(nameof(DrawPrice)));
                harmony.Patch(AccessTools.Method(list, "DoRow"), postfix: Own(nameof(GreyOut)));
            }
            catch (Exception e)
            {
                harmony.UnpatchAll(Id);
                Log.Warning("[Pack What Sells] Off, the caravan window changed: " + e);
            }
        }

        static HarmonyMethod Own(string name) => new HarmonyMethod(typeof(Patches), name);

        static T Need<T>(T member, string name) where T : class => member ?? throw new MissingMemberException(name);

        internal static void Recache(TransferableOneWayWidget list) => transferablesCached(list) = false;

        internal static IEnumerable<TransferableOneWay> ListedIn(TransferableOneWayWidget list) =>
            ((IList)sections.GetValue(list)).Cast<object>().SelectMany(section => (IEnumerable<TransferableOneWay>)sectionAll.GetValue(section)).ToList();

        static void Begin(Dialog_FormCaravan __instance)
        {
            current = null;
            TransferableOneWayWidget items = itemsTransfer(__instance);
            if (items == null) return;
            try
            {
                TradeView view = views.GetOrCreateValue(__instance);
                PlanetTile tile = destinationTile(__instance);
                // Reforming a caravan that keeps its old route
                if (!tile.Valid && !canChooseRoute(__instance)) tile = map(__instance).retainedCaravanData.destinationTile;
                view.Update(__instance, items, tile);
                if (!byList.TryGetValue(items, out _)) byList.Add(items, view);
                current = view;
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Pack What Sells] " + e, 0x54435442); // the window still works, without prices
            }
        }

        static void End() => current = null;

        static void CountsChanged(Dialog_FormCaravan __instance)
        {
            if (views.TryGetValue(__instance, out TradeView view)) view.countsDirty = true;
        }

        // Also runs from the sort menus, outside the window's own drawing
        static void Filter(TransferableOneWayWidget __instance)
        {
            if (!onlyBought || !byList.TryGetValue(__instance, out TradeView view) || view.status != Status.Trades) return;
            foreach (object section in (IList)sections.GetValue(__instance))
                ((List<TransferableOneWay>)sectionCached.GetValue(section)).RemoveAll(trad => !view.Keeps(trad));
        }

        static void DrawFilter(TransferableOneWayWidget __instance, Rect inRect)
        {
            if (current == null || current.status != Status.Trades || __instance != current.items) return;
            Text.Font = GameFont.Small;
            string label = "PWS_Only".Translate(current.Name);
            float width = Mathf.Min(Text.CalcSize(label).x + 30f, inRect.width - 560f);
            Rect rect = new Rect(inRect.xMax - width - 16f, inRect.y + 1f, width, 26f);
            bool on = onlyBought;
            Widgets.Checkbox(rect.x, rect.y + 2f, ref on, 22f);
            Rect text = new Rect(rect.x + 30f, rect.y, rect.width - 30f, rect.height);
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(text, label.Truncate(text.width));
            Text.Anchor = TextAnchor.UpperLeft;
            if (Widgets.ButtonInvisible(text)) on = !on;
            TooltipHandler.TipRegion(rect, "PWS_OnlyTip".Translate(current.Name));
            if (on == onlyBought) return;
            onlyBought = on;
            Recache(__instance);
        }

        static bool DrawPrice(Rect rect, TransferableOneWay trad)
        {
            if (current == null || !current.TryGetOffer(trad, out Offer offer) || offer.buys && offer.price < 0f) return true;
            Widgets.DrawHighlightIfMouseover(rect);
            if (Mouse.IsOver(rect)) TooltipHandler.TipRegion(rect, current.TipFor(offer));
            if (IsGrey(trad, offer)) return false; // GreyOut writes it, over the veil
            GUI.color = offer.buys ? Pays : Muted;
            Widgets.Label(rect, offer.buys ? offer.price.ToStringMoney() : (string)"PWS_WontBuy".Translate());
            GUI.color = Color.white;
            return false;
        }

        static bool IsGrey(TransferableOneWay trad, Offer offer) => !offer.buys && !(trad.AnyThing is Pawn);

        static void GreyOut(Rect rect, TransferableOneWay trad)
        {
            if (current == null || !current.TryGetOffer(trad, out Offer offer) || !IsGrey(trad, offer)) return;
            rect.width -= CountWidth;
            Color veil = Widgets.MenuSectionBGFillColor;
            veil.a = 0.58f;
            Widgets.DrawBoxSolid(rect, veil);
            rect.xMin = rect.xMax - ValueWidth;
            Text.Anchor = TextAnchor.MiddleLeft;
            GUI.color = Muted;
            Widgets.Label(rect, "PWS_WontBuy".Translate());
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
        }

        static void DrawTotal(Dialog_FormCaravan __instance, Rect rect)
        {
            if (current == null || current.status == Status.NoRoute && !canChooseRoute(__instance)) return;
            float x = Prefs.DevMode ? 412f : 0f; // after the two dev buttons
            Rect line = new Rect(x, rect.height - 28f, rect.width - 370f - x, 24f);
            Text.Font = GameFont.Small;
            switch (current.status)
            {
                case Status.NoRoute: Part(ref line, "PWS_NoRoute".Translate(), Muted); break;
                case Status.NoTrader: Part(ref line, "PWS_NoTrader".Translate(), Muted); break;
                case Status.Hostile: Part(ref line, "PWS_Hostile".Translate(current.Name), Bad); break;
                case Status.NotNow: Part(ref line, "PWS_NotNow".Translate(current.Name), Warning); break;
                default: DrawTrade(ref line); break;
            }
            GUI.color = Color.white;
        }

        static void DrawTrade(ref Rect line)
        {
            if (current.pickedCantTrade)
            {
                Part(ref line, "PWS_NoSeller".Translate(), Warning);
                return;
            }
            string tip = (current.packedList.NullOrEmpty() ? "" : current.packedList + "\n\n") + "PWS_PaysTip".Translate(current.Name);
            Part(ref line, "PWS_Pays".Translate(current.Name), Color.white, tip);
            line.xMin += 5f;
            Part(ref line, current.total.ToStringMoney("F0"), Pays, tip);
            if (current.warning == null) return;
            line.xMin += 18f;
            Part(ref line, current.warning, Warning, current.warningList);
        }

        static void Part(ref Rect line, string text, Color color, string tip = null)
        {
            Rect rect = line;
            rect.width = Mathf.Min(Text.CalcSize(text).x + 1f, Mathf.Max(line.width, 0f));
            GUI.color = color;
            Widgets.Label(rect, text.Truncate(rect.width + 1f));
            GUI.color = Color.white;
            if (tip != null && Mouse.IsOver(rect)) TooltipHandler.TipRegion(rect, tip);
            line.xMin += rect.width;
        }
    }
}
