using UnityEngine;

/// <summary>
/// 最後一戰一起作戰的人的動作（FinalGathering 叫 Play；村民沒有出招的動畫，在所有動畫、NpcRoutine 擺完姿勢之後用程式擺手腳）：
///   Punch  女書生的拳：先收拳到腰側、身體擰一下，再一拳打出去（左右輪流）
///   Kick   女書生的腿：右膝先提起來，再往前上方踢出去，身體往後仰
///   Jab    武僧點穴：兩指從耳邊連點三下，又快又準
///   Throw  藥師丟藥瓶：右手舉過頭往後拉，再往前上方甩出去（左手受過傷，不動）
///   Thrust 老漁夫刺魚叉：兩手握叉往後收，再往前一刺，身體跟著往前壓
///   Draw   女鐵匠拉弓：左手持弓伸直對準，右手把弦拉到臉頰旁邊，放箭時右手往後一彈
///   Palm   道士推掌：兩掌收到胸前，再一起往前推出去
///   Leap   輕功（武僧）：在空中縮腿、雙手往後張開（FinalGathering 移動位置，這裡只擺姿勢）
/// 出招到一半（strikeAt）呼叫 onStrike：傷害、特效、丟東西都在那一刻。
/// 道具：女鐵匠手上拿弓（JV_Bow）、老漁夫拿魚叉（JV_Spear），每幀擺到手上（不掛在骨頭底下，模型有縮放）。
/// </summary>
[DefaultExecutionOrder(32300)]
public sealed class AllyMoves : MonoBehaviour
{
    public enum Move { None, Punch, Kick, Jab, Throw, Thrust, Draw, Palm }

    Animator anim;
    Transform hips, chest, lArm, lFore, lHand, rArm, rFore, rHand, lThigh, lKnee, lFoot, rThigh, rKnee, rFoot;
    float armLen = 0.55f, legLen = 0.8f;

    Move move;
    float t, dur, strikeAt;
    bool struck;
    Vector3 aim;
    int side = 1;
    System.Action onStrike;

    /// <summary>輕功：在空中（FinalGathering 設）</summary>
    [System.NonSerialized] public bool Leaping;

    Transform bow, spear;

    public bool Busy => move != Move.None;
    /// <summary>頭（拍臉的鏡頭用）</summary>
    public Transform Head { get; private set; }

    public static AllyMoves For(Transform npc)
    {
        if (npc == null) return null;
        var m = npc.GetComponent<AllyMoves>();
        return m != null ? m : npc.gameObject.AddComponent<AllyMoves>();
    }

