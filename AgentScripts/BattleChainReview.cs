using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ProjectLC.Battle;
using TMPro;
using UnityEngine;

public static class BattleChainReview
{
    const string Root="Docs/WorkLogs/Evidence/2026-12-02_연계역할";
    static async Task Until(Func<bool> condition)
    {
        var limit=DateTime.UtcNow.AddSeconds(25);
        while(!condition()&&DateTime.UtcNow<limit)await Task.Delay(8);
        if(!condition())throw new TimeoutException("Chain review timed out.");
    }
    static T Field<T>(object value,string name)=>(T)value.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(value);
    static void Hand(BattleState state,int hero,params string[] cards){state.Hands[hero].Clear();state.Hands[hero].AddRange(cards);}
    static async Task Prepare(BattleScreen screen)
    {
        screen.Restart();await Until(()=>!screen.IsPresenting);
        foreach(var e in screen.State.Enemies){e.Health=e.MaxHealth=150;e.Attack=0;}
        Hand(screen.State,0,"recover","guard","thrust");Hand(screen.State,1,"shot","quickshot");Hand(screen.State,2,"spark");screen.Render();
        screen.QueueCard("recover",0);screen.QueueCard("guard",0);screen.QueueCard("thrust",0);screen.QueueCard("spark",1);
        screen.SelectHero(1);await Task.Delay(450);
    }
    public static async Task<object> Baseline()
    {
        var output=Root+"/before";Directory.CreateDirectory(output);
        var screen=UnityEngine.Object.FindAnyObjectByType<BattleScreen>();
        if(screen==null||!Application.isPlaying)throw new InvalidOperationException("Run in battle Play Mode.");
        await Prepare(screen);ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/hand-next-five.png"));await Task.Delay(80);
        screen.QueueCard("shot",0);var forecast=new BattleForecast(screen.State,screen.Plan.Cards);
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/queue-five.png"));await Task.Delay(80);
        var view=Field<BattleScreen.Bindings>(screen,"view");screen.Advance();
        await Until(()=>view.Effects.ChainLength==5&&view.Effects.IsComboImpact);await Task.Delay(70);
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/impact-five.png"));await Until(()=>!screen.IsPresenting);
        var report=new Before{Damage=forecast.Steps.Select(x=>x.Damage).ToArray(),Shield=forecast.Steps.Select(x=>x.Shield).ToArray(),Power=forecast.Steps.Select(x=>x.Power).ToArray(),FinalEnemyHealth=screen.State.Enemies[0].Health};
        File.WriteAllText(output+"/measurements.json",JsonUtility.ToJson(report,true));
        screen.Restart();await Until(()=>!screen.IsPresenting);
        return new{suite="Chain feedback baseline",damage=report.Damage,shield=report.Shield,power=report.Power,enemyHealth=report.FinalEnemyHealth,output};
    }
    [Serializable] public sealed class Before{public int[] Damage,Shield,Power;public int FinalEnemyHealth;}
    static int checks;
    static void Check(bool value,string reason){if(!value)throw new InvalidOperationException(reason);checks++;}
    static BattleState State()
    {
        var state=new BattleState(739);foreach(var e in state.Enemies){e.Health=e.MaxHealth=1000;e.Attack=0;}return state;
    }
    static BattleState At(int rank,string excluded)
    {
        var s=State();var ids=new[]{"recover","guard","thrust","quickshot","ward","poison"}.Where(id=>id!=excluded).ToArray();
        for(int i=0;i<rank-1;i++){var card=s.ResolveCard(ids[i]);Hand(s,card.Hero,ids[i]);if(!s.Play(ids[i],0))throw new InvalidOperationException("Cannot prepare actual queue rank.");}
        foreach(var h in s.Heroes){h.Block=h.Power=h.Counter=0;h.PassiveUsed=false;}
        foreach(var e in s.Enemies){e.Health=1000;e.Block=e.Vulnerable=e.Poison=0;e.Marked=false;}s.DrainActions();return s;
    }
    public static object Rules()
    {
        checks=0;var output=Root+"/contrast-02";Directory.CreateDirectory(output);
        int[] damage={8,10,12,14,16},shield={12,15,18,21,24},power={3,4,4,5,5},counter={8,10,12,14,16},poison={5,7,8,9,10},setupShield={5,6,7,7,8};
        Check(BattleState.Cards.Count(c=>c.StartsChain)==8&&BattleState.Cards.Count(c=>!c.StartsChain)==26,"Setup and regular roles are explicitly distinct.");
        var ordinary=State();Hand(ordinary,0,"slash","thrust");ordinary.Play("slash",0);ordinary.DrainActions();ordinary.Play("thrust",0);
        Check(ordinary.ChainLength==2&&ordinary.DrainActions().Single(a=>a.EnemyTarget).AttackDamage==8,"Regular cards chain with each other without requiring a setup card.");
        for(int rank=1;rank<=5;rank++)
        {
            var state=At(rank,"slash");Hand(state,0,"slash");int beforeEnergy=state.Energy;state.Play("slash",0);var action=state.DrainActions().Single(a=>a.EnemyTarget);
            Check(action.AttackDamage==damage[rank-1]&&action.ChainLength==rank&&action.ChainBonusPercent==(rank-1)*25&&state.Energy==beforeEnergy-1,"Actual damage and metadata at chain "+rank);
            state=At(rank,"guard");Hand(state,0,"guard");state.Play("guard",0);
            Check(state.Heroes[0].Block==shield[rank-1],"Actual shield at chain "+rank);
            state=At(rank,"spark");Hand(state,2,"spark");state.Play("spark",1);
            Check(state.Heroes[1].Power==power[rank-1]&&state.Heroes[1].Block==3&&state.DrainActions()[0].ChainBonusPercent==(rank-1)*12.5f,"Setup power scales at half efficiency while resonance remains three at chain "+rank);
            state=At(rank,"counter");Hand(state,0,"counter");state.Play("counter",0);
            Check(state.Heroes[0].Counter==counter[rank-1],"Counter strength at chain "+rank);
            state=At(rank,"poison");Hand(state,1,"poison");state.Play("poison",0);
            Check(state.Enemies[0].Poison==poison[rank-1],"Poison amount at chain "+rank);
            state=At(rank,"recover");Hand(state,0,"recover");state.Play("recover",0);Check(state.Heroes[0].Block==setupShield[rank-1],"Setup shield also strengthens without resetting at chain "+rank);
        }
        Check(BattleChain.Scale(8,0)==8&&BattleChain.Scale(8,99)==16&&BattleChain.Scale(int.MaxValue,5)==int.MaxValue,"Chain bounds and integer overflow are safe.");
        var s=At(5,"focus");Hand(s,2,"focus");int energyBefore=s.Energy;s.Play("focus",2);
        Check(s.ChainLength==5&&s.Energy==Math.Min(9,energyBefore+2)&&s.DrainActions()[0].ChainBonusPercent==0,"Late resource setup advances without multiplying recovery or restarting.");
        s=At(5,"break");Hand(s,0,"break");s.Play("break",0);
        Check(s.Enemies[0].Vulnerable==2,"Vulnerability duration does not grow with the damage multiplier.");
        s=At(3,"slash");s.Heroes[0].Power=3;s.Enemies[0].Marked=true;s.Enemies[0].Vulnerable=2;Hand(s,0,"slash");s.Play("slash",0);var combined=s.DrainActions();
        Check(s.Enemies[0].Health==969&&s.Heroes[0].Power==0&&s.Heroes[0].Block==3&&combined.Single(a=>a.EnemyTarget).PassiveName==null&&combined.Single(a=>a.Shield>0).PassiveName=="전열의 응답"&&combined.Sum(a=>a.Shield)==3,"Vanguard is identified on its actual shield effect while damage and shield apply once.");
        s=At(5,"counter");Hand(s,0,"counter");s.Play("counter",0);s.DrainActions();s.Enemies[0].Target=0;s.Enemies[0].Attack=1;s.Enemies[1].Health=0;s.EndTurn();
        Check(s.DrainActions().Single(a=>a.Effect==BattleEffect.Counter).Damage==16,"The empowered counter hits for sixteen without a second multiplier.");
        s=State();Hand(s,0,"recover","guard","thrust");Hand(s,1,"shot");Hand(s,2,"spark");
        var queue=new[]{new QueuedCard("recover",0),new QueuedCard("guard",0),new QueuedCard("thrust",0),new QueuedCard("spark",1),new QueuedCard("shot",0)};
        var forecast=new BattleForecast(s,queue);
        Check(forecast.Steps.Select(x=>x.ChainLength).SequenceEqual(new[]{1,2,3,4,5})&&forecast.Steps.Select(x=>x.ChainBonusPercent).SequenceEqual(new[]{0f,25f,50f,37.5f,100f}),"All roles share queue order with role-specific actual percentages.");
        Check(forecast.Steps[1].Shield==15&&forecast.Steps[2].Damage==9&&forecast.Steps[3].Power==5&&forecast.Steps[4].Damage==27,"Middle setup strengthens at fourth rank and the next attack continues to fifth.");
        int totalDamage=0;
        for(int i=0;i<queue.Length;i++)
        {
            Check(s.Play(queue[i].CardId,BattlePlan.ResolveTarget(s,queue[i])),"Actual mixed chain action succeeds: "+i);
            totalDamage+=s.DrainActions().Where(a=>a.EnemyTarget).Sum(a=>a.Damage);
        }
        Check(totalDamage==forecast.HealthDamage&&totalDamage==36&&s.Energy==1&&s.ChainLength==5,"Actual and preview match; middle setup does not restart and cost remains five.");
        Check(s.Heroes[1].Power==0&&BattleState.FindCard("slash").Damage==8,"Power is consumed once and authored card definitions are immutable.");
        s=State();Hand(s,0,"slash");forecast=new BattleForecast(s,new[]{new QueuedCard("unknown",0),new QueuedCard("slash",0)});
        Check(!forecast.Steps[0].Applied&&forecast.Steps[1].ChainLength==1&&forecast.Steps[1].Damage==8,"A failed action does not secretly add a chain step.");
        s=State();s.Heroes[0].Passive=BattlePassive.Retaliation;Hand(s,0,"guard");s.Play("guard",1);var passive=s.DrainActions().Single();
        Check(s.Heroes[1].Counter==2&&s.Heroes[1].Block==12&&passive.PassiveName=="견고한 연결"&&passive.PassiveText.Contains("반격 +2"),"Retaliation identifies its actual fixed counter effect.");
        s=At(5,"spark");s.Heroes[2].Passive=BattlePassive.Blessing;Hand(s,2,"spark");s.Play("spark",1);passive=s.DrainActions().Single();
        Check(s.Heroes[1].Power==6&&passive.PassiveName=="이어지는 축복"&&passive.PassiveText.Contains("강화량 +1"),"Blessing adds its fixed one after setup amplification and identifies it.");
        s=State();Hand(s,1,"shot","quickshot");s.Play("shot",0);passive=s.DrainActions().Single();s.Play("quickshot",0);var second=s.DrainActions().Single();
        Check(passive.PassiveName=="추적의 실마리"&&passive.PassiveText.Contains("표식")&&second.PassiveName==null,"Trail identifies the actual trigger without announcing it again.");
        s=State();s.Heroes[1].Passive=BattlePassive.Precision;Hand(s,1,"mark","shot");s.Play("mark",0);s.DrainActions();s.Play("shot",0);passive=s.DrainActions().Single();
        Check(passive.AttackDamage==23&&passive.PassiveName=="약점 사격"&&passive.PassiveText.Contains("표식 피해 +2"),"Precision identifies its actual two damage in the combined chain hit.");
        File.WriteAllText(output+"/rules.json",JsonUtility.ToJson(new RulesData{Assertions=checks,Damage=damage,Shield=shield,Power=power,Counter=counter,Poison=poison,MixedHealthDamage=36},true));
        return new{suite="Queue order and distinct setup efficiency",passed=checks,damage,shield,power,counter,poison,mixedHealthDamage=36,output};
    }
    [Serializable] public sealed class RulesData{public int Assertions,MixedHealthDamage;public int[] Damage,Shield,Power,Counter,Poison;}
    public static async Task<object> Roles()
    {
        checks=0;var output=Root+"/contrast-02";Directory.CreateDirectory(output);
        var screen=UnityEngine.Object.FindAnyObjectByType<BattleScreen>();Check(screen!=null&&Application.isPlaying,"Run in battle Play Mode.");screen.Restart();await Until(()=>!screen.IsPresenting);
        foreach(var e in screen.State.Enemies){e.Health=e.MaxHealth=150;e.Attack=0;}
        Hand(screen.State,0,"recover","guard","thrust");Hand(screen.State,2,"spark","mend","focus");screen.Render();screen.SelectHero(0);await Task.Delay(450);
        var view=Field<BattleScreen.Bindings>(screen,"view");var starter=view.Cards.First(c=>c.Root.activeSelf&&c.Name.text==BattleState.FindCard("recover").Name);var regular=view.Cards.First(c=>c.Root.activeSelf&&c.Name.text==BattleState.FindCard("thrust").Name);
        var starterFrame=starter.Play.GetComponentInChildren<BattleChainFrame>(true);var regularFrame=regular.Play.GetComponentInChildren<BattleChainFrame>(true);
        Check(starter.Type.text.Contains("연계 시작")&&starterFrame.gameObject.activeSelf&&Field<Color?>(starterFrame,"ownTint").Value==BattleChainFrame.StarterTint&&starter.Name.color==BattleChainFrame.StarterTint,"Setup border and text consistently use fixed green.");
        Check(regular.Type.text.Contains("연계 카드")&&!regularFrame.gameObject.activeSelf&&!regular.Combo.text.Contains("시작 필요"),"Unregistered regular card has no effect or mandatory-start message.");
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/roles-before-queue.png"));await Task.Delay(80);
        screen.QueueCard("thrust",0);var first=view.QueueCards[0];var label=first.Button.transform.Find("ChainLevelLabel").GetComponent<TMP_Text>();
        Check(first.Button.GetComponentInChildren<BattleChainFrame>().Level==1&&label.text.Contains("연계 카드")&&!label.text.Contains("연계 시작"),"A regular first reservation starts queue step one without changing its role.");
        screen.CancelQueued(0);Check(!regularFrame.gameObject.activeSelf,"Cancelling the reservation removes the regular effect.");
        screen.QueueCard("recover",0);screen.QueueCard("guard",0);screen.QueueCard("thrust",0);screen.SelectHero(2);await Task.Delay(450);
        starter=view.Cards.First(c=>c.Root.activeSelf&&c.Name.text==BattleState.FindCard("spark").Name);starterFrame=starter.Play.GetComponentInChildren<BattleChainFrame>();var own=BattleScreen.Hex(screen.State.Heroes[2].ColorHex);
        Check(starterFrame.Level==4&&starter.Combo.text.Contains("37.5%")&&Field<Color?>(starterFrame,"ownTint").Value==BattleChainFrame.StarterTint,"A middle setup card shows fourth-stage amplification in green.");
        var dim=BattleChainFrame.TintFor(1,BattleChainFrame.StarterTint);var bright=BattleChainFrame.TintFor(4,BattleChainFrame.StarterTint);Check(bright.r>dim.r&&bright.g>dim.g&&bright.b>dim.b&&bright.g>bright.r,"Setup green gradually brightens with queue rank.");
        Check(BattleChainFrame.TintFor(5).r>BattleChainFrame.TintFor(5).g&&BattleChainFrame.TintFor(5).g>BattleChainFrame.TintFor(5).b,"Regular chain progression remains yellow.");
        Check(starter.Icon.rectTransform.localScale==Vector3.one&&starter.Icon.color==BattleScreen.Hex(screen.State.Heroes[2].ColorHex),"Role colors do not recolor or resize the card illustration.");
        Check(!screen.GetComponentsInChildren<TMP_Text>(true).Any(t=>t.text.Contains("시작 필요")),"No gate message remains in the battle UI.");
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/setup-four-own-color.png"));await Task.Delay(80);screen.Restart();await Until(()=>!screen.IsPresenting);
        File.WriteAllText(output+"/roles.json","{\"assertions\":"+checks+",\"regularFirstRank\":1,\"middleSetupRank\":4,\"middleSetupBonus\":37.5,\"setupColor\":\"green\",\"regularColor\":\"yellow\",\"cardArtworkUnchanged\":true,\"requiresStarter\":false}");
        return new{suite="Fixed yellow and green borders and text",passed=checks,output};
    }

