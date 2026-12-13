// Works out what the destination of a form caravan window buys and what it pays. This only happens when the route or the people
// picked change, not every frame. It never looks at the settlement's stock, because that would start its restock timer.
using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace CaravanPriceTags
{
    sealed class Offer
    {
        public Tradeable tradeable;
        public bool buys;
        public bool neverSells;     // no trader takes it, for example because it's rotten or biocoded
        public bool sellerRefuses;  // a slave, and the seller's ideoligion is against selling those
        public float price = -1f;   // stays at -1 when nobody can do the selling
        public string tip;
        public List<Thing> refused; // single things no trader takes, in a row that does sell
    }

    sealed class TradeView
    {
        public bool trades; // whether the destination is a settlement that trades with the colony right now
        public Settlement settlement;
        public List<TransferableOneWay> all;
        public List<TransferableOneWayWidget> lists; // the ones showing items, not pawns
        public bool countsDirty;
        public string noSeller; // the text to show while none of the people picked can sell there
        public float total;
        public string totalTip, warning, warningList; // kept as text, the things themselves are gone in the window's last frame

        PlanetTile tile = PlanetTile.Invalid;
        readonly Dictionary<TransferableOneWay, Offer> offers = new Dictionary<TransferableOneWay, Offer>();
        readonly HashSet<TransferableOneWay> hidden = new HashSet<TransferableOneWay>(); // rows the checkbox took out of the lists
        Pawn seller;
        bool sellerPicked, changed;

        public string Name => settlement.LabelCap;

        public bool TryGetOffer(TransferableOneWay trad, out Offer offer) => offers.TryGetValue(trad, out offer);

        public bool Hides(TransferableOneWay trad)
        {
            if (!offers.TryGetValue(trad, out Offer offer) || offer.buys || trad.CountToTransfer > 0) return false;
            hidden.Add(trad);
            return true;
        }

        public void RefreshLists()
        {
            hidden.Clear();
            lists.ForEach(Patches.Recache);
        }

        public void SetItems(List<TransferableOneWay> transferables, List<TransferableOneWayWidget> itemLists)
        {
            all = transferables;
            lists = itemLists;
            changed = true;
        }

        public void Update(PlanetTile destination)
        {
            if (changed || destination != tile)
            {
                changed = false;
                tile = destination;
                Rebuild();
                RefreshLists();
            }
            else if (countsDirty && trades)
            {
                Pawn before = seller;
                bool pickedBefore = sellerPicked;
                PickSeller();
                if (seller != before || sellerPicked != pickedBefore) SetPrices();
                Count();
                // "Select everything" can pack a hidden row
                if (hidden.Any(trad => trad.CountToTransfer > 0)) RefreshLists();
            }
            countsDirty = false;
        }

        // After an error: no prices at all until the route or the items change, instead of half of them
        public void TurnOff()
        {
            trades = false;
            offers.Clear();
            hidden.Clear();
            lists?.ForEach(Patches.Recache);
        }

        void Rebuild()
        {
            offers.Clear();
            seller = null;
            settlement = tile.Valid ? Find.WorldObjects.SettlementAt(tile) : null;
            trades = CanTrade();
            if (!trades) return;
            PickSeller();
            if (seller == null) // nobody in the colony can trade there, like with the Empire before you have a permit
            {
                trades = false;
                return;
            }
            InSession(() =>
            {
                foreach (TransferableOneWay trad in all) AddOffer(trad);
            });
            SetPrices();
            Count();
        }

        // Same rules as CaravanArrivalAction_Trade.CanTradeWith
        bool CanTrade()
        {
            Faction faction = settlement?.Faction;
            return faction != null && faction != Faction.OfPlayer && !faction.def.permanentEnemy && !faction.HostileTo(Faction.OfPlayer)
                && settlement.TraderKind != null && settlement.TraderKind.tradeCurrency == TradeCurrency.Silver
                && !settlement.HasMap && settlement.CanTradeNow;
        }

        // Same rules as TradeDeal.AddAllTradeables. Colonists and silver are skipped, so their rows don't change.
        void AddOffer(TransferableOneWay trad)
        {
            if (!trad.HasAnyThing || trad.ThingDef == ThingDefOf.Silver) return;
            try
            {
                // A row can mix things that sell with ones that don't, like a biocoded rifle and a normal one
                Thing thing = trad.things.Find(t => TradeUtility.PlayerSellableNow(t, settlement)) ?? trad.things[0];
                Pawn pawn = thing as Pawn;
                if (pawn != null && CaravanUtility.IsOwner(pawn, Faction.OfPlayer)) return;
                Offer offer = new Offer { tradeable = pawn != null ? new Tradeable_Pawn() : new Tradeable() };
                offer.tradeable.AddThing(thing, Transactor.Colony);
                offer.neverSells = !TradeUtility.PlayerSellableNow(thing, settlement);
                offer.buys = !offer.neverSells && offer.tradeable.TraderWillTrade;
                if (offer.buys && trad.things.Count > 1)
                {
                    List<Thing> refused = trad.things.FindAll(t => !TradeUtility.PlayerSellableNow(t, settlement));
                    if (refused.Count > 0) offer.refused = refused;
                }
                offers[trad] = offer;
            }
            catch (Exception e)
            {
                Warn(trad.things[0], e);
            }
        }

        void SetPrices() => InSession(() =>
        {
            foreach (Offer offer in offers.Values)
            {
                offer.tip = null;
                offer.price = -1f;
                offer.sellerRefuses = false;
                if (!offer.buys || seller == null) continue;
                // Needs a new tradeable each time, because the old one remembers its first price
                Thing thing = offer.tradeable.thingsColony[0];
                offer.tradeable = thing is Pawn ? new Tradeable_Pawn() : new Tradeable();
                offer.tradeable.AddThing(thing, Transactor.Colony);
                try
                {
                    // Same rule as TradeUI.DrawTradeableRow
                    offer.sellerRefuses = ModsConfig.IdeologyActive && TransferableUIUtility.TradeIsPlayerSellingToSlavery(offer.tradeable, settlement.Faction)
                        && !new HistoryEvent(HistoryEventDefOf.SoldSlave, seller.Named(HistoryEventArgsNames.Doer)).DoerWillingToDo();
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
            List<TransferableOneWay> packed = all.Where(trad => trad.HasAnyThing && trad.CountToTransfer > 0 && offers.ContainsKey(trad) && Patches.IsItem(trad)).ToList();
            List<TransferableOneWay> sells = packed.Where(trad => offers[trad].price >= 0f && Sells(trad) > 0).OrderByDescending(Earns).ToList();
            List<TransferableOneWay> left = packed.Where(trad => Refused(trad) > 0).ToList();
            total = sells.Sum(Earns);
            string packedList = sells.Select(trad => Named(offers[trad].tradeable.thingsColony[0], Sells(trad)) + ": " + Earns(trad).ToStringMoney()).ToLineList();
            totalTip = (packedList.NullOrEmpty() ? "" : packedList + "\n\n") + "CPT_PaysTip".Translate(Name);
            warningList = left.Select(trad => Named(offers[trad].refused?[0] ?? trad.AnyThing, Refused(trad))).ToLineList();
            // Counts rows, not pieces: 40 bioferrite and 20 granite blocks are 2 items
            warning = left.Count == 0 ? null
                : left.Count == 1 ? "CPT_WontSellOne".Translate(offers[left[0]].refused?[0].LabelCapNoCount ?? left[0].AnyThing.GetInnerIfMinified().def.LabelCap.Resolve())
                : "CPT_WontSellMany".Translate(left.Count);
        }

        static string Named(Thing thing, int count) => thing.LabelCapNoCount + " x" + count;

        float Earns(TransferableOneWay trad) => offers[trad].price * Sells(trad);

        int Sells(TransferableOneWay trad) => trad.CountToTransfer - Refused(trad);

        // How many of the packed ones won't sell. Colonists carry whichever is closest, so a mixed row expects the worst.
        int Refused(TransferableOneWay trad)
        {
            Offer offer = offers[trad];
            if (!offer.buys) return trad.CountToTransfer;
            return offer.refused == null ? 0 : Math.Min(trad.CountToTransfer, offer.refused.Sum(thing => thing.stackCount));
        }

        // Same rules as BestCaravanPawnUtility.FindBestNegotiator. Uses the people picked, or everyone listed if nobody is yet.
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
            noSeller = picked.Count > 0 && !sellerPicked ? "CPT_NoSellerPicked".Translate(Name) : null;
        }

        Pawn Best(List<Pawn> pawns)
        {
            StatDef stat = StatDefOf.TradePriceImprovement;
            return pawns.Where(p => !p.Dead && !p.Downed && !p.InMentalState && !stat.Worker.IsDisabledFor(p) && p.CanTradeWith(settlement.Faction, settlement.TraderKind).Accepted)
                .MaxByWithFallback(p => p.GetStatValue(stat));
        }

        public string TipFor(Offer offer)
        {
            if (!offer.buys) return offer.neverSells ? "CPT_NeverSellsTip".Translate() : "CPT_WontBuyTip".Translate(Name);
            if (offer.sellerRefuses) return "NegotiatorWillNotTradeSlavesTip".Translate(seller, seller.Ideo.name);
            if (offer.tip == null)
                InSession(() => offer.tip = (sellerPicked ? "CPT_SellerPicked" : "CPT_SellerAny").Translate(seller.LabelShortCap) + "\n\n" + offer.tradeable.GetPriceTooltip(TradeAction.PlayerSells));
            return offer.tip;
        }

        // The game's price code reads the current trade, so this sets one up and puts the old one back afterwards.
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

        static void Warn(Thing thing, Exception e) => Log.WarningOnce("[Caravan Price Tags] no price for " + thing + ": " + e, thing.def.shortHash ^ 0x54435443);
    }
}
