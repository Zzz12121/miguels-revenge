#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// 鎖定敵人（L）時的移動動畫：臉一直朝敵人，往哪個方向走就播哪個方向的動作，不會再「臉朝前、身體往後滑」。
/// 選單「GeminiGrowUp > 安裝 玩家鎖定移動動畫（側跑・倒退）」在 AC_PlayerCatWarrior 加一個 LockMove 狀態（2D 混合樹，參數 LockX / LockY，
/// 播放速度跟著參數 LockRate）：
///   中心 = CW_GuardIdle（警戒站姿）、往前 = CW_GuardStepF（警戒前進）、
///   左右 = CW_GuardStepL / R（法環式的側走，後腳從前面交叉）、往後 = CW_GuardStepB（倒退走）；姿勢 = 單手持刀垂在身體右側、微蹲前傾。
///   這幾段在 PlayerCatWarrior_AirClimb.fbx 裡（Art/PlayerCatWarrior/guard_steps.py 產生）。
/// 參數 = 相對身體方向的移動方向 × (速度 ÷ 這個方向鎖定時的正常速度)（PlayerVisualAnimator 每幀設定），四個方向都擺在距離 1。
/// 進出用轉換線，看參數 LockOn（PlayerVisualAnimator 設定：鎖定、沒在衝刺、在地上、沒在攻擊 / 翻滾）：
///   待機 / 走 / 跑 → LockMove：LockOn；LockMove → 待機 / 跑 / 走：沒有 LockOn（依速度）；LockMove → 跳躍 / 下落：跟走路一樣。
/// 可以重複執行（會先拿掉舊的 LockMove 再重建）。
/// </summary>
public static class PlayerLockOnMoveInstaller
{
    const string ControllerPath = "Assets/_Project/Animations/Player/AC_PlayerCatWarrior.controller";
    const string GuardFbx = PlayerAirClimbAnimInstaller.FbxPath;
    public const string StateName = "LockMove";

    // 混合樹上四個方向都擺在距離 1（PlayerVisualAnimator 把參數換算成「實際速度 ÷ 這個方向鎖定時的正常速度」），
    // 所以 ThirdPersonController 的速度倍率怎麼調都不用重新安裝

    [MenuItem("GeminiGrowUp/安裝 玩家鎖定移動動畫（側跑・倒退）")]
    public static void Install()
    {
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (ctrl == null) { Debug.LogError("[LockMove] 找不到 " + ControllerPath); return; }
        var sm = ctrl.layers[0].stateMachine;

        var idle = Find(sm, "Idle");
        var walk = Find(sm, "Walk");
        var run = Find(sm, "Run");
        if (idle == null || walk == null || run == null || walk.motion == null || run.motion == null)
        {
            Debug.LogError("[LockMove] AC_PlayerCatWarrior 裡找不到 Idle / Walk / Run 狀態（或它們沒有動畫）");
            return;
        }

        // 先照 PlayerAirClimbAnimInstaller 的匯入設定重新匯入（CW_Guard* 要循環）
        AssetDatabase.ImportAsset(GuardFbx, ImportAssetOptions.ForceUpdate);
        var clips = AssetDatabase.LoadAllAssetsAtPath(GuardFbx).OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name);
        foreach (var need in new[] { "CW_GuardIdle", "CW_GuardStepF", "CW_GuardStepL", "CW_GuardStepR", "CW_GuardStepB" })
            if (!clips.ContainsKey(need)) { Debug.LogError("[LockMove] " + GuardFbx + " 裡沒有 " + need); return; }

        foreach (var p in new[] { "LockX", "LockY", "LockRate" })
            if (!ctrl.parameters.Any(x => x.name == p)) ctrl.AddParameter(p, AnimatorControllerParameterType.Float);
        if (!ctrl.parameters.Any(x => x.name == "LockOn")) ctrl.AddParameter("LockOn", AnimatorControllerParameterType.Bool);
        var ps = ctrl.parameters;
        foreach (var p in ps) if (p.name == "LockRate") p.defaultFloat = 1f;
        ctrl.parameters = ps;

        // 重新建立：先拿掉舊的
        var old = Find(sm, StateName);
        if (old != null)
        {
            var oldTree = old.motion as BlendTree;
            RemoveState(sm, old);
            if (oldTree != null && AssetDatabase.GetAssetPath(oldTree) == ControllerPath) Object.DestroyImmediate(oldTree, true);
        }

