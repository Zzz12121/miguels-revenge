#if UNITY_EDITOR || FINAL_CHAPTER_CHECKS
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class FinalChapterProbe
{
    IEnumerator SchoolSwords()
    {
        yield return Load(TutorialDirector.SceneName);
        var classRoom=TutorialDirector.Instance;
        Check(classRoom&&classRoom.enemy,"training dummy and teacher");
        if(!classRoom||!classRoom.enemy)yield break;
        var enemy=classRoom.enemy.GetComponent<EnemyHealth>();
        var skills=P.GetComponent<PlayerInkArts>();
        var body=P.GetComponent<PlayerCombat>();
        var key=Binding(GameAction.Skill2);
        var tap=Binding(GameAction.Skill3);
        var heavy=Binding(GameAction.Skill4);
        Note($"tutorial hero={P.transform.position} enemy={enemy.transform.position} step={classRoom.StepIndex} hp={enemy.Health} pips={SkillGauge.Value}");
        for(int i=0;i<classRoom.StepCount;i++)
        {
            classRoom.JumpTo(i);
            if(classRoom.StepTitle.Contains("踏風"))break;
        }
        Check(classRoom.StepTitle.Contains("踏風"),"skill2 in tutorial");
        int start=classRoom.StepIndex;
        Vector3 towards=enemy.transform.position-P.transform.position;
        towards.y=0;towards.Normalize();
        float yaw=Quaternion.LookRotation(towards).eulerAngles.y;
        var home=enemy.transform.position;
        int events=0;
        void DidHit(float damage,IDamageable which)
        {
            Note($"school contact {damage:F1} {which} skill {PlayerCombat.ReportingSkillHit} scale={Time.timeScale:F2}");
            if(PlayerCombat.ReportingSkillHit&&which as EnemyHealth==enemy)events++;
        }
        body.OnDealtHit+=DidHit;
        BeginTake();
        for(int i=0;i<3;i++)
        {
            float d=i==0?5.17f:i==1?5.1f:2.96f;
            var at=enemy.transform.position-towards*d;
            at.y=P.FeetY+.08f;
            Move(P,at,yaw,9);
            yield return new WaitForSeconds(.522f);
            yield return Until(()=>FreeToUse&&SkillGauge.AllFull,4,"lesson ready");
            Note($"lesson {i} {classRoom.StepTitle} hp={enemy.Health} hero={P.transform.position} head={enemy.transform.position}");
            if(take==null)yield return Shot($"training-{i}-0");
            int before=events;
            var priorPosition=enemy.transform.position;
            float highest=0;
            Press(i==0?key:i==1?tap:heavy);
            yield return null;Press();
            yield return Until(()=>skills.Playing,1,"tutorial casts");
            int shot=0;
            bool extra=false;
            float time=Time.time;
            while(skills.Playing&&Time.time-time<4)
            {
                highest=Mathf.Max(highest,enemy.transform.position.y-priorPosition.y);
                if(i==0&&!extra&&skills.Frame>34){Press(key);extra=true;}else Press();
                if(take==null&&shot<5&&skills.Frame>shot*10+9)yield return Shot($"training-{i}-{++shot}");
                yield return null;
            }
            Press();
            yield return Until(()=>classRoom.StepIndex==start+i+1,2.84f,"lesson advancement");
            float travel=Vector3.Dot(enemy.transform.position-priorPosition,towards);
            if(i==0)Check(highest>.35f&&travel>1.6f,$"student launches knight {travel:F2}m peak {highest:F2}m");
            if(i==1)Check(travel< -2,$"student draws knight {-travel:F2}m");
            Check(events>before&&events<=before+2&&skills.Inflicted>0&&skills.Impacts<=2&&
                !skills.Playing&&!Controller.ActionsLocked,$"training {i} events={events-before} confirmed={skills.Inflicted} step={classRoom.StepTitle}");
        }
        FinishTake();
        body.OnDealtHit-=DidHit;
        int supply=Stock;
        // 卷軸在共通操作裡，排在三種武器之前。
        for(int i=0;i<classRoom.StepCount;i++)
        {
            classRoom.JumpTo(i);
            if(classRoom.StepTitle.Contains("卷軸"))break;
        }
        int scrollStep=classRoom.StepIndex;
        Check(classRoom.StepTitle.Contains("卷軸")&&P.GetComponent<PlayerItems>().PractisingScroll,"preview scroll without inventory");
        yield return Shot("training-scroll");
        yield return Tap(Binding(GameAction.UseScroll));
        yield return Until(()=>classRoom.StepIndex==scrollStep+1,3,"scroll practice advances");
        Check(Stock==supply&&!P.GetComponent<PlayerItems>().PractisingScroll&&!InkboundFinale.InSequence,"practice kept inventory and returned to items");
        if(mode=="schools")
        {
            yield return new WaitForSeconds(.25f);
            yield return Load(InkboundTownJourney.Scene);
            yield return Until(()=>FreeToUse,20,"input after tutorial",true);
            Check(FindObjectsByType<InkStance>().Length==1&&FindObjectsByType<PlayerInkArts>().Length==1&&Time.timeScale==1,"single artist after reload");
        }
    }
}
#endif
