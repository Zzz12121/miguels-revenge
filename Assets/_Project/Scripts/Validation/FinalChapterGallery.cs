#if FINAL_CHAPTER_CHECKS || UNITY_EDITOR
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class FinalChapterProbe
{
    IEnumerator RangePreview()
    {
        var control=FindAnyObjectByType<CalligraphyBossRangeTest>();
        Check(control&&control.Boss&&P&&Controller&&Scene==RangeInputSettings.SceneName,"original range, original demonstrator");
        if(!control||!control.Boss||!P||!Controller)yield break;
        var boss=control.Boss;
        int inventory=Stock,wins=BossRematch.ElderWins,cycle=BossRematch.Cycles;
        var home=boss.transform.position;
        var old=Orbit;
        bool external=boss.externallySequenced,wave=boss.proximityWaveEnabled;
        BeginTake();
        yield return Shot("00-panel");
        if(mode!="rangeFilm")
        {
            yield return Tap(Key.K);
            yield return Tap(Key.F9);
            Check(RangeInputSettings.InputBlocked&&!control.Running,"K consumes function keys");
            yield return Tap(Key.Escape);
            foreach(int expected in new[]{2,14,15,16,10,11,12,4,5,6,7,8,9,13,0,1})
            {
                int casts=boss.CompletedEncounterCasts;
                yield return Tap(Key.F6);
                var art=boss.TownArts;
                Check(control.CitySelected&&art&&boss.IsCasting&&boss.SelectedSkill==expected,"F6 "+expected+" "+boss.SkillName);
                if(!art||!boss.IsCasting)yield break;
                var at=boss.transform.position;
                yield return new WaitForSeconds(InkboundBrushArts.Library[expected].lead+.068f);
                yield return Shot("skill-"+expected.ToString("00"));
                yield return Until(()=>!boss.IsCasting,12,"release "+expected);
                float travel=(boss.transform.position-at).magnitude;
                Check(boss.CompletedEncounterCasts==casts+1&&art.Overflow==0&&
                    (expected is not (6 or 11 or 12)||travel>1.2f),$"stroke {expected} shift={travel:F2} effects={art.PeakVertices} health={P.Health}");
            }
            Press(Key.LeftShift,Key.F6);yield return null;Press();yield return null;
            Check(control.PracticeStroke==0&&boss.IsCasting,"previous command");
            yield return Tap(Key.F7);
            Check(control.PracticeStroke==0&&boss.IsCasting,"F7 replay");
            yield return Tap(Key.F8);
            Check(!control.CitySelected&&control.Running&&!boss.TownArts&&!boss.externallySequenced&&boss.proximityWaveEnabled==wave,"F8 original");
            yield return Tap(Key.DownArrow);
            Check(boss.SelectedSkill==1,"original down");
            yield return Tap(Key.F10);
            Check(!boss.Active&&!control.Running&&(boss.transform.position-home).magnitude<.1f,"stop original");
        }
        if(mode!="rangeArts")
        {
            yield return Tap(Key.F5);
            yield return new WaitForSeconds(1.63f);
            Check(control.Projection&&control.Projection.Clock<3&&Controller.ActionsLocked,"F5 from zero");
            yield return Shot("02-open");
            yield return Tap(Key.F9);
            var film=control.Projection;
            Check(film&&film.Clock>=9.49f&&film.Clock<10.4f&&Controller.ActionsLocked,"F9 direct burst");
            if(!film)yield break;
            yield return new WaitForSeconds(.43f);
            yield return Shot("03-burst");
            yield return Tap(Key.Space);
            yield return null;
            Check(!control.Running&&!Controller.ActionsLocked&&Controller.inputEnabled,"skip and restore controls");
            yield return Tap(Key.F9);
            film=control.Projection;
            if(!film){Check(false,"second F9");yield break;}
            foreach(float t in new[]{12.2f,17,21,23,28,34.7f,39.53f,42.88f,46.4f})
            {
                yield return Until(()=>!film||film.Clock>=t,12,"stage "+t);
                if(!film){Check(false,"film running");yield break;}
                Check(film.Clock>=t&&film.Clock<t+.2f,"cue "+t+" sampled at "+film.Clock.ToString("F3"));
                yield return Shot("film-"+((int)t).ToString("00"));
            }
            Check(film.River.PinEvents==1&&film.River.PinError<.02f&&film.VisualOverflows==0,"pin "+film.River.PinError);
            yield return Until(()=>!control.Running,12,"return to range after explosion");
            yield return new WaitForSecondsRealtime(.44f);
            yield return Shot("99-return");
        }
        Check(Stock==inventory&&wins==BossRematch.ElderWins&&cycle==BossRematch.Cycles&&Scene==RangeInputSettings.SceneName,"practice leaves story alone");
        Check(!InkboundFinale.Current&&P&&!P.IsDead&&!Controller.ActionsLocked&&Controller.inputEnabled&&
            !boss.TownArts&&boss.externallySequenced==external&&!InkboundTownInkSettings.Current&&!InkboundSumi.Current&&
            old==Orbit&&(!Orbit||Orbit.enabled)&&!control.Running&&!boss.Vanished&&Time.timeScale==1,"restore camera, floor, time, input and actor");
    }
}
#endif