    public static async Task<object> Surfaces()
    {
        checks=0;var output=Root+"/contrast-02";Directory.CreateDirectory(output);
        UnityEngine.SceneManagement.SceneManager.LoadScene(BattleSetup.PreparationScene);
        await Until(()=>UnityEngine.Object.FindAnyObjectByType<ProjectLC.Preparation.PartySetupScreen>()!=null);
        var input=UnityEngine.EventSystems.EventSystem.current.GetComponent<UnityEngine.EventSystems.BaseInputModule>();input.enabled=false;
        var setup=UnityEngine.Object.FindAnyObjectByType<ProjectLC.Preparation.PartySetupScreen>();var character=BattleSetup.FindCharacter(BattleSetup.Selected.Party[0]);setup.OpenDeck(character.Id);
        var deck=Field<ProjectLC.Preparation.PartySetupScreen.Bindings>(setup,"view");Canvas.ForceUpdateCanvases();int starts=0,regulars=0;
        foreach(var tile in deck.Collection.Where(t=>t.Select.gameObject.activeSelf))
        {
            var card=BattleState.Cards.First(c=>c.Name==tile.Name.text);tile.Category.ForceMeshUpdate();var tint=card.StartsChain?BattleChainFrame.StarterTint:BattleScreen.Gold;
            Check(tile.Category.text.Contains(card.ChainRoleLabel)&&tile.Category.color==tint&&tile.Name.color==tint&&!tile.Category.isTextOverflowing&&tile.Icon.color==BattleScreen.Hex(character.Color),"Deck tile role text is colored while its original icon remains unchanged: "+card.Id);
            if(card.StartsChain)starts++;else regulars++;
        }
        Check(starts==2&&regulars==8,"The default job collection offers two setup and eight regular cards.");
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/deck-roles.png"));await Task.Delay(80);setup.CloseDeck();
        UnityEngine.SceneManagement.SceneManager.LoadScene(BattleSetup.BattleScene);await Until(()=>UnityEngine.Object.FindAnyObjectByType<BattleScreen>()!=null);
        input=UnityEngine.EventSystems.EventSystem.current.GetComponent<UnityEngine.EventSystems.BaseInputModule>();input.enabled=false;
        var screen=UnityEngine.Object.FindAnyObjectByType<BattleScreen>();await Until(()=>!screen.IsPresenting);screen.ShowCatalog();Canvas.ForceUpdateCanvases();var view=Field<BattleScreen.Bindings>(screen,"view");
        for(int i=0;i<BattleState.Cards.Length;i++){var text=view.ModalOptionLabels[i];text.ForceMeshUpdate();Check(text.text.Contains(BattleState.Cards[i].Name)&&text.text.Contains(BattleState.Cards[i].ChainRoleLabel)&&!text.isTextOverflowing,"Catalogue role and card description fit: "+i);}
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/catalogue-roles.png"));await Task.Delay(80);screen.Restart();await Until(()=>!screen.IsPresenting);
        File.WriteAllText(output+"/surfaces.json","{\"assertions\":"+checks+",\"jobSetupCards\":"+starts+",\"jobRegularCards\":"+regulars+",\"catalogueCards\":34,\"artworkPreserved\":true}");
        return new{suite="Deck and catalogue role text with unchanged artwork",passed=checks,starts,regulars,catalogueCards=34,output};
    }
    public static async Task<object> After()
    {
        checks=0;var output=Root+"/contrast-02";Directory.CreateDirectory(output);
        var screen=UnityEngine.Object.FindAnyObjectByType<BattleScreen>();
        Check(screen!=null&&Application.isPlaying,"Run in battle Play Mode.");await Prepare(screen);
        var view=Field<BattleScreen.Bindings>(screen,"view");
        var candidate=view.Cards.First(c=>c.Root.activeSelf&&c.Name.text=="관통 사격");
        Check(candidate.Combo.text.Contains("5연계")&&candidate.Combo.text.Contains("100%")&&candidate.Combo.text.Contains("27"),"The next hand card explicitly previews fifth-chain amplification and final damage.");
        candidate.Combo.ForceMeshUpdate();Check(!candidate.Combo.isTextOverflowing,"The enlarged hand preview fits its real text box.");
        Check(candidate.Play.GetComponentInChildren<BattleChainFrame>().Level==5,"The next hand card has a fifth-tier visible frame.");
        Check(view.QueueCards[3].Combo.text.StartsWith("강화")&&view.QueueCards[3].Combo.text.Contains("5"),"The setup card shows its genuinely enhanced power instead of only the incidental shield.");
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/hand-next-five.png"));await Task.Delay(80);
        screen.QueueCard("shot",0);var forecast=new BattleForecast(screen.State,screen.Plan.Cards);Canvas.ForceUpdateCanvases();
        var fifth=view.QueueCards[4];var label=fifth.Button.transform.Find("ChainLevelLabel").GetComponent<TMP_Text>();
        label.ForceMeshUpdate();fifth.Combo.ForceMeshUpdate();
        Check(label.text.Contains("5연계")&&label.text.Contains("100%")&&fifth.Combo.text.Contains("27"),"The queue pairs a clear rank and percent with its real boosted value.");
        Check(label.fontSize>=20&&fifth.Combo.fontSize>=21&&!label.isTextOverflowing&&!fifth.Combo.isTextOverflowing,"Queue rank and value remain readable and fit their actual boxes.");
        Check(!label.raycastTarget&&!fifth.Button.GetComponentInChildren<BattleChainFrame>().raycastTarget,"New chain UI does not steal clicks or dragging.");
        int frames=screen.GetComponentsInChildren<BattleChainFrame>(true).Length;
        for(int i=0;i<10;i++)screen.Render(false);
        Check(screen.GetComponentsInChildren<BattleChainFrame>(true).Length==frames,"Repeated renders reuse card frames instead of duplicating them.");
        Check(forecast.Steps[4].Damage==27&&screen.State.Enemies[0].Health==150,"The preview is strong without mutating live HP.");
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/queue-five.png"));await Task.Delay(80);
        int effectGraphics=view.Effects.GetComponentsInChildren<BattleIllustration>(true).Length;
        var floating=Field<TMP_Text>(view.Effects,"floatingValue");float baseFont=floating.fontSize;
        screen.Advance();await Until(()=>view.Effects.ChainLength==2&&view.Effects.IsComboImpact);await Task.Delay(60);
        var caption=view.Effects.transform.Find("ChainImpactCaption").GetComponent<TMP_Text>();
        Check(caption.gameObject.activeSelf&&caption.text.Contains("2연계")&&caption.text.Contains("25%"),"The actual second impact announces its real amplification.");
        Check(screen.State.Heroes[0].Block==20&&floating.text.Contains("15"),"Second-chain shield is actually fifteen, on top of the initial five.");
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/impact-two.png"));
        await Until(()=>view.Effects.ChainLength==4&&view.Effects.IsComboImpact&&screen.State.Heroes[1].Power==5);
        Check(floating.text.Contains("강화 +5"),"The fourth setup impact shows actual enhanced power and stays at fourth stage.");
        caption.ForceMeshUpdate();Check(caption.text.Contains("패시브 + 4연계")&&caption.text.Contains("연계 위력 +37.5%")&&caption.text.Contains("패시브 효과")&&caption.text.Contains("별빛 공명")&&caption.text.Contains("보호막 +3")&&!caption.isTextOverflowing,"Passive plus chain caption names the exact resonance effect without text overflow.");
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/impact-four-passive.png"));
        await Until(()=>view.Effects.ChainLength==5&&view.Effects.IsComboImpact);await Task.Delay(70);
        Check(caption.text.Contains("5연계")&&caption.text.Contains("100%")&&floating.text.Contains("27")&&floating.fontSize>baseFont*1.4f,"Fifth-chain caption and large actual damage are distinct from the baseline.");
        Check(view.Effects.GetComponentsInChildren<BattleIllustration>().Count(g=>g.name.StartsWith("ComboWave"))==3,"Fifth chain uses three pooled waves for a clear one/one/two/two/three progression.");
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/impact-five.png"));await Until(()=>!screen.IsPresenting);
        Check(screen.State.Enemies[0].Health==114&&!caption.gameObject.activeSelf&&Mathf.Abs(floating.fontSize-baseFont)<.1f&&screen.State.ChainLength==0,"Actual damage is thirty-six; next-turn progress and temporary caption/font reset.");
        await Prepare(screen);screen.QueueCard("shot",0);screen.Advance();await Until(()=>!screen.IsPresenting);
        Check(view.Effects.GetComponentsInChildren<BattleIllustration>(true).Length==effectGraphics&&view.Effects.transform.Cast<Transform>().Count(t=>t.name=="ChainImpactCaption")==1,"Ten card events reuse the effect pool and one caption.");
        screen.Restart();await Until(()=>!screen.IsPresenting);
        Check(!caption.gameObject.activeSelf&&view.QueueCards.All(c=>!c.Button.transform.Find("ChainLevelLabel").gameObject.activeSelf),"Restart clears old queued chain levels and impact text.");
        File.WriteAllText(output+"/playback.json","{\"assertions\":"+checks+",\"finalEnemyHealth\":114,\"finalShotDamage\":27,\"frameCount\":"+frames+",\"effectGraphics\":"+effectGraphics+"}");
        return new{suite="Chain roles and explicit passive impact",passed=checks,finalShotDamage=27,finalEnemyHealth=114,frames,effectGraphics,output};
    }
    public static async Task<object> Stages()
    {
        checks=0;var output=Root+"/contrast-02";Directory.CreateDirectory(output);
        var screen=UnityEngine.Object.FindAnyObjectByType<BattleScreen>();
        Check(screen!=null&&Application.isPlaying,"Run in battle Play Mode.");
        screen.Restart();await Until(()=>!screen.IsPresenting);
        Hand(screen.State,0,"slash","guard","thrust");screen.SelectHero(0);await Task.Delay(450);
        var view=Field<BattleScreen.Bindings>(screen,"view");
        Check(view.Cards.Where(c=>c.Root.activeSelf).All(c=>!c.Outline.enabled&&!c.Play.GetComponentInChildren<BattleChainFrame>(true).gameObject.activeSelf),"Unregistered regular hand cards have no chain frame or duplicate bright outline.");
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/hand-one.png"));await Task.Delay(80);
        await Prepare(screen);screen.QueueCard("shot",0);Canvas.ForceUpdateCanvases();
        int[] expected={1,1,2,2,3};var opacity=new List<float>();
        for(int i=0;i<5;i++)
        {
            var frame=view.QueueCards[i].Button.GetComponentInChildren<BattleChainFrame>();
            Check(frame.Level==i+1&&frame.OrbitCount==expected[i]&&!frame.raycastTarget,"Queued stage "+(i+1)+" shows the requested nonblocking orbit count.");
            opacity.Add(frame.BorderOpacity);
        }
        Check(opacity[0]<=.2f&&opacity[4]>=.75f&&opacity.Zip(opacity.Skip(1),(a,b)=>b>a).All(x=>x),"Base border is quiet and all five stages have increasing contrast.");
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/all-stages.png"));await Task.Delay(80);
        await Task.Delay(350);ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/all-stages-motion.png"));await Task.Delay(80);
        var waveCounts=new List<int>();var sparkCounts=new List<int>();
        var flash=Field<UnityEngine.UI.Image>(view.Effects,"comboFlash");
        var impact=Field<BattleIllustration>(view.Effects,"impact");
        screen.Advance();
        for(int rank=1;rank<=5;rank++)
        {
            int current=rank;
            await Until(()=>view.Effects.ChainLength==current&&impact.gameObject.activeSelf&&view.Effects.GetComponentsInChildren<BattleIllustration>().Any(g=>g.name.StartsWith("ComboWave")));
            int waves=view.Effects.GetComponentsInChildren<BattleIllustration>().Count(g=>g.name.StartsWith("ComboWave"));
            int sparks=view.Effects.GetComponentsInChildren<BattleIllustration>().Count(g=>g.name.StartsWith("ComboSpark"));
            Check(waves==expected[rank-1]&&sparks==(rank-1)*3,"Actual stage "+rank+" uses the requested waves and staged local sparks.");
            Check(!flash.gameObject.activeSelf,"Stage "+rank+" does not wash the whole scene with a flash.");
            waveCounts.Add(waves);sparkCounts.Add(sparks);
            await Task.Delay(45);ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/stage-"+rank+"-impact.png"));
        }
        await Until(()=>!screen.IsPresenting);
        Check(screen.State.Enemies[0].Health==114,"Mixed role-specific chain damage totals thirty-six.");
        File.WriteAllText(output+"/stages.json","{\"assertions\":"+checks+",\"cardOrbits\":[1,1,2,2,3],\"actualWaves\":["+string.Join(",",waveCounts)+"],\"actualSparks\":["+string.Join(",",sparkCounts)+"],\"borderAlpha\":["+string.Join(",",opacity.Select(x=>x.ToString("R",System.Globalization.CultureInfo.InvariantCulture)))+"],\"finalEnemyHealth\":114}");
        screen.Restart();await Until(()=>!screen.IsPresenting);
        return new{suite="Distinct chain contrast and orbit stages",passed=checks,waveCounts,sparkCounts,opacity,output};
    }
    public static async Task<object> RetainedQueue()
    {
        checks=0;var output=Root+"/contrast-02";Directory.CreateDirectory(output);
        var state=State();foreach(var enemy in state.Enemies)enemy.Health=1;
        Hand(state,0,"cleave","guard","recover");Hand(state,1,"quickshot");Hand(state,2,"spark");
        var cards=new[]{new QueuedCard("cleave",0),new QueuedCard("guard",0),new QueuedCard("recover",0),new QueuedCard("spark",1),new QueuedCard("quickshot",0)};
        var forecast=new BattleForecast(state,cards);
        Check(forecast.Steps.Count(s=>s.Applied)==1&&forecast.Steps.All(s=>s.IsLinked),"A lethal preview retains all five visual queue steps while only one really applies.");
        Check(forecast.Steps.Select(s=>s.ChainLength).SequenceEqual(new[]{1,2,3,4,5}),"Planned chain stages continue through the predicted victory.");
        Check(forecast.Steps.Skip(1).All(s=>s.RetainedAfterVictory&&s.HealthDamage==0&&s.Damage==0),"Retained stages cannot invent actual damage.");
        Check(forecast.ChainLength==1&&forecast.HealthDamage==state.Enemies.Length&&forecast.UnusedCardCost==3,"Actual totals and refund only include their intended actions.");
        Check(forecast.Steps[4].Sources.Contains(3)&&forecast.Steps[3].Consumers.Contains(4)&&forecast.Steps[4].Target==0,"Retained links and the original enemy target survive.");
        Check(state.Phase==BattlePhase.Player&&state.Energy==6&&state.Enemies.All(e=>e.Health==1),"Retaining the visual plan does not mutate live battle state.");
        var invalid=State();invalid.Heroes[0].Health=0;Hand(invalid,0,"guard");
        Check(!new BattleForecast(invalid,new[]{new QueuedCard("guard",0)}).Steps[0].IsLinked,"Ordinary invalid actions are not disguised as retained victory cards.");
        var final=State();
        for(int wave=0;wave<2;wave++){foreach(var enemy in final.Enemies)enemy.Health=1;Hand(final,0,"cleave");final.Play("cleave");final.DrainActions();final.NextWave();}
        foreach(var enemy in final.Enemies)enemy.Health=1;Hand(final,0,"cleave","guard");
        var last=new BattleForecast(final,new[]{new QueuedCard("cleave",0),new QueuedCard("guard",0)});
        Check(last.Steps[1].RetainedAfterVictory&&last.Steps[1].ChainLength==2&&last.UnusedCardCost==0,"The final expedition victory retains the visual link without inventing another-encounter refund.");
        var screen=UnityEngine.Object.FindAnyObjectByType<BattleScreen>();
        Check(screen!=null&&Application.isPlaying,"Run in battle Play Mode.");screen.Restart();await Until(()=>!screen.IsPresenting);
        foreach(var enemy in screen.State.Enemies){enemy.Health=1;enemy.Attack=0;}
        Hand(screen.State,0,"cleave","guard","recover");Hand(screen.State,1,"quickshot");Hand(screen.State,2,"spark");screen.Render();
        var view=Field<BattleScreen.Bindings>(screen,"view");screen.SelectHero(0);await Task.Delay(400);screen.QueueCard("cleave",0);
        var hand=view.Cards.First(c=>c.Root.activeSelf&&c.Name.text==BattleState.FindCard("guard").Name);
        Check(hand.Combo.text.Contains("2연계")&&hand.Play.GetComponentInChildren<BattleChainFrame>().Level==2,"The next hand preview stays visible after the first card predicts victory.");
        screen.QueueCard("guard",0);screen.QueueCard("recover",0);screen.QueueCard("spark",1);screen.QueueCard("quickshot",0);Canvas.ForceUpdateCanvases();
        Check(screen.Plan.Cards.Count==5&&view.QueueCount.text.Contains("5연계"),"All five cards remain reserved in the live queue.");
        for(int i=0;i<5;i++)
        {
            var slot=view.QueueCards[i];var label=slot.Button.transform.Find("ChainLevelLabel").GetComponent<TMP_Text>();label.ForceMeshUpdate();slot.Combo.ForceMeshUpdate();
            Check(slot.Group.alpha==1&&label.gameObject.activeSelf&&slot.Combo.text.Length>0&&!label.isTextOverflowing&&!slot.Combo.isTextOverflowing,"Retained queue card "+(i+1)+" keeps readable rank, value and full visibility.");
        }
        var first=view.QueueCards[0].Button.transform.Find("ChainLevelLabel").GetComponent<TMP_Text>();
        Check(first.text.Contains("연계 카드")&&first.color==BattleChainFrame.TintFor(1)&&view.QueueCards[0].Button.GetComponentInChildren<BattleChainFrame>().OrbitCount==1,"A regular first card keeps its role and one subtle green orbit.");
        Check(view.QueueCards[4].Target.text.Contains(screen.State.Enemies[0].Name),"The reserved enemy label remains instead of disappearing after a predicted kill.");
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/retained-queue.png"));await Task.Delay(80);
        screen.Advance();await Until(()=>screen.State.Phase==BattlePhase.Reward);
        Check(screen.Plan.Cards.Count==5&&screen.State.Energy==3&&screen.State.Hands[0].Contains("guard")&&screen.State.Hands[1].Contains("quickshot"),"During the winning impact the queued visuals remain and skipped cards have not been charged or consumed.");
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(output+"/retained-winning-impact.png"));
        await Until(()=>screen.State.Wave==1&&view.Effects.IsTurnStartPlaying);
        Check(screen.Plan.Cards.Count==0&&screen.State.Energy==9,"Actual victory clears skipped reservations and refunds once up to nine.");
        await Until(()=>!screen.IsPresenting);await Task.Delay(150);
        Check(screen.State.Energy==9&&!screen.Plan.Cards.Any(),"The transition cannot preserve old reservations or pay twice.");
        screen.Restart();await Until(()=>!screen.IsPresenting);
        File.WriteAllText(output+"/retained-queue.json","{\"assertions\":"+checks+",\"plannedChain\":[1,2,3,4,5],\"actualApplied\":1,\"skippedCost\":3,\"nextWaveEnergy\":9,\"fakeDamage\":0}");
        return new{suite="Retained victory preview chain and queue",passed=checks,actualApplied=1,plannedChain=new[]{1,2,3,4,5},nextWaveEnergy=9,output};
    }
}
