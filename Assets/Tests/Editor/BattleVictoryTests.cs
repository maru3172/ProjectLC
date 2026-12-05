using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;

namespace ProjectLC.Battle.Tests
{
    [Category("P0")]
    public sealed class BattleVictoryTests
    {
        static Type Runtime(string name)=>Type.GetType("ProjectLC.Battle."+name+", Assembly-CSharp",true);
        static object Value(object owner,string name)=>owner.GetType().GetProperty(name)?.GetValue(owner)??owner.GetType().GetField(name).GetValue(owner);
        static void Set(object owner,string name,object value)=>owner.GetType().GetField(name).SetValue(owner,value);
        static object Call(object owner,string method,params object[] args)=>owner.GetType().GetMethod(method).Invoke(owner,args);
        static object State()=>Activator.CreateInstance(Runtime("BattleState"),new[]{(object)739,Activator.CreateInstance(Runtime("BattleLoadout"))});
        static object[] Units(object state,string name)=>((IEnumerable)Value(state,name)).Cast<object>().ToArray();
        static void Hand(object state,int hero,string card){var hand=(IList)((Array)Value(state,"Hands")).GetValue(hero);hand.Clear();hand.Add(card);}
        static object[] Actions(object state)=>((IEnumerable)Call(state,"DrainActions")).Cast<object>().ToArray();
        static void KillWithPreparedCleave(object state)
        {foreach(var e in Units(state,"Enemies")){Set(e,"Health",1);Set(e,"Marked",true);}Hand(state,0,"cleave");Assert.IsTrue((bool)Call(state,"Play","cleave",0));}
        [Test] public void WinningPreparedCleaveDoesNotGrantOrAnnouncePostHitShield()
        {
            var s=State();KillWithPreparedCleave(s);var a=Actions(s);
            Assert.AreEqual("Reward",Value(s,"Phase").ToString());Assert.AreEqual(0,Value(Units(s,"Heroes")[0],"Block"));
            Assert.AreEqual(Units(s,"Enemies").Length,a.Length);Assert.IsTrue(a.All(x=>(bool)Value(x,"EnemyTarget")&&Value(x,"PassiveName")==null));
        }
        [Test] public void NonlethalPreparedStrikeKeepsItsSingleShieldEffect()
        {
            var s=State();foreach(var e in Units(s,"Enemies"))Set(e,"Health",1000);Set(Units(s,"Enemies")[0],"Marked",true);Hand(s,0,"slash");Call(s,"Play","slash",0);
            var a=Actions(s);Assert.AreEqual(3,Value(Units(s,"Heroes")[0],"Block"));Assert.AreEqual(2,a.Length);
            Assert.IsNull(Value(a.Single(x=>(bool)Value(x,"EnemyTarget")),"PassiveName"));Assert.AreEqual("전열의 응답",Value(a.Single(x=>!(bool)Value(x,"EnemyTarget")),"PassiveName"));
        }
        [Test] public void KillingOneEnemyStillGrantsShieldWhenAnotherSurvives()
        {
            var s=State();var enemies=Units(s,"Enemies");Set(enemies[0],"Health",1);Set(enemies[0],"Marked",true);Set(enemies[1],"Health",1000);Hand(s,0,"slash");Call(s,"Play","slash",0);
            Assert.AreEqual("Player",Value(s,"Phase").ToString());Assert.AreEqual(3,Value(Units(s,"Heroes")[0],"Block"));Assert.AreEqual(2,Actions(s).Length);
        }
        [Test] public void PrecisionDamageStillParticipatesInTheKillingStrike()
        {
            var baseline=State();var actor=Units(baseline,"Heroes")[1];Set(actor,"Passive",Enum.Parse(Runtime("BattlePassive"),"None"));Set(Units(baseline,"Enemies")[0],"Health",1000);Set(Units(baseline,"Enemies")[0],"Marked",true);Hand(baseline,1,"quickshot");Call(baseline,"Play","quickshot",0);int damage=(int)Value(Actions(baseline)[0],"AttackDamage");
            var s=State();foreach(var e in Units(s,"Enemies"))Set(e,"Health",0);Set(Units(s,"Enemies")[0],"Health",damage+1);Set(Units(s,"Enemies")[0],"Marked",true);Set(Units(s,"Heroes")[1],"Passive",Enum.Parse(Runtime("BattlePassive"),"Precision"));Hand(s,1,"quickshot");Call(s,"Play","quickshot",0);
            var action=Actions(s)[0];Assert.AreEqual(damage+2,Value(action,"AttackDamage"));Assert.AreEqual(0,Value(action,"HealthAfter"));Assert.AreEqual("Reward",Value(s,"Phase").ToString());
        }
        [Test] public void FinalEncounterFinishesWithoutPostVictoryEffects()
        {
            var s=State();for(int i=0;i<2;i++){KillWithPreparedCleave(s);Actions(s);Assert.IsTrue((bool)Call(s,"NextWave",0));}
            KillWithPreparedCleave(s);Assert.AreEqual("Victory",Value(s,"Phase").ToString());Assert.AreEqual(0,Value(Units(s,"Heroes")[0],"Block"));Assert.IsTrue(Actions(s).All(a=>(bool)Value(a,"EnemyTarget")));
        }
        [Test] public void CounterVictoryStopsRemainingTargetsOfAnEnemyAreaAttack()
        {
            var s=State();var enemies=Units(s,"Enemies");foreach(var e in enemies)Set(e,"Health",0);Set(enemies[0],"Health",1);Set(enemies[0],"AttacksAll",true);Set(enemies[0],"Attack",1);Set(Units(s,"Heroes")[0],"Counter",10);
            Call(s,"EndTurn");var a=Actions(s);Assert.AreEqual("Reward",Value(s,"Phase").ToString());Assert.AreEqual(2,a.Length);Assert.AreEqual(1,a.Count(x=>(bool)Value(x,"EnemyActor")));
        }
        [Test] public void AnAlreadyUsedCardIsNotRolledBackWhenCombatEnds()
        {
            var s=State();Hand(s,0,"guard");Assert.IsTrue((bool)Call(s,"Play","guard",0));Actions(s);
            int paidEnergy=(int)Value(s,"Energy");int shield=(int)Value(Units(s,"Heroes")[0],"Block");
            KillWithPreparedCleave(s);Assert.AreEqual(shield,Value(Units(s,"Heroes")[0],"Block"));
            Assert.AreEqual(paidEnergy-(int)Value(Call(s,"ResolveCard","cleave"),"Cost"),Value(s,"Energy"),"Used guard and cleave costs remain spent.");
            Call(s,"NextWave",0);Assert.AreEqual(0,Value(Units(s,"Heroes")[0],"Block"),"The existing encounter reset still applies.");
        }
    }
}
