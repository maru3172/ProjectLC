using System;
using System.Collections.Generic;
using System.Linq;

namespace ProjectLC.Battle
{
    public sealed class QueuedCard
    {
        public string CardId { get; }
        public int Target { get; internal set; }
        public QueuedCard(string cardId, int target) { CardId = cardId; Target = target; }
    }

    // Reservations never mutate the battle. Actual costs are paid once, during resolution.
    public sealed class BattlePlan
    {
        public const int MaxQueuedCards = 5;
        readonly BattleState state;
        readonly List<QueuedCard> cards = new List<QueuedCard>();
        public IReadOnlyList<QueuedCard> Cards => cards;
        public int AvailableEnergy => CalculateEnergy(state.Energy);
        public BattlePlan(BattleState state) { this.state = state ?? throw new ArgumentNullException(nameof(state)); }
        public bool Contains(string id) => cards.Any(c => c.CardId == id);
        int CalculateEnergy(int start)
        {
            foreach (var item in cards)
            {
                var card = state.ResolveCard(item.CardId);
                if (start < card.Cost) return -1;
                start = Math.Min(9, start - card.Cost + card.Energy);
            }
            return start;
        }
        public bool CanAdd(string id)
        {
            var card = state.ResolveCard(id);
            return card != null && card.Hero>=0 && card.Hero<state.Heroes.Length && cards.Count < MaxQueuedCards && state.Phase == BattlePhase.Player && state.Heroes[card.Hero].IsAlive
                && state.Hands[card.Hero].Contains(id) && !Contains(id) && AvailableEnergy >= card.Cost;
        }
        public bool Enqueue(string id, int target)
        {
            if (!CanAdd(id) || !ValidTarget(state.ResolveCard(id), target)) return false;
            cards.Add(new QueuedCard(id, target)); return true;
        }
        public bool SetTarget(int index, int target)
        {
            if (index < 0 || index >= cards.Count || !ValidTarget(state.ResolveCard(cards[index].CardId), target)) return false;
            cards[index].Target = target; return true;
        }
        bool ValidTarget(BattleCard card, int target)
        {
            if (card.Target != CardTarget.Enemy && card.Target != CardTarget.Ally) return true;
            var units = card.Target == CardTarget.Enemy ? state.Enemies : state.Heroes;
            return target >= 0 && target < units.Length && units[target].IsAlive;
        }
        public bool Remove(int index)
        {
            if (index < 0 || index >= cards.Count) return false;
            cards.RemoveAt(index);
            // Removing energy generation can make later reservations unaffordable. Return those too.
            int available = state.Energy;
            for (int i = 0; i < cards.Count;)
            {
                var c = state.ResolveCard(cards[i].CardId);
                if (available < c.Cost) { cards.RemoveAt(i); continue; }
                available = Math.Min(9, available - c.Cost + c.Energy); i++;
            }
            return true;
        }
        public bool CanExchange(string id) => state.Phase == BattlePhase.Player && !Contains(id) && state.Energy >= 1
            && CalculateEnergy(state.Energy - 1) >= 0 && state.ExchangeOptions(id).Length > 0;
        // Enemy slots are equally spaced. Keep the original target as the distance origin.
        public static int ResolveTarget(BattleState state,QueuedCard item)
        {
            var card=state.ResolveCard(item.CardId);
            if(card==null||card.Target!=CardTarget.Enemy)return item.Target;
            if(item.Target>=0&&item.Target<state.Enemies.Length&&state.Enemies[item.Target].IsAlive)return item.Target;
            if(item.Target<0||item.Target>=state.Enemies.Length)return Array.FindIndex(state.Enemies,enemy=>enemy.IsAlive);
            int nearest=-1;
            for(int i=0;i<state.Enemies.Length;i++)
            {
                if(!state.Enemies[i].IsAlive)continue;
                // Ascending traversal keeps the left slot on an equal-distance tie.
                if(nearest<0||Math.Abs(i-item.Target)<Math.Abs(nearest-item.Target))nearest=i;
            }
            return nearest;
        }
        public void Clear() => cards.Clear();
    }
}



