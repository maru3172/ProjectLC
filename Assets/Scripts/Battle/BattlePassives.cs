namespace ProjectLC.Battle
{
    public enum BattlePassive { None, Vanguard, Trail, Resonance, Retaliation, Blessing, Precision }

    public sealed class BattlePassiveDefinition
    {
        public BattlePassive Id { get; }
        public string Name { get; }
        public string Description { get; }
        public int Amount { get; }
        public bool OncePerTurn { get; }
        public BattlePassiveDefinition(BattlePassive id,string name,string description,int amount,bool oncePerTurn=false)
        {Id=id;Name=name;Description=string.Format(description,amount);Amount=amount;OncePerTurn=oncePerTurn;}
    }

    // Preserve the existing static data across Play Mode sessions without domain reload.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class BattlePassives
    {
        // First balance draft: all character-specific values and player-facing rules live here.
        public static readonly BattlePassiveDefinition[] All = {
            new BattlePassiveDefinition(BattlePassive.None,"없음","",0),
            new BattlePassiveDefinition(BattlePassive.Vanguard,"전열의 응답","표식·취약 상태인 적을 공격하면 자신에게 보호막 {0}. 카드당 1회.",3),
            new BattlePassiveDefinition(BattlePassive.Trail,"추적의 실마리","턴당 1회, 단일 공격 후 생존한 표식 없는 적에게 표식 부여.",1,true),
            new BattlePassiveDefinition(BattlePassive.Resonance,"별빛 공명","공격 강화를 부여할 때 같은 아군에게 보호막 {0} 추가.",3),
            new BattlePassiveDefinition(BattlePassive.Retaliation,"견고한 연결","보호막을 부여할 때 같은 아군에게 이번 턴 반격 {0} 추가.",2),
            new BattlePassiveDefinition(BattlePassive.Blessing,"이어지는 축복","자신이 카드로 부여하는 다음 공격 강화량 +{0}.",1),
            new BattlePassiveDefinition(BattlePassive.Precision,"약점 사격","표식 상태인 적에게 공격 피해 +{0}. 취약 배율 적용 전 합산.",2)
        };
        public static BattlePassiveDefinition Get(BattlePassive id) => System.Array.Find(All,p=>p.Id==id)??All[0];
        public static string CardHint(BattleUnit hero,BattleCard card)
        {
            var passive=Get(hero.Passive);
            if(hero.Passive==BattlePassive.Vanguard&&card.Damage>0)return "표식·취약 공격 → 자신 보호막 +"+passive.Amount;
            if(hero.Passive==BattlePassive.Trail&&card.Target==CardTarget.Enemy&&card.Damage>0&&!card.Mark)return hero.PassiveUsed?"패시브 사용 완료 · 다음 턴 회복":"생존한 적에게 표식 · 턴당 1회";
            if(hero.Passive==BattlePassive.Resonance&&card.Power>0)return "강화 대상에게 보호막 +"+passive.Amount;
            if(hero.Passive==BattlePassive.Retaliation&&card.Block>0)return "보호막 대상에게 반격 +"+passive.Amount;
            if(hero.Passive==BattlePassive.Blessing&&card.Power>0)return "공격 강화량 +"+passive.Amount;
            if(hero.Passive==BattlePassive.Precision&&card.Damage>0)return "표식 대상 피해 +"+passive.Amount;
            return "";
        }
    }
}
