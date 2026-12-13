// The patches on the form caravan window. The value column shows what the destination pays, items they won't buy turn grey (or get
// hidden), and a line of text adds up what's packed. If there's nobody to sell to, the lists look the way they always do.
// Transport pods and split caravans use the same list widget, so the patches only act on the window being drawn (current).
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

namespace CaravanPriceTags
{
    [StaticConstructorOnStartup]
    public static class Patches
    {
        const string Id = "tctibbs.caravanpricetags";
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
        static MethodInfo category, bottomButtons;

        // Caravan Item Selection Enhanced leaves the game's item lists empty and draws its own, kept in this field
        const string SelectionId = "kopp.rimworld.caravanitemselectionenhanced";
        static FieldInfo selectionLists;
        static bool? selectionButton;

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
                category = Need(AccessTools.Method(typeof(CaravanUIUtility), "GetTransferableCategory"), "GetTransferableCategory");

                Type window = typeof(Dialog_FormCaravan), list = typeof(TransferableOneWayWidget);
                bottomButtons = Need(AccessTools.Method(window, "DoBottomButtons"), "DoBottomButtons");
                Type selection = GenTypes.GetTypeInAnyAssembly("CaravanItemSelectionEnhanced.CaravanUIUtility_Prefix");
                if (selection != null) selectionLists = AccessTools.Field(selection, "transfers");

