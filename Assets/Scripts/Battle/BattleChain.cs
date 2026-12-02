using System;

namespace ProjectLC.Battle
{
    public static class BattleChain
    {
        public const int MaximumLength = 5;
        public const int PercentPerLink = 25;
        public static int Length(int length) => Math.Max(0, Math.Min(MaximumLength, length));
        static int BonusHalfPercent(int length,BattleCard card) => Math.Max(0,Length(length)-1)*PercentPerLink*(card!=null&&card.StartsChain?1:2);
        public static float BonusPercent(int length,BattleCard card=null) => BonusHalfPercent(length,card)*.5f;
        public static int NextLength(int current,BattleCard card) => card==null?Length(current):Math.Min(MaximumLength,Math.Max(0,current)+1);
        public static int Scale(int amount, int length,BattleCard card=null)
        {
            if (amount <= 0) return 0;
            return (int)Math.Min(int.MaxValue, ((long)amount * (200 + BonusHalfPercent(length,card)) + 199) / 200);
        }
        public static bool Strengthens(BattleCard card) => card.Damage > 0 || card.Block > 0 || card.Power > 0 || card.Counter > 0 || card.Poison > 0;
    }
}
