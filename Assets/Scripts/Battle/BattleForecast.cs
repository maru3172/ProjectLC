using System;
using System.Collections.Generic;
using System.Linq;

namespace ProjectLC.Battle
{
    // One relay belongs to the queue. Character passives and status effects only affect real card values.
    public sealed class BattleForecast
    {
        public sealed class Step
        {
            public bool Applied, RetainedAfterVictory;
            public int Damage, BaseDamage, HealthDamage, BonusDamage, Kills, Shield, Power, Counter, Poison, Target;
            public float ChainBonusPercent;
            public string Combo = "", Warning = "", Passive = "";
            public readonly List<int> Sources = new List<int>();
            public readonly List<int> Consumers = new List<int>();
            public int ChainLength {get; internal set;}
            public bool Visible => Applied || RetainedAfterVictory;
            public bool IsLinked => Visible && ChainLength>0;
        }
        static readonly string[] ComboSeparator={" + "};
        public Step[] Steps {get;}
        public int ChainLength {get;private set;}
        public int ComboCount => ChainLength;
        public int HealthDamage => Steps.Sum(step=>step.HealthDamage);
        public int BonusDamage => Steps.Sum(step=>step.BonusDamage);
        public int Kills => Steps.Sum(step=>step.Kills);
        public int UnusedCardCost {get;private set;}

        public BattleForecast(BattleState state,IEnumerable<QueuedCard> queue)
        {
            var cards=queue.ToArray();Steps=cards.Select(_=>new Step()).ToArray();
            var copy=state.CopyForPreview();
            // Joined into the step strings right away, so one pair of lists serves every step.
            var labels=new List<string>();var passives=new List<string>();
            int previous=-1,plannedChain=copy.ChainLength;ChainLength=copy.ChainLength;
            for(int i=0;i<cards.Length;i++)
            {
                var step=Steps[i];var item=cards[i];var card=copy.ResolveCard(item.CardId);
                if(card==null){step.Warning="카드 없음";continue;}
                step.Target=BattlePlan.ResolveTarget(copy,item);
                if(copy.Phase==BattlePhase.Reward||copy.Phase==BattlePhase.Victory)
                {
                    // Preserve the reserved visual chain without adding unapplied damage or spending costs.
                    step.RetainedAfterVictory=true;step.Target=item.Target;
                    step.ChainLength=plannedChain=BattleChain.NextLength(plannedChain,card);
                    step.ChainBonusPercent=BattleChain.Strengthens(card)?BattleChain.BonusPercent(step.ChainLength,card):0;
                    if(!step.IsLinked)previous=-1;
                    if(previous>=0){step.Sources.Add(previous);Steps[previous].Consumers.Add(i);}
                    previous=step.IsLinked?i:-1;
                    if(copy.Phase==BattlePhase.Reward)UnusedCardCost+=card.Cost;
                    step.Warning="전투 종료 후 미실행";
                    continue;
                }
                if(!copy.Play(item.CardId,step.Target))
                {
                    if(copy.Phase==BattlePhase.Reward)UnusedCardCost+=card.Cost;
                    step.Warning=copy.Phase!=BattlePhase.Player?"전투 종료 후 미실행":"실행 불가 · 대상 확인";
                    continue;
                }
                step.Applied=true;step.ChainLength=plannedChain=copy.ChainLength;ChainLength=copy.ChainLength;
                if(!step.IsLinked)previous=-1;
                if(previous>=0){step.Sources.Add(previous);Steps[previous].Consumers.Add(i);}
                previous=step.IsLinked?i:-1;
                labels.Clear();passives.Clear();
                foreach(var action in copy.DrainActions())
                {
                    if(action.PassiveName!=null&&!passives.Contains(action.PassiveName))passives.Add(action.PassiveName);
                    step.Shield=Math.Max(step.Shield,action.Shield);
                    step.Power=Math.Max(step.Power,action.AppliedPower);
                    step.Counter=Math.Max(step.Counter,action.AppliedCounter);
                    step.Poison=Math.Max(step.Poison,action.AppliedPoison);
                    step.ChainBonusPercent=Math.Max(step.ChainBonusPercent,action.ChainBonusPercent);
                    step.BaseDamage+=action.AttackDamage-action.BonusDamage;
                    step.Damage+=action.AttackDamage;step.BonusDamage+=action.BonusDamage;
                    if(action.EnemyTarget){step.HealthDamage+=action.Damage;if(action.HealthAfter==0)step.Kills++;}
                    if(string.IsNullOrEmpty(action.Combo))continue;
                    foreach(var label in action.Combo.Split(ComboSeparator,StringSplitOptions.RemoveEmptyEntries))
                        if(!labels.Contains(label))labels.Add(label);
                }
                step.Passive=string.Join(" · ",passives);step.Combo=string.Join(" + ",labels);
            }
        }
    }
}