    void Awake()
    {
        anim = GetComponentInChildren<Animator>();
        if (anim != null && anim.isHuman)
        {
            Transform B(HumanBodyBones b) => anim.GetBoneTransform(b);
            hips = B(HumanBodyBones.Hips);
            chest = B(HumanBodyBones.UpperChest) ?? B(HumanBodyBones.Chest) ?? B(HumanBodyBones.Spine);
            Head = B(HumanBodyBones.Head);
            lArm = B(HumanBodyBones.LeftUpperArm); lFore = B(HumanBodyBones.LeftLowerArm); lHand = B(HumanBodyBones.LeftHand);
            rArm = B(HumanBodyBones.RightUpperArm); rFore = B(HumanBodyBones.RightLowerArm); rHand = B(HumanBodyBones.RightHand);
            lThigh = B(HumanBodyBones.LeftUpperLeg); lKnee = B(HumanBodyBones.LeftLowerLeg); lFoot = B(HumanBodyBones.LeftFoot);
            rThigh = B(HumanBodyBones.RightUpperLeg); rKnee = B(HumanBodyBones.RightLowerLeg); rFoot = B(HumanBodyBones.RightFoot);
        }
        else
        {
            // Generic 骨架（道士）：照名字找
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                switch (t.name)
                {
                    case "Hips": hips = t; break;
                    case "Head": Head = t; break;
                    case "UpperChest": chest = t; break;
                    case "Chest": if (chest == null) chest = t; break;
                    case "Left_UpperArm": lArm = t; break;
                    case "Left_LowerArm": lFore = t; break;
                    case "Left_Hand": lHand = t; break;
                    case "Right_UpperArm": rArm = t; break;
                    case "Right_LowerArm": rFore = t; break;
                    case "Right_Hand": rHand = t; break;
                    case "Left_UpperLeg": lThigh = t; break;
                    case "Left_LowerLeg": lKnee = t; break;
                    case "Left_Foot": lFoot = t; break;
                    case "Right_UpperLeg": rThigh = t; break;
                    case "Right_LowerLeg": rKnee = t; break;
                    case "Right_Foot": rFoot = t; break;
                }
            }
        }
        if (rArm != null && rFore != null && rHand != null)
            armLen = Vector3.Distance(rArm.position, rFore.position) + Vector3.Distance(rFore.position, rHand.position);
        if (rThigh != null && rKnee != null && rFoot != null)
            legLen = Vector3.Distance(rThigh.position, rKnee.position) + Vector3.Distance(rKnee.position, rFoot.position);
    }

    /// <summary>出一招：aimPoint = 打向哪裡；duration 秒；到 strikeFraction 的時候呼叫 strike；sideSign = 左右手（Punch）</summary>
    public void Play(Move m, Vector3 aimPoint, float duration, System.Action strike, float strikeFraction = 0.45f, int sideSign = 1)
    {
        if (move != Move.None && !struck) onStrike?.Invoke();   // 上一招還沒打出去就被換掉：照樣算
        move = m;
        aim = aimPoint;
        dur = Mathf.Max(0.1f, duration);
        strikeAt = strikeFraction;
        side = sideSign >= 0 ? 1 : -1;
        onStrike = strike;
        struck = false;
        t = 0f;
    }

    // ---------------------------------------------------------------- 道具

    public void HoldBow(bool on) => Prop(ref bow, on, "Weapons/JV_Bow", "AllyBow");
    public void HoldSpear(bool on) => Prop(ref spear, on, "Weapons/JV_Spear", "AllyHarpoon");

    void Prop(ref Transform slot, bool on, string path, string name)
    {
        if (!on)
        {
            if (slot != null) Destroy(slot.gameObject);
            slot = null;
            return;
        }
        if (slot != null) return;
        var prefab = Resources.Load<GameObject>(path);
        if (prefab == null) return;
        var go = Instantiate(prefab);
        go.name = name;
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
        slot = go.transform;
    }

    void OnDestroy()
    {
        if (bow != null) Destroy(bow.gameObject);
        if (spear != null) Destroy(spear.gameObject);
    }

    // ---------------------------------------------------------------- 擺姿勢

    void Update()
    {
        if (move == Move.None) return;
        t += Time.deltaTime;
        if (!struck && t >= dur * strikeAt)
        {
            struck = true;
            var cb = onStrike;
            onStrike = null;
            cb?.Invoke();
        }
        if (t >= dur) move = Move.None;
    }

    void LateUpdate()
    {
        Vector3 up = Vector3.up;
        Vector3 f = transform.forward;
        f.y = 0f;
        f = f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
        Vector3 r = Vector3.Cross(up, f);

        if (Leaping) PoseLeap(f, r);
        if (move != Move.None && rArm != null)
        {
            float u = Mathf.Clamp01(t / dur);
            // w：整體的權重（頭尾淡入淡出）；wind：收招蓄力；k：打出去
            float w = Mathf.SmoothStep(0f, 1f, u / 0.12f) * Mathf.SmoothStep(0f, 1f, (1f - u) / 0.22f);
            float wind = Mathf.SmoothStep(0f, 1f, u / Mathf.Max(0.05f, strikeAt * 0.8f));
            float k = Mathf.SmoothStep(0f, 1f, (u - strikeAt + 0.08f) / 0.12f);
            switch (move)
            {
                case Move.Punch: PosePunch(f, r, w, wind, k); break;
                case Move.Kick: PoseKick(f, r, w, wind, k); break;
                case Move.Jab: PoseJab(f, r, w, u); break;
                case Move.Throw: PoseThrow(f, r, w, wind, k); break;
                case Move.Thrust: PoseThrust(f, r, w, wind, k); break;
                case Move.Draw: PoseDraw(f, r, w, u); break;
                case Move.Palm: PosePalm(f, r, w, wind, k); break;
            }
        }
        PlaceProps(f, r);
    }

    Vector3 AimDir(Vector3 from)
    {
        Vector3 d = aim - from;
        return d.sqrMagnitude > 1e-4f ? d.normalized : transform.forward;
    }

    void Twist(float degrees)
    {
        if (chest != null) chest.rotation = Quaternion.AngleAxis(degrees, Vector3.up) * chest.rotation;
    }

    void PosePunch(Vector3 f, Vector3 r, float w, float wind, float k)
    {
        bool right = side > 0;
        Transform a = right ? rArm : lArm, b = right ? rFore : lFore, c = right ? rHand : lHand;
        Transform oa = right ? lArm : rArm, ob = right ? lFore : rFore, oc = right ? lHand : rHand;
        Twist((-15f * wind * (1f - k) + 25f * k) * side * w);
        Vector3 sh = a.position;
        Vector3 chamber = sh - f * 0.15f * armLen - Vector3.up * 0.2f * armLen + r * side * 0.1f * armLen;
        Vector3 hit = sh + AimDir(sh) * armLen * 0.98f;
        Arm(a, b, c, Vector3.Lerp(chamber, hit, k), side, f, r, w);
        // 另一手護在臉前
        if (oa != null) Arm(oa, ob, oc, oa.position + f * 0.35f * armLen + Vector3.up * 0.15f * armLen + r * side * 0.15f * armLen, -side, f, r, w * 0.8f);
    }

    void PoseKick(Vector3 f, Vector3 r, float w, float wind, float k)
    {
        if (rThigh == null || hips == null) return;
        if (hips != null) hips.rotation = Quaternion.AngleAxis(-14f * k * w, r) * hips.rotation;   // 往後仰
        Vector3 hip = rThigh.position;
        Vector3 chamber = hip + f * 0.35f * legLen - Vector3.up * 0.35f * legLen;
        Vector3 kick = hip + AimDirFlat(hip, f) * legLen * 0.95f + Vector3.up * 0.15f * legLen;
        Vector3 foot = Vector3.Lerp(Vector3.Lerp(rFoot.position, chamber, wind), kick, k);
        TwoBone(rThigh, rKnee, rFoot, foot, hip + f * 0.6f * legLen + Vector3.up * 0.3f * legLen, w);
        // 雙手護身
        if (lArm != null) Arm(lArm, lFore, lHand, lArm.position + f * 0.3f * armLen + Vector3.up * 0.1f * armLen, -1, f, r, w * 0.8f);
        Arm(rArm, rFore, rHand, rArm.position - f * 0.2f * armLen - Vector3.up * 0.5f * armLen + r * 0.2f * armLen, 1, f, r, w * 0.8f);
    }

    Vector3 AimDirFlat(Vector3 from, Vector3 fallback)
    {
        Vector3 d = aim - from;
        d.y = 0f;
        return d.sqrMagnitude > 1e-4f ? d.normalized : fallback;
    }

    void PoseJab(Vector3 f, Vector3 r, float w, float u)
    {
        // 連點三下：每一下從耳邊戳出去再收回
        float p = Mathf.Repeat(u * 3f, 1f);
        float k = p < 0.4f ? Mathf.SmoothStep(0f, 1f, p / 0.4f) : Mathf.SmoothStep(1f, 0f, (p - 0.4f) / 0.6f);
        Vector3 sh = rArm.position;
        Vector3 ear = sh + Vector3.up * 0.25f * armLen + f * 0.1f * armLen;
        Vector3 hit = sh + AimDir(sh) * armLen * 0.97f;
        Arm(rArm, rFore, rHand, Vector3.Lerp(ear, hit, k), 1, f, r, w);
        // 左手立掌在胸前
        if (lArm != null) Arm(lArm, lFore, lHand, lArm.position + f * 0.35f * armLen - Vector3.up * 0.1f * armLen + r * 0.2f * armLen, -1, f, r, w * 0.9f);
        Twist(12f * k * w);
    }

    void PoseThrow(Vector3 f, Vector3 r, float w, float wind, float k)
    {
        Vector3 sh = rArm.position;
        Vector3 back = sh + Vector3.up * 0.55f * armLen - f * 0.35f * armLen + r * 0.15f * armLen;
        Vector3 release = sh + (AimDir(sh) + Vector3.up * 0.5f).normalized * armLen * 0.95f;
        Vector3 rest = rHand.position;
        Vector3 target = k > 0f ? Vector3.Lerp(back, release, k) : Vector3.Lerp(rest, back, wind);
        Arm(rArm, rFore, rHand, target, 1, f, r, w);
        Twist((-20f * wind * (1f - k) + 15f * k) * w);
    }

    void PoseThrust(Vector3 f, Vector3 r, float w, float wind, float k)
    {
        Vector3 sh = rArm.position;
        Vector3 dir = AimDir(sh);
        Vector3 back = sh - f * 0.25f * armLen - Vector3.up * 0.15f * armLen;
        Vector3 thrust = sh + dir * armLen * 0.98f;
        Vector3 hand = Vector3.Lerp(Vector3.Lerp(rHand.position, back, wind), thrust, k);
        Arm(rArm, rFore, rHand, hand, 1, f, r, w);
        // 左手握在叉柄前面一點
        if (lArm != null) Arm(lArm, lFore, lHand, hand + dir * 0.35f * armLen - r * 0.05f, -1, f, r, w);
        if (hips != null) hips.rotation = Quaternion.AngleAxis(10f * k * w, r) * hips.rotation;   // 往前壓
        Twist(18f * k * w);
    }

    void PoseDraw(Vector3 f, Vector3 r, float w, float u)
    {
        if (lArm == null) return;
        Vector3 dir = AimDir(lArm.position);
        // 左手持弓伸直對準
        Arm(lArm, lFore, lHand, lArm.position + dir * armLen * 0.97f, -1, f, r, w);
        // 右手：從弓弦拉到臉頰旁（strikeAt 放箭），放完往後一彈
        Vector3 bowHand = lArm.position + dir * armLen * 0.97f;
        Vector3 cheek = rArm.position + dir * 0.05f + Vector3.up * 0.18f * armLen - r * 0.05f;
        float pull = Mathf.SmoothStep(0f, 1f, (u - 0.1f) / Mathf.Max(0.05f, strikeAt - 0.1f));
        Vector3 hand = u < strikeAt ? Vector3.Lerp(bowHand, cheek, pull) : cheek - dir * 0.12f * armLen * Mathf.SmoothStep(0f, 1f, (u - strikeAt) / 0.1f);
        Arm(rArm, rFore, rHand, hand, 1, f, r, w);
        Twist(-25f * w);
    }

    void PosePalm(Vector3 f, Vector3 r, float w, float wind, float k)
    {
        if (lArm == null) return;
        foreach (int s in new[] { 1, -1 })
        {
            Transform a = s > 0 ? rArm : lArm, b = s > 0 ? rFore : lFore, c = s > 0 ? rHand : lHand;
            Vector3 sh = a.position;
            Vector3 chestP = sh + f * 0.2f * armLen - Vector3.up * 0.15f * armLen - r * s * 0.12f * armLen;
            Vector3 push = sh + AimDir(sh) * armLen * 0.92f - r * s * 0.08f * armLen;
            Arm(a, b, c, Vector3.Lerp(Vector3.Lerp(c.position, chestP, wind), push, k), s, f, r, w);
        }
    }

    void PoseLeap(Vector3 f, Vector3 r)
    {
        // 縮腿、雙手往後張開
        if (hips != null && rThigh != null && lThigh != null)
        {
            Vector3 h = hips.position;
            TwoBone(rThigh, rKnee, rFoot, h - Vector3.up * 0.3f * legLen + f * 0.15f * legLen + r * 0.12f * legLen, h + f * 0.6f * legLen + r * 0.15f, 1f);
            TwoBone(lThigh, lKnee, lFoot, h - Vector3.up * 0.45f * legLen - f * 0.1f * legLen - r * 0.12f * legLen, h + f * 0.6f * legLen - r * 0.15f, 1f);
        }
        if (rArm != null) Arm(rArm, rFore, rHand, rArm.position - f * 0.45f * armLen + r * 0.6f * armLen - Vector3.up * 0.2f * armLen, 1, f, r, 1f);
        if (lArm != null) Arm(lArm, lFore, lHand, lArm.position - f * 0.45f * armLen - r * 0.6f * armLen - Vector3.up * 0.2f * armLen, -1, f, r, 1f);
    }

    /// <summary>弓、魚叉擺到手上</summary>
    void PlaceProps(Vector3 f, Vector3 r)
    {
        if (bow != null && lHand != null)
        {
            // 弓身沿 +Y、弓背朝 +Z：拉弓時弓背朝目標，平常斜斜地垂在身側
            Vector3 dir = move == Move.Draw ? AimDir(lHand.position) : (f - Vector3.up * 0.6f).normalized;
            Vector3 limb = Vector3.ProjectOnPlane(Vector3.up, dir).normalized;
            if (limb.sqrMagnitude < 0.5f) limb = r;
            bow.SetPositionAndRotation(lHand.position, Quaternion.LookRotation(dir, limb));
            bow.rotation = Quaternion.LookRotation(dir, limb);
            // LookRotation 的 up = 弓身（+Y），forward = 弓背（+Z）
        }
        if (spear != null && rHand != null)
        {
            // 魚叉沿 +Y（握把在原點）：刺的時候朝目標，平常斜斜地朝前上方
            Vector3 dir = move == Move.Thrust ? AimDir(rHand.position) : (f + Vector3.up * 0.9f).normalized;
            spear.SetPositionAndRotation(rHand.position - dir * 0.6f, Quaternion.FromToRotation(Vector3.up, dir));
        }
    }

    // ---------------------------------------------------------------- IK

    void Arm(Transform upper, Transform lower, Transform hand, Vector3 target, int s, Vector3 f, Vector3 r, float w)
    {
        if (upper == null || lower == null || hand == null || w <= 0.001f) return;
        Vector3 hint = upper.position + r * s * 0.35f * armLen - f * 0.15f * armLen - Vector3.up * 0.35f * armLen;
        TwoBone(upper, lower, hand, target, hint, w);
    }

    /// <summary>兩節 IK（跟 MonkLessonCutscene 同一套）：a-b-c 三個關節，c 拉到 target，b 往 hint 那邊彎</summary>
    static void TwoBone(Transform a, Transform b, Transform c, Vector3 target, Vector3 hint, float w)
    {
        if (a == null || b == null || c == null) return;
        Quaternion origA = a.rotation, origB = b.localRotation;
        float la = Vector3.Distance(a.position, b.position), lb = Vector3.Distance(b.position, c.position);
        Vector3 toT = target - a.position;
        float lt = Mathf.Clamp(toT.magnitude, Mathf.Abs(la - lb) + 0.01f, la + lb - 0.005f);
        Vector3 u = a.position - b.position, v = c.position - b.position;
        Vector3 n = Vector3.Cross(u, v);
        if (n.sqrMagnitude < 1e-8f) n = Vector3.Cross(toT, hint - a.position);
        if (n.sqrMagnitude > 1e-8f)
        {
            float cur = Vector3.Angle(u, v);
            float want = Mathf.Acos(Mathf.Clamp((la * la + lb * lb - lt * lt) / (2f * la * lb), -1f, 1f)) * Mathf.Rad2Deg;
            b.rotation = Quaternion.AngleAxis(want - cur, n.normalized) * b.rotation;
        }
        Vector3 cur2 = c.position - a.position;
        if (cur2.sqrMagnitude > 1e-8f && toT.sqrMagnitude > 1e-8f) a.rotation = Quaternion.FromToRotation(cur2, toT) * a.rotation;
        Vector3 d = toT.normalized;
        Vector3 e = Vector3.ProjectOnPlane(b.position - a.position, d), h = Vector3.ProjectOnPlane(hint - a.position, d);
        if (e.sqrMagnitude > 1e-8f && h.sqrMagnitude > 1e-8f) a.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(e, h, d), d) * a.rotation;
        if (w < 0.999f)
        {
            Quaternion finA = a.rotation, finB = b.localRotation;
            a.rotation = Quaternion.Slerp(origA, finA, w);
            b.localRotation = Quaternion.Slerp(origB, finB, w);
        }
    }
}
