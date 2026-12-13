// What the destination of one form caravan window buys and pays. Worked out when the route or the people picked change, never per
// frame. The settlement's stock is never read or made: making it would start its restock timer.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PackWhatSells
{
    enum Status { NoRoute, NoTrader, Hostile, NotNow, Trades }

    sealed class Offer
    {
        public Tradeable tradeable;
        public bool buys;
        public bool neverSells;     // no trader takes it (rotten, biocoded...), not only this one
        public float price = -1f;   // -1: no one can do the selling
        public string tip;
    }

    sealed class TradeView
    {
        public Status status;
        public Settlement settlement;
        public TransferableOneWayWidget items;
        public bool countsDirty;
        public string noSeller; // the text to show while no one can sell there
        public float total;
        public string packedList, warning, warningList; // texts: the caravan's things are gone in the window's last frame

        PlanetTile tile = PlanetTile.Invalid;
        List<TransferableOneWay> all;
        readonly HashSet<TransferableOneWay> itemsTab = new HashSet<TransferableOneWay>();
        readonly Dictionary<TransferableOneWay, Offer> offers = new Dictionary<TransferableOneWay, Offer>();
        Pawn seller;
        bool sellerPicked;

        public string Name => settlement.LabelCap;

        public bool TryGetOffer(TransferableOneWay trad, out Offer offer) => offers.TryGetValue(trad, out offer);

        public bool Keeps(TransferableOneWay trad) => !offers.TryGetValue(trad, out Offer offer) || offer.buys || trad.CountToTransfer > 0;

        public void Update(Dialog_FormCaravan dialog, TransferableOneWayWidget itemsWidget, PlanetTile destination)
        {
            if (itemsWidget != items || destination != tile)
            {
                items = itemsWidget;
                tile = destination;
                all = dialog.transferables;
                Rebuild();
                Patches.Recache(items);
            }
            else if (countsDirty && status == Status.Trades)
            {
                Pawn before = seller;
                bool pickedBefore = sellerPicked;
                PickSeller();
                if (seller != before || sellerPicked != pickedBefore) SetPrices();
                Count();
            }
            countsDirty = false;
        }

        void Rebuild()
        {
            offers.Clear();
            itemsTab.Clear();
            seller = null;
            settlement = tile.Valid ? Find.WorldObjects.SettlementAt(tile) : null;
            status = FindStatus();
            if (status != Status.Trades) return;
            itemsTab.AddRange(Patches.ListedIn(items));
            PickSeller();
            InSession(() =>
            {
                foreach (TransferableOneWay trad in all) AddOffer(trad);
            });
            SetPrices();
            Count();
        }

        // The rules of CaravanArrivalAction_Trade.CanTradeWith
        Status FindStatus()
        {
            if (!tile.Valid) return Status.NoRoute;
            Faction faction = settlement?.Faction;
            if (faction == null || faction == Faction.OfPlayer || settlement.TraderKind == null || settlement.TraderKind.tradeCurrency != TradeCurrency.Silver)
                return Status.NoTrader;
            if (faction.def.permanentEnemy || faction.HostileTo(Faction.OfPlayer)) return Status.Hostile;
            return settlement.HasMap || !settlement.CanTradeNow ? Status.NotNow : Status.Trades;
        }

        // The rules of TradeDeal.AddAllTradeables. Colonists and silver get no offer and keep their normal row.
        void AddOffer(TransferableOneWay trad)
        {
            if (!trad.HasAnyThing || trad.ThingDef == ThingDefOf.Silver) return;
            Thing thing = trad.things[0];
            Pawn pawn = thing as Pawn;
            if (pawn != null && CaravanUtility.IsOwner(pawn, Faction.OfPlayer)) return;
            try
            {
                Offer offer = new Offer { tradeable = pawn != null ? new Tradeable_Pawn() : new Tradeable() };
                offer.tradeable.AddThing(thing, Transactor.Colony);
                offer.neverSells = !TradeUtility.PlayerSellableNow(thing, settlement);
                offer.buys = !offer.neverSells && offer.tradeable.TraderWillTrade;
                offers[trad] = offer;
            }
            catch (Exception e)
            {
                Warn(thing, e);
            }
        }

        void SetPrices() => InSession(() =>
        {
            foreach (Offer offer in offers.Values)
            {
                offer.tip = null;
                offer.price = -1f;
                if (!offer.buys || seller == null) continue;
                // A fresh one: a tradeable keeps its first price
                Thing thing = offer.tradeable.thingsColony[0];
                offer.tradeable = thing is Pawn ? new Tradeable_Pawn() : new Tradeable();
                offer.tradeable.AddThing(thing, Transactor.Colony);
                try
                {
                    offer.price = offer.tradeable.GetPriceFor(TradeAction.PlayerSells);
                }
                catch (Exception e)
                {
                    Warn(thing, e);
                }
            }
        });

        void Count()
        {
            List<TransferableOneWay> packed = itemsTab.Where(trad => trad.HasAnyThing && trad.CountToTransfer > 0 && offers.ContainsKey(trad)).ToList();
            List<TransferableOneWay> sells = packed.Where(trad => offers[trad].buys && offers[trad].price >= 0f).OrderByDescending(Earns).ToList();
            List<TransferableOneWay> left = packed.Where(trad => !offers[trad].buys).ToList();
            total = sells.Sum(Earns);
            packedList = sells.Select(trad => Named(trad) + ": " + Earns(trad).ToStringMoney()).ToLineList();
            warningList = left.Count > 1 ? left.Select(Named).ToLineList() : null;
            warning = left.Count == 0 ? null
                : left.Count == 1 ? "PWS_WontSellOne".Translate(left[0].CountToTransfer, left[0].AnyThing.GetInnerIfMinified().def.label)
                : "PWS_WontSellMany".Translate(left.Sum(trad => trad.CountToTransfer));
        }

        static string Named(TransferableOneWay trad) => trad.LabelCap + " x" + trad.CountToTransfer;

        float Earns(TransferableOneWay trad) => offers[trad].price * trad.CountToTransfer;

        // The rules of BestCaravanPawnUtility.FindBestNegotiator, for the people picked; for everyone listed while no one is
        void PickSeller()
        {
            List<Pawn> people = new List<Pawn>(), picked = new List<Pawn>();
            foreach (TransferableOneWay trad in all)
            {
                if (!trad.HasAnyThing || !(trad.AnyThing is Pawn)) continue;
                for (int i = 0; i < trad.things.Count; i++)
                {
                    if (!(trad.things[i] is Pawn pawn) || !CaravanUtility.IsOwner(pawn, Faction.OfPlayer)) continue;
                    people.Add(pawn);
                    if (i < trad.CountToTransfer) picked.Add(pawn);
                }
            }
            seller = Best(picked);
            sellerPicked = seller != null;
            if (!sellerPicked) seller = Best(people);
            noSeller = seller == null ? "PWS_NoSeller".Translate(Name)
                : picked.Count > 0 && !sellerPicked ? "PWS_NoSellerPicked".Translate(Name)
                : null;
        }

        Pawn Best(List<Pawn> pawns)
        {
            StatDef stat = StatDefOf.TradePriceImprovement;
            return pawns.Where(p => !p.Dead && !p.Downed && !p.InMentalState && !stat.Worker.IsDisabledFor(p) && p.CanTradeWith(settlement.Faction, settlement.TraderKind).Accepted)
                .MaxByWithFallback(p => p.GetStatValue(stat));
        }

        public string TipFor(Offer offer)
        {
            if (!offer.buys) return offer.neverSells ? "PWS_NeverSellsTip".Translate() : "PWS_WontBuyTip".Translate(Name);
            if (offer.tip == null)
                InSession(() => offer.tip = (sellerPicked ? "PWS_SellerPicked" : "PWS_SellerAny").Translate(seller.LabelShortCap) + "\n\n" + offer.tradeable.GetPriceTooltip(TradeAction.PlayerSells));
            return offer.tip;
        }

        // Prices read the trade in progress. It is set only while they are worked out, then put back.
        void InSession(Action action)
        {
            ITrader trader = TradeSession.trader;
            Pawn negotiator = TradeSession.playerNegotiator;
            bool gift = TradeSession.giftMode;
            try
            {
                TradeSession.trader = settlement;
                TradeSession.playerNegotiator = seller;
                TradeSession.giftMode = false;
                action();
            }
            finally
            {
                TradeSession.trader = trader;
                TradeSession.playerNegotiator = negotiator;
                TradeSession.giftMode = gift;
            }
        }

        static void Warn(Thing thing, Exception e) => Log.WarningOnce("[Pack What Sells] no price for " + thing + ": " + e, thing.def.shortHash ^ 0x54435443);
    }
}
