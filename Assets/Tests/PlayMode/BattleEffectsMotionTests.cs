using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ProjectLC.Battle.Tests
{
    // Reflection keeps the existing Assembly-CSharp runtime intact; no production asmdef migration.
    [Category("P1")]
    public sealed class BattleEffectsMotionTests
    {
        object screen,view,state;
        MonoBehaviour effects;
        Array heroes,enemies;
        Type actionType,effectType;
        Type setupType;
        object savedLoadout;
        static object Field(object owner,string name)=>owner.GetType().GetField(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).GetValue(owner);
        static object Property(object owner,string name)=>owner.GetType().GetProperty(name).GetValue(owner);
        static void Set(object owner,string name,object value)=>owner.GetType().GetField(name).SetValue(owner,value);
        static IEnumerator Finish(IEnumerator sequence,Action done){yield return sequence;done();}
        [UnitySetUp]
        public IEnumerator Prepare()
        {
            setupType=Type.GetType("ProjectLC.Battle.BattleSetup, Assembly-CSharp",true);
            savedLoadout=setupType.GetProperty("Selected").GetValue(null);
            setupType.GetMethod("Select").Invoke(null,new[]{Activator.CreateInstance(setupType.Assembly.GetType("ProjectLC.Battle.BattleLoadout"))});
            yield return SceneManager.LoadSceneAsync("SampleScene");
            screen=UnityEngine.Object.FindObjectsByType<MonoBehaviour>().First(x=>x.GetType().FullName=="ProjectLC.Battle.BattleScreen");
            double limit=Time.realtimeSinceStartupAsDouble+15;
            while((bool)Property(screen,"IsPresenting")&&Time.realtimeSinceStartupAsDouble<limit)yield return null;
            Assert.IsFalse((bool)Property(screen,"IsPresenting"),"Scene startup must finish.");
            view=Field(screen,"view");state=Property(screen,"State");effects=(MonoBehaviour)Field(view,"Effects");
            heroes=(Array)Field(view,"Heroes");enemies=(Array)Field(view,"Enemies");
            var runtime=screen.GetType().Assembly;actionType=runtime.GetType("ProjectLC.Battle.BattleAction");effectType=runtime.GetType("ProjectLC.Battle.BattleEffect");
        }
        [TearDown] public void RestoreLoadout(){if(setupType!=null&&savedLoadout!=null)setupType.GetMethod("Select").Invoke(null,new[]{savedLoadout});}
        [UnityTest]
        public IEnumerator MeleeReturnsWhileImpactIsVisibleForBothOutcomes()
        {
            foreach(int rank in new[]{1,5})foreach(bool lethal in new[]{false,true})yield return Observe(rank,lethal,false);
        }
        [UnityTest]
        public IEnumerator CancellingDuringEarlyReturnRestoresTheOriginalPose()
        {yield return Observe(5,false,true);}
        [UnityTest]
        public IEnumerator VictorySkipsBuffCardsAndTransitionsWithoutTheExtraPause()
        {
            var runtime=screen.GetType().Assembly;
            var unitArray=(Array)Property(state,"Enemies");
            foreach(var enemy in unitArray){Set(enemy,"Health",1);Set(enemy,"Marked",true);Set(enemy,"Attack",0);}
            var heroArray=(Array)Property(state,"Heroes");Set(heroArray.GetValue(0),"Block",0);Set(heroArray.GetValue(0),"Passive",Enum.Parse(runtime.GetType("ProjectLC.Battle.BattlePassive"),"Vanguard"));
            var hands=(Array)Property(state,"Hands");
            void Hand(int hero,params string[] ids){var hand=(IList)hands.GetValue(hero);hand.Clear();foreach(var id in ids)hand.Add(id);}
            Hand(0,"cleave","guard");Hand(2,"spark");
            screen.GetType().GetMethod("Render").Invoke(screen,new object[]{true,false});
            foreach(var id in new[]{"cleave","guard","spark"})screen.GetType().GetMethod("QueueCard").Invoke(screen,new object[]{id,0});
            screen.GetType().GetMethod("Advance").Invoke(screen,null);
            double limit=Time.realtimeSinceStartupAsDouble+12,downAt=-1;bool buffFlash=false;
            while((int)Property(state,"Wave")==0&&Time.realtimeSinceStartupAsDouble<limit)
            {
                bool down=true;for(int i=0;i<unitArray.Length;i++)down&=(float)Property(Field(enemies.GetValue(i),"Illustration"),"DefeatProgress")>=1;
                if(down&&downAt<0)downAt=Time.realtimeSinceStartupAsDouble;
                if(downAt>=0)buffFlash|=((Component)Field(effects,"floatingValue")).gameObject.activeSelf&&((string)Property(Field(effects,"floatingValue"),"text")).Contains("보호막 +");
                yield return null;
            }
            Assert.AreEqual(1,Property(state,"Wave"));Assert.GreaterOrEqual(downAt,0,"All real area hits and deaths were shown.");
            Assert.Less(Time.realtimeSinceStartupAsDouble-downAt,.55,"No extra victory wait or trailing passive animation.");Assert.IsFalse(buffFlash);
            Assert.AreEqual(8,Property(state,"Energy"),"Only the two unused cost-one cards are refunded; the used cleave is charged.");
            Assert.AreEqual(0,Field(heroArray.GetValue(0),"Block"));
            Assert.AreEqual(0,((ICollection)Property(Property(screen,"Plan"),"Cards")).Count);
        }
        IEnumerator Observe(int rank,bool lethal,bool cancel)
        {
            var actor=heroes.GetValue(0);var target=enemies.GetValue(0);
            var actorArt=(Graphic)Field(actor,"Illustration");var targetArt=(Graphic)Field(target,"Illustration");
            targetArt.GetType().GetMethod("SetDefeat").Invoke(targetArt,new object[]{0f,0f});
            target.GetType().GetMethod("SetHealth").Invoke(target,new object[]{1f,false});
            var body=actorArt.rectTransform;var home=body.localPosition;var rotation=body.localRotation;var scale=body.localScale;
            var action=Activator.CreateInstance(actionType);
            Set(action,"ActorIndex",0);Set(action,"TargetIndex",0);Set(action,"EnemyTarget",true);Set(action,"AttackDamage",8);Set(action,"Damage",8);Set(action,"HealthAfter",lethal?0:16);Set(action,"ChainLength",rank);Set(action,"Effect",Enum.Parse(effectType,"Slash"));
            var actions=Array.CreateInstance(actionType,1);actions.SetValue(action,0);
            var sequence=(IEnumerator)effects.GetType().GetMethod("Play").Invoke(effects,new object[]{actions,heroes,enemies,state,Field(view,"Hint"),null,0});
            var hit=(Graphic)Field(effects,"impact");bool done=false,contact=false,returnedDuringImpact=false,healthAtContact=false,deathAtContact=!lethal;
            Vector3 strike=Vector3.zero;double limit=Time.realtimeSinceStartupAsDouble+5;
            var routine=effects.StartCoroutine(Finish(sequence,()=>done=true));
            try
            {
                while(!done&&Time.realtimeSinceStartupAsDouble<limit)
                {
                    if(!contact&&hit.gameObject.activeSelf)
                    {
                        contact=true;strike=body.localPosition;
                        healthAtContact=Mathf.Abs(((RectTransform)Field(target,"HealthFill")).anchorMax.x-(lethal?0:16f/24))<.0001f;
                        deathAtContact=!lethal||(float)Property(targetArt,"DefeatProgress")>0;
                    }
                    if(contact&&hit.gameObject.activeSelf&&hit.color.a>.01f&&Vector3.Distance(strike,body.localPosition)>1)
                    {returnedDuringImpact=true;if(cancel)break;}
                    yield return null;
                }
                Assert.IsTrue(contact&&healthAtContact&&deathAtContact,"HP/death begin at contact.");
                Assert.IsTrue(returnedDuringImpact,"Return starts during the visible hit reaction, not after it.");
                if(cancel){effects.StopCoroutine(routine);effects.GetType().GetMethod("Cancel").Invoke(effects,null);}
                else Assert.IsTrue(done,"The action must finish.");
                Assert.Less(Vector3.Distance(home,body.localPosition),.001f);
                Assert.Less(Quaternion.Angle(rotation,body.localRotation),.01f);
                Assert.Less(Vector3.Distance(scale,body.localScale),.001f);
                Assert.AreEqual(0f,(float)Property(actorArt,"CombatPose"));
            }
            finally {effects.StopCoroutine(routine);effects.GetType().GetMethod("Cancel").Invoke(effects,null);}
        }
    }
}