        var state = ctrl.CreateBlendTreeInController(StateName, out BlendTree tree, 0);
        tree.name = "LockMoveTree";
        tree.blendType = BlendTreeType.FreeformDirectional2D;
        tree.blendParameter = "LockX";
        tree.blendParameterY = "LockY";
        tree.useAutomaticThresholds = false;

        tree.AddChild(clips["CW_GuardIdle"], Vector2.zero);
        tree.AddChild(clips["CW_GuardStepF"], new Vector2(0f, 1f));
        tree.AddChild(clips["CW_GuardStepL"], new Vector2(-1f, 0f));
        tree.AddChild(clips["CW_GuardStepR"], new Vector2(1f, 0f));
        tree.AddChild(clips["CW_GuardStepB"], new Vector2(0f, -1f));

        state.writeDefaultValues = walk.writeDefaultValues;
        state.speed = 1f;
        state.speedParameter = "LockRate";      // 腳步快慢跟著實際移動速度（PlayerVisualAnimator 設定）
        state.speedParameterActive = true;
        // 擺在 Walk 旁邊，方便在 Animator 視窗找到
        var placed = sm.states.FirstOrDefault(s => s.state == walk);
        var states = sm.states;
        for (int i = 0; i < states.Length; i++)
            if (states[i].state == state) states[i].position = placed.position + new Vector3(0f, 90f, 0f);
        sm.states = states;

        // 轉換線：待機 / 走 / 跑（和待機輪播的 wait、look_around）→ LockMove：LockOn（排第一個，優先於原本的走 / 跑切換）
        foreach (var name in new[] { "Idle", "Walk", "Run", "wait", "look_around" })
        {
            var from = Find(sm, name);
            if (from == null) continue;
            var t = from.AddTransition(state);
            t.hasExitTime = false; t.duration = 0.15f; t.hasFixedDuration = true;
            t.AddCondition(AnimatorConditionMode.If, 0f, "LockOn");
            var list = from.transitions.ToList(); list.Remove(t); list.Insert(0, t); from.transitions = list.ToArray();
        }
        // LockMove → 跳躍 / 下落（照 Walk 原本的轉換線複製）→ 沒鎖定：待機 / 跑 / 走
        foreach (var wt in walk.transitions)
        {
            if (wt.destinationState == null || wt.destinationState == idle || wt.destinationState == run || wt.destinationState == state) continue;
            var t = state.AddTransition(wt.destinationState);
            t.hasExitTime = wt.hasExitTime; t.duration = wt.duration; t.hasFixedDuration = wt.hasFixedDuration; t.offset = wt.offset;
            foreach (var c in wt.conditions) t.AddCondition(c.mode, c.threshold, c.parameter);
        }
        AnimatorStateTransition Exit(AnimatorState to)
        {
            var t = state.AddTransition(to);
            t.hasExitTime = false; t.duration = 0.15f; t.hasFixedDuration = true;
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "LockOn");
            return t;
        }
        Exit(idle).AddCondition(AnimatorConditionMode.Less, 0.04f, "Speed");
        Exit(run).AddCondition(AnimatorConditionMode.Greater, 0.66f, "Speed");
        Exit(walk);

        EditorUtility.SetDirty(tree);
        EditorUtility.SetDirty(ctrl);
        AssetDatabase.SaveAssets();
        Debug.Log("[LockMove] 已在 AC_PlayerCatWarrior 加入 LockMove（警戒站姿、往前 = 持刀小跑 CW_GuardStepF、左右側走、倒退）——版本 12/07 19:05");
    }

    static AnimatorState Find(AnimatorStateMachine sm, string name)
    {
        foreach (var s in sm.states) if (s.state.name == name) return s.state;
        foreach (var c in sm.stateMachines) { var f = Find(c.stateMachine, name); if (f != null) return f; }
        return null;
    }

    static void RemoveState(AnimatorStateMachine sm, AnimatorState target)
    {
        if (sm.states.Any(s => s.state == target)) { sm.RemoveState(target); return; }
        foreach (var c in sm.stateMachines) RemoveState(c.stateMachine, target);
    }
}
#endif