                harmony.Patch(AccessTools.Method(window, "DoWindowContents"), prefix: Own(nameof(Begin)), postfix: Own(nameof(DrawAtTop)), finalizer: Own(nameof(End)));
                harmony.Patch(AccessTools.Method(window, "Notify_TransferablesChanged"), postfix: Own(nameof(CountsChanged)));
                harmony.Patch(bottomButtons, postfix: Own(nameof(DrawAtBottom)));
                harmony.Patch(AccessTools.Method(list, "CacheTransferables"), postfix: Own(nameof(Filter)));
                harmony.Patch(AccessTools.Method(list, "OnGUI", new[] { typeof(Rect), typeof(bool).MakeByRefType() }), postfix: Own(nameof(DrawFilter)));
                harmony.Patch(AccessTools.Method(list, "DrawMarketValue"), prefix: Own(nameof(DrawPrice)));
                harmony.Patch(AccessTools.Method(list, "DoRow"), postfix: Own(nameof(GreyOut)));
            }
            catch (Exception e)
            {
                harmony.UnpatchAll(Id);
                Log.Warning("[Caravan Price Tags] Off, the caravan window changed: " + e);
            }
        }

        static HarmonyMethod Own(string name) => new HarmonyMethod(typeof(Patches), name);

        static T Need<T>(T member, string name) where T : class => member ?? throw new MissingMemberException(name);

        internal static void Recache(TransferableOneWayWidget list) => transferablesCached(list) = false;

        internal static IEnumerable<TransferableOneWay> ListedIn(TransferableOneWayWidget list) =>
            ((IList)sections.GetValue(list)).Cast<object>().SelectMany(section => (IEnumerable<TransferableOneWay>)sectionAll.GetValue(section));

        // Not a pawn, and not food, medicine or a bedroll: what the game puts on the Items tab
        internal static bool IsItem(TransferableOneWay trad) => category.Invoke(null, new object[] { trad }).ToString() == "Item";

        static List<TransferableOneWayWidget> ItemLists(Dialog_FormCaravan window)
        {
            if (selectionLists?.GetValue(null) is List<TransferableOneWayWidget> lists && lists.Count > 0)
                return lists.Where(list => ListedIn(list).Any(trad => !(trad.AnyThing is Pawn))).ToList();
            TransferableOneWayWidget items = itemsTransfer(window);
            return items == null ? new List<TransferableOneWayWidget>() : new List<TransferableOneWayWidget> { items };
        }

        static void Begin(Dialog_FormCaravan __instance)
        {
            current = null;
            if (__instance.transferables == null) return;
            try
            {
                TradeView view = views.GetOrCreateValue(__instance);
                PlanetTile tile = destinationTile(__instance);
                // Reforming a caravan that keeps its old route
                if (!tile.Valid && !canChooseRoute(__instance)) tile = map(__instance).retainedCaravanData.destinationTile;
                if (view.all != __instance.transferables)
                {
                    view.SetItems(__instance.transferables, ItemLists(__instance));
                    foreach (TransferableOneWayWidget list in view.lists) byList.GetValue(list, _ => view);
                }
                view.Update(tile);
                current = view;
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Caravan Price Tags] " + e, 0x54435442); // the window still works, without prices
            }
        }

        static void End() => current = null;

        static void CountsChanged(Dialog_FormCaravan __instance)
        {
            if (views.TryGetValue(__instance, out TradeView view)) view.countsDirty = true;
        }

        // The sort menus call this too, outside the window's own drawing
        static void Filter(TransferableOneWayWidget __instance)
        {
            if (!onlyBought || !byList.TryGetValue(__instance, out TradeView view) || view.status != Status.Trades) return;
            foreach (object section in (IList)sections.GetValue(__instance))
                ((List<TransferableOneWay>)sectionCached.GetValue(section)).RemoveAll(view.Hides);
        }

        static void DrawFilter(TransferableOneWayWidget __instance, Rect inRect)
        {
            if (current == null || current.status != Status.Trades || !current.lists.Contains(__instance)) return;
            Text.Font = GameFont.Small;
            string label = "CPT_Only".Translate(current.Name);
            float width = Mathf.Min(Text.CalcSize(label).x + 30f, inRect.width - 560f);
            Rect rect = new Rect(inRect.xMax - width - 16f, inRect.y + 1f, width, 26f);
            bool on = onlyBought;
            Widgets.Checkbox(rect.x, rect.y + 2f, ref on, 22f);
            Rect text = new Rect(rect.x + 30f, rect.y, rect.width - 30f, rect.height);
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(text, label.Truncate(text.width));
            Text.Anchor = TextAnchor.UpperLeft;
            if (Widgets.ButtonInvisible(text)) on = !on;
            TooltipHandler.TipRegion(rect, "CPT_OnlyTip".Translate(current.Name));
            if (on == onlyBought) return;
            onlyBought = on;
            current.RefreshLists();
        }

        static bool DrawPrice(Rect rect, TransferableOneWay trad)
        {
            if (current == null || !current.TryGetOffer(trad, out Offer offer) || offer.buys && offer.price < 0f) return true;
            Widgets.DrawHighlightIfMouseover(rect);
            if (Mouse.IsOver(rect)) TooltipHandler.TipRegion(rect, current.TipFor(offer));
            if (IsGrey(trad, offer)) return false; // GreyOut draws this one, on top of the grey
            GUI.color = offer.buys ? Pays : Muted;
            Widgets.Label(rect, offer.buys ? offer.price.ToStringMoney() : (string)"CPT_WontBuy".Translate());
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
            Widgets.Label(rect, "CPT_WontBuy".Translate());
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
        }

        // The space under the buttons, unless "Select everything" is there. Then it goes left of the window's title.
        static void DrawAtBottom(Rect rect)
        {
            if (current != null && !BottomTaken) DrawTotal(new Rect(0f, rect.height - 28f, rect.width - 370f, 24f));
        }

        static void DrawAtTop(Rect inRect)
        {
            if (current != null && BottomTaken) DrawTotal(new Rect(inRect.x, 6f, inRect.width / 2f - 110f, 24f));
        }

        // Dev mode has that button, and Caravan Item Selection Enhanced can show it to everyone
        static bool BottomTaken => Prefs.DevMode ||
            (selectionButton ??= Harmony.GetPatchInfo(bottomButtons).Transpilers.Any(patch => patch.owner == SelectionId));

        static void DrawTotal(Rect line)
        {
            Text.Font = GameFont.Small;
            switch (current.status)
            {
                case Status.NoRoute: Part(ref line, "CPT_NoRoute".Translate(), Muted); break;
                case Status.NoTrader: Part(ref line, "CPT_NoTrader".Translate(), Muted); break;
                case Status.Hostile: Part(ref line, "CPT_Hostile".Translate(current.Name), Bad); break;
                case Status.NotNow: Part(ref line, "CPT_NotNow".Translate(current.Name), Warning); break;
                default: DrawTrade(ref line); break;
            }
            GUI.color = Color.white;
        }

        static void DrawTrade(ref Rect line)
        {
            if (current.noSeller != null)
            {
                Part(ref line, current.noSeller, Warning);
                return;
            }
            string tip = (current.packedList.NullOrEmpty() ? "" : current.packedList + "\n\n") + "CPT_PaysTip".Translate(current.Name);
            Part(ref line, "CPT_Pays".Translate(current.Name), Color.white, tip);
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
