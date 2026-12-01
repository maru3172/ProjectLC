using System;

namespace ProjectLC.Battle
{
    public static class BattleChain
    {
        public const int MaximumLength = 5;
        public const int PercentPerLink = 25;
        public static int Length(int length) => Math.Max(1, Math.Min(MaximumLength, length));
        public static int BonusPercent(int length) => (Length(length) - 1) * PercentPerLink;
        public static int Scale(int amount, int length)
        {
            if (amount <= 0) return 0;
            return (int)Math.Min(int.MaxValue, ((long)amount * (100 + BonusPercent(length)) + 99) / 100);
        }
        public static bool Strengthens(BattleCard card) => card.Damage > 0 || card.Block > 0 || card.Power > 0 || card.Counter > 0 || card.Poison > 0;
    }
}
