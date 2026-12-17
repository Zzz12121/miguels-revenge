using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 村民沒在跟玩家說話時的日常：照 stops 的順序走過去、在每一站做一件事（站著東張西望、坐下、打鐵、顧爐火、擦長椅、進屋、看書），做完換下一站，繞一圈再從頭。
/// 玩家走近（noticeRadius 以內）或正在對話時停下來：坐著的先站起來、看著玩家；玩家走開（resumeRadius 以外）才接著做。
/// 坐、打鐵這些動作專案裡沒有適合人形骨架的動畫，用程式在 LateUpdate 擺骨頭（蓋在待機動畫上）。
/// 走路用 Animator 的 Speed / WalkRate（AC_Villager）。
/// </summary>
public class NpcRoutine : MonoBehaviour
{
    public enum Act
    {
        /// <summary>站著（東張西望）</summary>
        Stand,
        /// <summary>坐下（seatY = 坐面的高度）</summary>
        Sit,
        /// <summary>舉鎚往前面敲（鐵砧在正前方）</summary>
        Hammer,
        /// <summary>彎腰顧爐火</summary>
        Tend,
        /// <summary>彎腰擦東西（長椅、桌面）</summary>
        Wipe,
        /// <summary>走進屋裡（人消失一陣子再出來）</summary>
        Inside,
        /// <summary>只是路過的點，不停</summary>
        Pass,
        /// <summary>蹲下來看地上的東西（石頭），一隻手伸過去摸</summary>
        Crouch,
        /// <summary>原地蹦蹦跳跳</summary>
        Hop,
        /// <summary>雙手捧著書低頭看（偶爾翻頁）；seatY &gt; 0 就坐著看。書是 book（只有看書時才出現）</summary>
        Read,
        /// <summary>在桌上的藥缽裡磨藥：左手扶著藥缽、右手拿藥杵畫圈；seatY &gt; 0 就坐著磨。藥杵是 tool（只有磨藥時才出現）</summary>
        Grind,
        /// <summary>雙手握鍬鋤地：鍬舉過頭、往前下方鋤進土裡、拉回來（土噴起來）。鍬是 tool（只有鋤地時才出現；+Y 是鍬柄往鍬頭那一頭、+Z 是鍬刃）</summary>
        Hoe,
        /// <summary>彎腰插秧：上身往前彎、右手一下一下把秧苗插進水田，左手拿著一把秧苗</summary>
        Plant,
    }

    [System.Serializable]
    public struct Stop
    {
        public Vector3 position;
        public float yaw;
        public float duration;
        public Act act;
        public float seatY;
        [Tooltip("走到這一站的速度 (m/s)；0 = 用 walkSpeed。超過 runFrom 就用跑的")]
        public float speed;
        [Tooltip("Inside 用：這間房子的正門。有的話先拉開門、踏上台階走到門檻才進屋（門隨後關上），出來時也是開門、走下台階、關門")]
        public HouseEntryDoor door;
    }

    public Stop[] stops;
    public Animator animator;
    public float walkSpeed = 1.1f;
    [Tooltip("速度超過這個就播跑步（Animator 的 Speed = 2）")]
    public float runFrom = 2f;
    [Tooltip("跑步動畫原本的前進速度（m/s，這個人縮放 1 時）")]
    public float animationRunSpeed = 3.4f;
    [Tooltip("走路動畫原本的前進速度（m/s，這個人縮放 1 時）")]
    public float animationWalkSpeed = 1.72f;
    public float noticeRadius = 4.5f;
    [Tooltip("開：玩家走近也繼續做自己的事（老漁夫坐著釣魚，不站起來）")]
    public bool ignorePlayer;
    public float resumeRadius = 6.5f;
    [Tooltip("Read 的時候捧在手上的書（其他時候藏起來）；書的 +Y 是書頁那面、+Z 是書的上緣")]
    public Transform book;
    [Tooltip("Grind 的時候拿在右手的藥杵（其他時候藏起來）；+Y 是杵頭朝下的那一頭")]
    public Transform tool;
    [Tooltip("沒在看書的時候拿在右手輕輕搧的扇子（扇軸在原點、+Y 是扇面往上、+Z 是扇面朝前）；看書時收起來")]
    public Transform fan;

    [Tooltip("開：會讓路給別的村民（前面有人先停下來等一下，靠太近就往旁邊讓開，對方過去了再回到路線上）。" +
             "給走在街上、田裡的人用；坐著、開門進屋的那幾站不會讓")]
    public bool yieldToOthers;

    [Header("左手受傷")]
    [Tooltip("左手受傷不能動：一直垂在身體旁邊、不跟著走路擺（做事也不動），事情都用右手做")]
    public bool injuredLeftArm;

    /// <summary>現在在做什麼（測試用）</summary>
    public Act CurrentAct => walking ? Act.Pass : stops != null && stops.Length > 0 ? stops[index].act : Act.Stand;
    public bool Walking => walking;

    /// <summary>
    /// 劇情接手（藥師倒藥給玩家，ApothecaryPotionGift）：日常暫停（不走、不坐、不看玩家），
    /// 走路的動畫用 ScriptedSpeed（m/s）；位置、方向、手臂由接手的腳本擺。做完呼叫 ResumeRoutine 走回這一站
    /// </summary>
    [System.NonSerialized] public bool Scripted;
    [System.NonSerialized] public float ScriptedSpeed;
    /// <summary>劇情中坐下（坐面的高度，0 = 站著）：坐在板凳上做事</summary>
    [System.NonSerialized] public float ScriptedSeatY;

    /// <summary>劇情結束：從現在的位置走回目前這一站，接著照常做事</summary>
    public void ResumeRoutine()
    {
        Scripted = false;
        ScriptedSpeed = 0f;
        ScriptedSeatY = 0f;
        if (stops == null || stops.Length == 0) return;
        from = transform.position - sideOff;
        to = stops[index].position;
        seatSlide = SeatApproach(stops[index], out seatFrom);
        if (seatSlide) to = seatFrom;
        pathQueue.Clear();
        if (Detour(from, to, pathQueue)) { pathQueue.Add(to); to = pathQueue[0]; pathQueue.RemoveAt(0); }
        Vector3 d = to - from;
        d.y = 0f;
        walkLen = d.magnitude;
        walkDone = 0f;
        stoneLift = stoneLiftVel = 0f;   // from 已經是抬過的高度，不要再抬一次
        stepY = from.y; stepYVel = 0f;
        legSpeed = stops[index].speed > 0f ? stops[index].speed : walkSpeed;
        walking = walkLen > 0.05f;
        timer = stops[index].duration;
    }
    public bool Interrupted => interrupted;
    public int StopIndex => index;
    public float SitWeight => sitW;

    int index;
    float lastSeatY; // 最後一次坐的坐面高度（站起來的過程用）
    bool doorMutedTalk; // 開門的動畫進行中把對話關掉了（門的動作做完再打開）
    float timer, walkDone, walkLen, sitW, actW, insideT, crouchW, hopW, readW, fanW, legSpeed;
    Vector3 modelRest;
    bool modelRestSet;
    bool walking, interrupted, hidden;
    float stoneLift, stoneLiftVel;
    float stepY, stepYVel; // 走上 / 走下高低差（鐵匠鋪的地板、台階）時腳底的高度
    // 坐下的那一站：先走到座位旁邊站好（seatFrom，前面優先），轉身朝座位的方向，一邊坐下一邊滑到坐面上；起身時反過來。
    // 以前直接走到坐面正中間才開始坐，腳會先穿過長椅、板凳
    Vector3 seatFrom;
    bool seatSlide;
    // 直直走過去會穿過長椅、矮桌、板凳（例如從長椅後面走到前面坐下）：先走到它的轉角外面（一個或兩個轉角），再走到真正的目的地。
    // pathQueue = 現在這一段走完之後還要走的點（最後一個是真正的目的地）
    readonly List<Vector3> pathQueue = new List<Vector3>();
    static readonly RaycastHit[] pathHits = new RaycastHit[16];
    static readonly Collider[] seatOverlap = new Collider[16];
    Vector3 from, to;
    // 讓路（yieldToOthers）：sideOff 是往旁邊挪的量（加在路線算出來的位置上），sideDir 是這一次往哪邊讓（讓完才換），
    // yieldWait = 前面有人、停下來等了多久（太久就從旁邊繞過去：對方可能站著不動）
    Vector3 sideOff, sideDir;
    float yieldWait;
    bool yieldHold;
    Transform lastOther;          // 上一幀最近的那個人（算他走多快、往哪走）
    Vector3 lastOtherPos, otherVel;
    static readonly Collider[] crowd = new Collider[16];
    const float YieldAhead = 1.5f, YieldNear = 1.1f, YieldClear = 1.6f, YieldStep = 0.85f, YieldMaxWait = 2f;
    const float YieldLook = 3f;        // 找多遠以內的人
    const float YieldLead = 0.5f;      // 對方衝過來時提早讓：多讓「靠近的速度 × 這麼多秒」的距離
    const float YieldMove = 2.2f;      // 往旁邊挪的速度 (m/s)
    MerchantNPC npc;
    Transform player;
    Renderer[] renderers;
    float seed;

    Transform hips, spine, head, lUp, lLow, lFoot, rUp, rLow, rFoot, lArm, lFore, lHand, rArm, rFore, rHand;
    Transform lMiddle, rMiddle, lThumb, rThumb; // 手指根部：算手掌中心、手掌朝哪
    bool bonesFound;

    static readonly int SpeedId = Animator.StringToHash("Speed");
    static readonly int WalkRateId = Animator.StringToHash("WalkRate");

    void Start()
    {
        npc = GetComponent<MerchantNPC>();
        var hp = PlayerHealth.Find();
        if (hp != null) player = hp.transform;
        renderers = GetComponentsInChildren<Renderer>(true);
        seed = Random.value * 10f;
        // 坐下、打鐵是在 LateUpdate 擺骨頭：Animator 被剔除時（主鏡頭沒看到）會在別的鏡頭（對話的半身像）拍的時候蓋掉，所以一直更新
        if (animator != null) animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        if (stops == null || stops.Length == 0) { enabled = false; return; }
        index = 0;
        transform.SetPositionAndRotation(stops[0].position, Quaternion.Euler(0f, stops[0].yaw, 0f));
        timer = stops[0].duration * Random.Range(0.3f, 1f);
        seatSlide = SeatApproach(stops[0], out seatFrom);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        bool talking = npc != null && npc.InConversation;
        bool near = false;
        bool atDoor = doorPhase != DoorPhase.None; // 正在開門、上下台階：不停下來看玩家
        if (player != null && !hidden && !atDoor && !Scripted)
        {
            Vector3 d = player.position - transform.position;
            d.y = 0f;
            near = !ignorePlayer && d.magnitude < (interrupted ? resumeRadius : noticeRadius);
            if (near && !talking && d.sqrMagnitude > 0.01f) Face(d, 220f);
        }
        interrupted = (near || (talking && !ignorePlayer)) && !hidden && !atDoor && !Scripted;

        var stop = stops[index];
        float speed = 0f;
        float wantSit = 0f, wantAct = 0f, wantCrouch = 0f, wantHop = 0f, wantRead = 0f;
        Vector3 oldOff = sideOff;
        bool placed = false;
        if (yieldToOthers && !Scripted && !hidden && !atDoor && !seatSlide && sitW <= 0.02f) UpdateYield(dt);
        else yieldHold = false;

        if (Scripted)
        {
            speed = ScriptedSpeed; // 做事的姿勢都慢慢收掉（wantXxx = 0）；要坐就坐
            if (ScriptedSeatY > 0f) wantSit = 1f;
        }
        else if (atDoor)
        {
            speed = UpdateDoor(stop, dt);
        }
        else if (hidden)
        {
            // 在屋裡：時間到了才出來（有門的先拉開門，門開了才走出來）
            insideT -= dt;
            if (insideT <= 0f)
            {
                if (stop.act == Act.Inside && stop.door != null && stop.door.inside != null)
                {
                    // 有門：人出現在門檻後面（屋裡）、朝外，伸手拉開門才走出來
                    Vector3 o = stop.door.outside != null ? stop.door.outside.position : stop.position;
                    Vector3 inP = stop.door.inside.position;
                    transform.SetPositionAndRotation(Inner(inP, o), Quaternion.LookRotation(Flat(o - inP).normalized));
                    SetHidden(false, false);
                    BeginDoor(DoorPhase.OpenOut);
                }
                else SetHidden(false);
            }
        }
        else if (interrupted)
        {
            // 停下來看著玩家（坐著的先站起來）
        }
        else if (walking)
        {
            if (!yieldHold) walkDone += legSpeed * dt;
            float t = walkLen > 0.001f ? Mathf.Clamp01(walkDone / walkLen) : 1f;
            // 路線經過房子牆腳的石基座（HouseStoneColliders）：腳抬到石頭上，不穿進石頭裡（慢慢抬、慢慢放下）
            // 這一段有高低差（走上鐵匠鋪的地板、台階）：腳底跟著真的地面走，走到地板邊緣才踏上去，
            // 不是一路斜斜地升高（以前走到地板邊緣時腳還在地板底下，小腿插進地板和石基座）
            Vector3 p = Vector3.Lerp(from, to, t);
            p.y = StepSurface(p, to - from);
            transform.position = OverStone(p, to - from) + sideOff;
            placed = true;
            Vector3 dir = to - from;
            dir.y = 0f;
            Face(dir, 300f);
            speed = yieldHold ? 0f : legSpeed;
            if (t >= 1f && pathQueue.Count > 0)
            {
                // 繞到轉角了：接著走下一段
                from = transform.position - sideOff;
                to = pathQueue[0];
                pathQueue.RemoveAt(0);
                Vector3 d2 = to - from;
                d2.y = 0f;
                walkLen = d2.magnitude;
                walkDone = 0f;
                stoneLift = stoneLiftVel = 0f;
                stepY = from.y; stepYVel = 0f;
                t = 0f;
            }
            if (t >= 1f)
            {
                walking = false;
                timer = stop.duration;
                if (stop.act == Act.Inside)
                {
                    // 有門：先停在門口把門拉開（UpdateDoor 接著踏上台階進去）；沒有門就直接進屋
                    if (stop.door != null) BeginDoor(DoorPhase.UpIn);
                    else { SetHidden(true); insideT = stop.duration; }
                }
            }
        }
        else
        {
            // 在這一站：轉到該面向的方向，做這站的事
            Vector3 yawDir = Quaternion.Euler(0f, stop.yaw, 0f) * Vector3.forward;
            if (stop.act != Act.Pass) Face(yawDir, 160f);
            // 從座位旁邊坐下：先轉到座位朝的方向（背對椅子）才坐
            bool seatReady = !seatSlide || sitW > 0.05f || Vector3.Angle(Flat(transform.forward), yawDir) < 30f;
            if (stop.act == Act.Sit) wantSit = seatReady ? 1f : 0f;
            else if (stop.act == Act.Hammer || stop.act == Act.Tend || stop.act == Act.Wipe || stop.act == Act.Hoe || stop.act == Act.Plant) wantAct = 1f;
            else if (stop.act == Act.Grind) { if (seatReady) { wantAct = 1f; if (stop.seatY > 0f) wantSit = 1f; } }
            else if (stop.act == Act.Crouch) wantCrouch = 1f;
            else if (stop.act == Act.Hop) wantHop = 1f;
            else if (stop.act == Act.Read) { if (seatReady) { wantRead = 1f; if (stop.seatY > 0f) wantSit = 1f; } }
            timer -= dt;
            // 坐著的要先站起來才走（看書的先把書收起來）
            if (timer <= 0f && sitW <= 0.02f && actW <= 0.05f && crouchW <= 0.05f && hopW <= 0.05f && readW <= 0.05f) StartWalk();
            else if (timer <= 0f)
            {
                wantAct = 0f; wantCrouch = 0f; wantHop = 0f; wantRead = 0f;
                if (readW <= 0.3f && actW <= 0.3f) wantSit = 0f;
            }
        }

        // 讓路：沒在走的時候（站著、做事、看玩家）也跟著挪開
        if (!placed && sideOff != oldOff) transform.position += sideOff - oldOff;

        sitW = Mathf.MoveTowards(sitW, wantSit, dt * 2.2f);
        if (seatSlide && !walking && !hidden && !Scripted && doorPhase == DoorPhase.None)
            transform.position = Vector3.Lerp(seatFrom, stops[index].position, Mathf.SmoothStep(0f, 1f, sitW));
        // 開門、關門、進出屋子的動畫進行中不能對話（對話提示也不出現）；在屋裡另外由 SetHidden 關掉；劇情（Scripted）由劇情自己管
        // （只還原自己關掉的，其他系統關掉的對話不會被打開）
        if (npc != null && !hidden && !Scripted)
        {
            if (doorPhase != DoorPhase.None && npc.enabled && !npc.InConversation) { npc.enabled = false; doorMutedTalk = true; }
            else if (doorPhase == DoorPhase.None && doorMutedTalk) { npc.enabled = true; doorMutedTalk = false; }
        }
        readW = Mathf.MoveTowards(readW, wantRead, dt * 2f);
        if (fan != null)
        {
            fanW = Mathf.MoveTowards(fanW, readW < 0.05f && actW < 0.05f && !hidden && doorPhase == DoorPhase.None && !Scripted ? 1f : 0f, dt * 4f); // 拉門時先把扇子收起來
            bool showFan = fanW > 0.35f && !hidden;
            if (fan.gameObject.activeSelf != showFan) fan.gameObject.SetActive(showFan);
        }
        if (tool != null)
        {
            var toolAct = stops[index].act;
            bool show = actW > 0.25f && !hidden && !walking && !Scripted && (toolAct == Act.Grind || toolAct == Act.Hoe);
            if (tool.gameObject.activeSelf != show) tool.gameObject.SetActive(show);
        }
        if (book != null)
        {
            bool show = readW > 0.25f && !hidden;
            if (book.gameObject.activeSelf != show) book.gameObject.SetActive(show);
        }
        actW = Mathf.MoveTowards(actW, wantAct, dt * 3f);
        crouchW = Mathf.MoveTowards(crouchW, wantCrouch, dt * 3f);
        hopW = Mathf.MoveTowards(hopW, wantHop, dt * 4f);

        if (animator != null)
        {
            bool run = speed >= runFrom;
            float natural = (run ? animationRunSpeed : animationWalkSpeed) * transform.lossyScale.y;
            animator.SetFloat(SpeedId, speed > 0f ? (run ? 2f : 1f) : 0f, 0.12f, dt);
            animator.SetFloat(WalkRateId, speed > 0f ? speed / Mathf.Max(0.1f, natural) : 1f);
        }
    }

    /// <summary>
    /// 讓路：找最近的別的村民（有 MerchantNPC 的碰撞體），順便算他走多快、往哪走。
    /// 走路時前面 YieldAhead 以內有人：停下來等（最多 YieldMaxWait 秒，之後照走、靠近了就從旁邊繞過去）；
    /// 跟誰靠到 YieldNear（對方衝過來的話再加「靠近的速度 × YieldLead」）以內：往旁邊挪 YieldStep——
    /// 對方在走：往離開他那條路的那一邊；對方站著：走路時先往自己的右手邊（那邊靠近對方就換左邊）；擋到東西就換邊，兩邊都擋住就不挪。
    /// 對方離開 YieldClear 以外再慢慢挪回路線上
    /// </summary>
    void UpdateYield(float dt)
    {
        Vector3 rel = Vector3.zero;
        Transform otherT = null;
        float best = float.MaxValue;
        int n = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up * 0.9f, YieldLook, crowd, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = crowd[i];
            if (c == null || c.transform.IsChildOf(transform)) continue;
            var other = c.GetComponentInParent<MerchantNPC>();
            if (other == null || other.transform == transform) continue;
            Vector3 d = Flat(other.transform.position - transform.position);
            if (d.sqrMagnitude < best) { best = d.sqrMagnitude; rel = d; otherT = other.transform; }
        }
        if (otherT != null && otherT == lastOther && dt > 1e-4f) otherVel = Vector3.Lerp(otherVel, Flat(otherT.position - lastOtherPos) / dt, 0.35f);
        else otherVel = Vector3.zero;
        lastOther = otherT;
        if (otherT != null) lastOtherPos = otherT.position;

        float dist = Mathf.Sqrt(best);
        Vector3 toOther = otherT != null ? rel / Mathf.Max(dist, 0.01f) : Vector3.zero;
        Vector3 fwd = walking ? Flat(to - from) : Vector3.zero;
        bool ahead = walking && fwd.sqrMagnitude > 0.0025f && dist < YieldAhead && Vector3.Dot(toOther, fwd.normalized) > 0.4f;
        yieldWait = ahead ? yieldWait + dt : 0f;
        yieldHold = ahead && yieldWait < YieldMaxWait;
        Vector3 myVel = walking && !yieldHold && fwd.sqrMagnitude > 0.0025f ? fwd.normalized * legSpeed : Vector3.zero;
        float closing = Mathf.Max(0f, -Vector3.Dot(otherVel - myVel, toOther));   // 兩個人互相靠近的速度

        Vector3 want = Vector3.zero;
        if (dist < YieldNear + closing * YieldLead)
        {
            if (sideDir == Vector3.zero)
            {
                Vector3 right;
                if (otherVel.sqrMagnitude > 0.09f)
                {
                    // 對方在走：往他那條路的旁邊讓（正面衝過來、從後面追上來都一樣）
                    Vector3 perp = Vector3.Cross(Vector3.up, otherVel.normalized);
                    float side = Vector3.Dot(perp, -toOther);
                    right = Mathf.Abs(side) > 0.1f ? perp * Mathf.Sign(side)
                        : Vector3.Cross(Vector3.up, fwd.sqrMagnitude > 0.0025f ? fwd.normalized : toOther);
                }
                else
                {
                    right = Vector3.Cross(Vector3.up, fwd.sqrMagnitude > 0.0025f ? fwd.normalized : toOther);
                    if (Vector3.Dot(right, toOther) > 0.2f) right = -right;
                }
                Vector3 baseP = transform.position - sideOff;
                if (SideBlocked(baseP + right * YieldStep, baseP.y)) right = -right;
                sideDir = SideBlocked(baseP + right * YieldStep, baseP.y) ? Vector3.zero : right;
            }
            want = sideDir * YieldStep;
        }
        else if (dist < YieldClear && sideDir != Vector3.zero) want = sideDir * YieldStep;   // 還沒走遠：先不要挪回去
        else sideDir = Vector3.zero;
        sideOff = Vector3.MoveTowards(sideOff, want, dt * YieldMove);
    }

    /// <summary>往旁邊讓到這裡會不會撞到東西（牆、攤子、石基座；地面、別的村民、玩家不算）</summary>
    static bool SideBlocked(Vector3 p, float groundY)
    {
        int n = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * 0.45f, p + Vector3.up * 1.5f, 0.35f, crowd, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = crowd[i];
            if (c == null || c is TerrainCollider || c is CharacterController) continue;
            if (c.bounds.max.y < groundY + 0.06f) continue;
            if (c.GetComponentInParent<MerchantNPC>() != null || c.GetComponentInParent<PlayerHealth>() != null) continue;
            return true;
        }
        return false;
    }

    void StartWalk()
    {
        index = (index + 1) % stops.Length;
        from = transform.position - sideOff;
        to = stops[index].position;
        seatSlide = SeatApproach(stops[index], out seatFrom);
        if (seatSlide) to = seatFrom;
        pathQueue.Clear();
        if (Detour(from, to, pathQueue)) { pathQueue.Add(to); to = pathQueue[0]; pathQueue.RemoveAt(0); }
        Vector3 d = to - from;
        d.y = 0f;
        walkLen = d.magnitude;
        walkDone = 0f;
        stoneLift = stoneLiftVel = 0f;   // from 已經是抬過的高度，不要再抬一次
        stepY = from.y; stepYVel = 0f;
        legSpeed = stops[index].speed > 0f ? stops[index].speed : walkSpeed;
        walking = true;
        if (walkLen < 0.05f) { walking = false; timer = stops[index].duration; }
    }

    void SetHidden(bool hide, bool sound = true)
    {
        hidden = hide;
        foreach (var r in renderers) if (r != null) r.enabled = !hide;
        if (npc != null) npc.enabled = !hide; // 在屋裡的時候不能對話
        foreach (var c in GetComponents<Collider>()) c.enabled = !hide;
        if (!hide) timer = 0f;
        if (!sound) return;
        if (!hide) GameAudio.Play("SFX/RPG/doorOpen_1", transform.position, 0.5f, 1.1f, 0.05f, 1f, 20f);
        else GameAudio.Play("SFX/RPG/doorClose_2", transform.position, 0.5f, 1.1f, 0.05f, 1f, 20f);
    }

    // ---------------- 開門進屋 / 出屋 ----------------

    // 進屋：UpIn 踏上台階到門前 → OpenIn 伸手拉開門 → StepIn 跨過門檻 → CloseIn 轉身、伸手把門拉上 → 人進屋（消失）
    // 出屋：OpenOut 在門檻後面伸手拉開門 → StepOut 跨出門檻到門前 → CloseOut 轉身、伸手把門拉上 → DownOut 走下台階
    enum DoorPhase { None, UpIn, OpenIn, StepIn, CloseIn, OpenOut, StepOut, CloseOut, DownOut }
    DoorPhase doorPhase;
    float doorT, handT;
    Vector3 doorFrom;
    // 拉門的手：0 = 沒拉，1 = 手放在門板的引手上；doorHandDoor 是現在拉的那扇門
    float doorHandW;
    HouseEntryDoor doorHandDoor;
    bool doorHandStarted, doorHandSidesSet;
    float doorSideSpeed; // 拉門前橫著挪步的速度（Animator 用）
    readonly bool[] doorHandLeft = new bool[2];

    /// <summary>現在在門口開門、上下台階（測試用）</summary>
    public bool AtDoor => doorPhase != DoorPhase.None;
    public bool Hidden => hidden;
    /// <summary>拉門的手放在門上多少（測試用）</summary>
    public float DoorHandWeight => doorHandW;
    public string DoorPhaseName => doorPhase.ToString();

    /// <summary>
    /// 坐下的那一站（Sit、坐著看書、坐著磨藥）：座位旁邊哪裡可以站著準備坐下。前面優先，再來後面、左右；
    /// 要有地面（跟這一站的地面差不多高）、站得下一個人（不撞到長椅、桌子）。都不行（例如坐在棧橋邊）就照舊直接走到坐面上
    /// </summary>
    bool SeatApproach(Stop st, out Vector3 p)
    {
        p = st.position;
        if (st.seatY <= 0f || !(st.act == Act.Sit || st.act == Act.Read || st.act == Act.Grind)) return false;
        float s = transform.lossyScale.y;
        Vector3 f = Quaternion.Euler(0f, st.yaw, 0f) * Vector3.forward;
        Vector3 r = Vector3.Cross(Vector3.up, f);
        for (int k = 0; k < 4; k++)
        {
            Vector3 d = k == 0 ? f : k == 1 ? -f : k == 2 ? r : -r;
            Vector3 c = st.position + d * 0.45f * s;
            float g = GroundBelow(c + Vector3.up * 0.6f * s, 1.4f * s);
            if (float.IsNegativeInfinity(g) || Mathf.Abs(g - st.position.y) > 0.25f * s) continue;
            c.y = g;
            if (SeatSpotBlocked(c, s)) continue;
            p = c;
            return true;
        }
        return false;
    }

    /// <summary>
    /// a → b 直直走過去，膝蓋的高度會不會撞到矮的小東西（長椅、矮桌、板凳：高不到 1.2 m、長寬不到 4 m）：
    /// 會的話用它外框四個角往外 0.35 m 的點繞過去——先試一個轉角，不行（例如從長椅正前方走到正後方）就試相鄰的兩個轉角，
    /// 每一段都走得通、總路程最短的放進 vias。牆、房子、石基座不管（路線本來就照它們排）
    /// </summary>
    bool Detour(Vector3 a, Vector3 b, List<Vector3> vias)
    {
        float s = transform.lossyScale.y;
        if (Flat(b - a).magnitude < 0.3f) return false;
        var blocker = PathBlocker(a, b, s);
        if (blocker == null) return false;
        Bounds bb = blocker.bounds;
        float m = 0.35f * s;
        var c = new Vector3[4];
        for (int i = 0; i < 4; i++)
        {
            c[i] = new Vector3(i % 2 == 0 ? bb.min.x - m : bb.max.x + m, a.y, i < 2 ? bb.min.z - m : bb.max.z + m);
            float g = GroundBelow(c[i] + Vector3.up * 0.8f * s, 2f * s);
            c[i].y = !float.IsNegativeInfinity(g) && Mathf.Abs(g - a.y) < 0.3f * s ? g : Mathf.Lerp(a.y, b.y, 0.5f);
        }
        float best = float.MaxValue;
        int b1 = -1, b2 = -1;
        for (int i = 0; i < 4; i++)
        {
            if (PathBlocker(a, c[i], s) != null) continue;
            if (PathBlocker(c[i], b, s) == null)
            {
                float cost = Flat(c[i] - a).magnitude + Flat(b - c[i]).magnitude;
                if (cost < best) { best = cost; b1 = i; b2 = -1; }
            }
            for (int j = 0; j < 4; j++)
            {
                // 相鄰的轉角（x 或 z 一樣的那兩個）
                if (j == i || (i % 2 != j % 2 && i / 2 != j / 2)) continue;
                if (PathBlocker(c[i], c[j], s) != null || PathBlocker(c[j], b, s) != null) continue;
                float cost = Flat(c[i] - a).magnitude + Flat(c[j] - c[i]).magnitude + Flat(b - c[j]).magnitude;
                if (cost < best) { best = cost; b1 = i; b2 = j; }
            }
        }
        if (b1 < 0) return false;
        vias.Add(c[b1]);
        if (b2 >= 0) vias.Add(c[b2]);
        return true;
    }

    Collider PathBlocker(Vector3 a, Vector3 b, float s)
    {
        Vector3 d = b - a;
        float len = d.magnitude;
        if (len < 1e-3f) return null;
        int n = Physics.SphereCastNonAlloc(a + Vector3.up * 0.3f * s, 0.1f * s, d / len, pathHits, len, ~(1 << 2), QueryTriggerInteraction.Ignore);
        Collider hit = null;
        float near = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            var c = pathHits[i].collider;
            if (c == null || pathHits[i].distance <= 0f || c is TerrainCollider || c is CharacterController || c.transform.IsChildOf(transform)) continue;
            if (c.name.StartsWith("StoneSlab_01")) continue;
            if (c.GetComponentInParent<NpcRoutine>() != null || c.GetComponentInParent<PlayerHealth>() != null || c.GetComponentInParent<MerchantNPC>() != null) continue;
            var bb = c.bounds;
            if (bb.size.y > 1.2f * s || bb.size.x > 4f || bb.size.z > 4f) continue;
            if (pathHits[i].distance < near) { near = pathHits[i].distance; hit = c; }
        }
        return hit;
    }

    bool SeatSpotBlocked(Vector3 feet, float s)
    {
        int n = Physics.OverlapCapsuleNonAlloc(feet + Vector3.up * 0.3f * s, feet + Vector3.up * 1.5f * s, 0.16f * s, seatOverlap, ~(1 << 2), QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = seatOverlap[i];
            if (c == null || c.transform.IsChildOf(transform) || c is CharacterController) continue;
            if (c.GetComponentInParent<NpcRoutine>() != null || c.GetComponentInParent<PlayerHealth>() != null) continue;
            return true;
        }
        return false;
    }

    void BeginDoor(DoorPhase phase)
    {
        doorPhase = phase;
        doorT = 0f;
        handT = 0f;
        doorHandStarted = false;
        doorHandSidesSet = false;
        doorFrom = transform.position;
        stoneLift = stoneLiftVel = 0f;
    }

    /// <summary>屋裡、門檻後面 0.3 m（地板的高度）：在這裡轉身關門，門板滑回來不會碰到身體</summary>
    static Vector3 Inner(Vector3 inP, Vector3 outP) => inP - Flat(outP - inP).normalized * 0.3f;

    /// <summary>門前（門檻外約 0.4 m）：有緣側就站在緣側上，沒有就站在地上</summary>
    Vector3 Porch(HouseEntryDoor door, Vector3 inP, Vector3 outP)
    {
        Vector3 outward = Flat(outP - inP).normalized;
        Vector3 p = inP + outward * 0.55f;
        float y = outP.y;
        int n = Physics.RaycastNonAlloc(new Vector3(p.x, inP.y + 0.4f, p.z), Vector3.down, sitHits, inP.y + 0.4f - outP.y + 0.3f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.NegativeInfinity;
        for (int i = 0; i < n; i++)
        {
            var h = sitHits[i];
            if (h.collider.transform.IsChildOf(transform)) continue;
            if (h.point.y > best) best = h.point.y;
        }
        if (best > float.NegativeInfinity) y = Mathf.Clamp(best, outP.y, inP.y);
        p.y = y;
        return p;
    }

    /// <summary>
    /// 伸手拉門：先轉向門（關門時要轉身）→ 兩手伸到兩片門板的引手上 → 門開始滑、手跟著門板推開 / 拉上 →
    /// 門滑到手搆不到（開門）或關好了（關門）手放下來。回傳 true = 做完了。
    /// </summary>
    bool PullDoor(HouseEntryDoor door, Vector3 toDoor, bool open, float dt)
    {
        doorHandDoor = door;
        doorSideSpeed = 0f;
        Face(toDoor, 330f);
        Vector3 f = transform.forward;
        if (!doorHandStarted && Vector3.Angle(Flat(f), Flat(toDoor)) > 12f) { doorHandW = Mathf.MoveTowards(doorHandW, 0f, dt * 4f); return false; }
        bool single = door.panels != null && door.panels.Length == 1;
        if (single && !doorHandStarted && handT <= 0f)
        {
            // 只有一扇：先橫著挪到引手前面（引手在要用的那隻手前方約 0.2 m），手才搆得到、拉得動
            Vector3 right = Vector3.Cross(Vector3.up, Flat(toDoor).normalized);
            float s = transform.lossyScale.y;
            Vector3 grip = door.Grip(0, transform.position.y + 1.02f * s, transform.position);
            float lat = Vector3.Dot(grip - transform.position, right);
            bool useLeft = lat < 0f && !injuredLeftArm;
            doorHandLeft[0] = useLeft;
            doorHandSidesSet = true;
            float move = lat - (useLeft ? -0.2f : 0.2f) * s;
            if (Mathf.Abs(move) > 0.03f)
            {
                float step = Mathf.Clamp(move, -0.9f * dt, 0.9f * dt);
                transform.position += right * step;
                doorSideSpeed = 0.9f;
                return false;
            }
        }
        handT += dt;
        const float reach = 0.35f;
        if (!doorHandStarted)
        {
            doorHandW = Mathf.SmoothStep(0f, 1f, handT / reach);
            if (handT >= reach)
            {
                doorHandStarted = true;
                if (open) door.Open(); else door.Close();
            }
            return false;
        }
        if (open)
        {
            // 推到一半多手就搆不到了，手放下來、門自己滑到底
            doorHandW = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 0.95f, door.Progress));
            return door.IsOpen && doorHandW <= 0.001f;
        }
        // 關門：門板滑回來碰到手、一起拉到關好；關好了手才放下（只有一扇的門板要滑很遠，拉過一半手就放開）
        if (single)
        {
            doorHandW = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 0.1f, door.Progress));
            return door.IsClosed && doorHandW <= 0.001f;
        }
        if (!door.IsClosed) { doorHandW = 1f; return false; }
        doorHandW = Mathf.MoveTowards(doorHandW, 0f, dt * 4f);
        return doorHandW <= 0.001f;
    }

    /// <summary>
    /// 進屋：踏上台階到門前 → 伸手拉開門 → 跨過門檻 → 轉身把門拉上 → 人進屋（消失）。
    /// 出屋：人出現在門檻後面、伸手拉開門 → 跨出來 → 轉身把門拉上 → 走下台階。回傳這一幀走路的速度（Animator 用）。
    /// </summary>
    float UpdateDoor(Stop stop, float dt)
    {
        var door = stop.door;
        if (door == null || door.inside == null) { doorPhase = DoorPhase.None; doorHandW = 0f; if (hidden) SetHidden(false); return 0f; }
        Vector3 outP = door.outside != null ? door.outside.position : stop.position;
        Vector3 inP = door.inside.position;
        Vector3 inward = inP - outP;
        inward.y = 0f;
        Vector3 porch = Porch(door, inP, outP);
        float stepSpeed = walkSpeed * 0.75f;
        switch (doorPhase)
        {
            case DoorPhase.UpIn:
            {
                doorHandW = 0f;
                doorT += stepSpeed * dt / Mathf.Max(0.25f, Flat(porch - doorFrom).magnitude);
                transform.position = OverStone(StepPath(doorFrom, porch, doorT), porch - doorFrom);
                Face(inward, 300f);
                if (doorT >= 1f) BeginDoor(DoorPhase.OpenIn);
                return doorT < 1f ? stepSpeed : 0f;
            }
            case DoorPhase.OpenIn:
                if (PullDoor(door, inward, true, dt)) BeginDoor(DoorPhase.StepIn);
                return doorSideSpeed;
            case DoorPhase.StepIn:
            {
                Vector3 inner = Inner(inP, outP);
                doorT += stepSpeed * dt / Mathf.Max(0.3f, Flat(inner - doorFrom).magnitude);
                transform.position = OverStone(StepPath(doorFrom, inner, doorT), inner - doorFrom);
                Face(inward, 300f);
                if (doorT >= 1f) BeginDoor(DoorPhase.CloseIn);
                return stepSpeed;
            }
            case DoorPhase.CloseIn:
                if (PullDoor(door, -inward, false, dt))
                {
                    SetHidden(true, false);
                    insideT = stop.duration;
                    doorPhase = DoorPhase.None;
                }
                return doorSideSpeed;
            case DoorPhase.OpenOut:
                if (PullDoor(door, -inward, true, dt)) BeginDoor(DoorPhase.StepOut);
                return doorSideSpeed;
            case DoorPhase.StepOut:
            {
                doorT += stepSpeed * dt / Mathf.Max(0.3f, Flat(porch - doorFrom).magnitude);
                transform.position = OverStone(StepPath(doorFrom, porch, doorT), porch - doorFrom);
                Face(-inward, 300f);
                if (doorT >= 1f) BeginDoor(DoorPhase.CloseOut);
                return stepSpeed;
            }
            case DoorPhase.CloseOut:
                if (PullDoor(door, inward, false, dt)) BeginDoor(DoorPhase.DownOut);
                return doorSideSpeed;
            case DoorPhase.DownOut:
            {
                doorHandW = 0f;
                doorT += stepSpeed * dt / Mathf.Max(0.25f, Flat(outP - doorFrom).magnitude);
                transform.position = OverStone(StepPath(doorFrom, outP, doorT), outP - doorFrom);
                Face(-inward, 300f);
                if (doorT >= 1f)
                {
                    doorPhase = DoorPhase.None;
                    timer = 0f; // 接著走去下一站
                }
                return stepSpeed;
            }
        }
        return 0f;
    }

    /// <summary>
    /// 拉門的手（LateUpdate）：兩手各放在一片門板的引手上（左邊那片用左手），身體微微前傾；手肘往外下方彎。
    /// 手掌朝著門板。門板滑遠了手搆不到就伸直（IK 只伸到手臂的長度）。
    /// </summary>
    void PoseDoorHands(float w, Vector3 up, Vector3 fwd, Vector3 side, float s)
    {
        var door = doorHandDoor;
        if (door == null || door.panels == null) return;
        float e = Mathf.SmoothStep(0f, 1f, w);
        if (spine != null) spine.rotation = Quaternion.AngleAxis(7f * e, side) * spine.rotation;
        float handY = transform.position.y + 1.02f * s;
        for (int i = 0; i < door.panels.Length && i < 2; i++)
        {
            Vector3 grip = door.Grip(i, handY, transform.position);
            // 用哪隻手：開始拉的時候決定，之後不換（只開一扇的門板會從身體一邊滑到另一邊）
            if (!doorHandSidesSet)
            {
                for (int k = 0; k < door.panels.Length && k < 2; k++)
                    doorHandLeft[k] = Vector3.Dot(door.Grip(k, handY, transform.position) - transform.position, side) < 0f;
                doorHandSidesSet = true;
            }
            bool left = doorHandLeft[i];
            if (left && injuredLeftArm)
            {
                if (door.panels.Length > 1) continue; // 左手受傷：兩扇的門只用右手拉右邊那扇
                left = false;                          // 只有一扇：右手伸過去拉
            }
            Transform a = left ? lArm : rArm, b = left ? lFore : rFore, c = left ? lHand : rHand;
            if (a == null || b == null || c == null) continue;
            Vector3 pole = a.position - up * 0.45f * s + side * (left ? -0.4f : 0.4f) * s - fwd * 0.15f * s;
            // 手掌中心放在引手上：手腕的目標往回退「手腕到手掌中心」那一段
            Vector3 palmOff = Palm(c, left ? lMiddle : rMiddle, b, s) - c.position;
            ReachIK(a, b, c, grip - palmOff, pole, e);
            TurnPalm(c, left ? lMiddle : rMiddle, left ? lThumb : rThumb, left, (grip - a.position).normalized, e);
        }
    }

    /// <summary>兩節骨頭的 IK（肩 → 手肘 → 手腕）：手伸到 target（搆不到就伸直指著它），手肘往 pole 那邊彎</summary>
    internal static void ReachIK(Transform upper, Transform lower, Transform end, Vector3 target, Vector3 pole, float w)
    {
        if (upper == null || lower == null || end == null || w <= 0.001f) return;
        float l1 = Vector3.Distance(upper.position, lower.position), l2 = Vector3.Distance(lower.position, end.position);
        if (l1 < 1e-4f || l2 < 1e-4f) return;
        Vector3 root = upper.position, to = target - root;
        if (to.sqrMagnitude < 1e-6f) return;
        float d = Mathf.Clamp(to.magnitude, Mathf.Abs(l1 - l2) + 0.01f, (l1 + l2) * 0.999f);
        Vector3 dir = to.normalized;
        Vector3 bend = Vector3.ProjectOnPlane(pole - root, dir);
        if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(lower.position - root, dir);
        bend.Normalize();
        float cos = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f);
        Vector3 elbow = root + dir * (l1 * cos) + bend * (l1 * Mathf.Sqrt(1f - cos * cos));
        Aim(upper, lower, elbow - root, w);
        Aim(lower, end, root + dir * d - lower.position, w);
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    /// <summary>上下台階的路線：水平等速走過去，高度分兩段（先踩上 / 下第一階到一半高，再踩上 / 下第二階）</summary>
    static Vector3 StepPath(Vector3 a, Vector3 b, float t)
    {
        t = Mathf.Clamp01(t);
        Vector3 p = Vector3.Lerp(a, b, t);
        float k = t < 0.45f ? 0.5f * Mathf.SmoothStep(0f, 1f, t / 0.45f) : 0.5f + 0.5f * Mathf.SmoothStep(0f, 1f, (t - 0.45f) / 0.55f);
        p.y = a.y + (b.y - a.y) * k;
        return p;
    }

    void Face(Vector3 dir, float degPerSec)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 1e-5f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), degPerSec * Time.deltaTime);
    }

    // ---------------- 姿勢 ----------------

    void FindBones()
    {
        bonesFound = true;
        if (animator == null || !animator.isHuman) return;
        Transform B(HumanBodyBones b) => animator.GetBoneTransform(b);
        hips = B(HumanBodyBones.Hips);
        spine = B(HumanBodyBones.Chest) ?? B(HumanBodyBones.Spine);
        head = B(HumanBodyBones.Head);
        lUp = B(HumanBodyBones.LeftUpperLeg); lLow = B(HumanBodyBones.LeftLowerLeg); lFoot = B(HumanBodyBones.LeftFoot);
        rUp = B(HumanBodyBones.RightUpperLeg); rLow = B(HumanBodyBones.RightLowerLeg); rFoot = B(HumanBodyBones.RightFoot);
        lArm = B(HumanBodyBones.LeftUpperArm); lFore = B(HumanBodyBones.LeftLowerArm); lHand = B(HumanBodyBones.LeftHand);
        rArm = B(HumanBodyBones.RightUpperArm); rFore = B(HumanBodyBones.RightLowerArm); rHand = B(HumanBodyBones.RightHand);
        lMiddle = B(HumanBodyBones.LeftMiddleProximal); rMiddle = B(HumanBodyBones.RightMiddleProximal);
        lThumb = B(HumanBodyBones.LeftThumbProximal); rThumb = B(HumanBodyBones.RightThumbProximal);
    }

    void LateUpdate()
    {
        if (hidden || animator == null) return;
        if (!bonesFound) FindBones();
        if (hips == null) return;
        Vector3 up = Vector3.up, fwd = transform.forward, side = transform.right;
        float s = transform.lossyScale.y;
        float time = Time.time + seed;

        // 站著的時候偶爾轉頭看看四周
        if (!walking && !interrupted && head != null && stops[index].act == Act.Stand)
            head.rotation = Quaternion.AngleAxis(Mathf.Sin(time * 0.6f) * 30f * Mathf.SmoothStep(0f, 1f, Mathf.Abs(Mathf.Sin(time * 0.23f))), up) * head.rotation;

        if (sitW > 0.001f)
        {
            // 坐面高度是世界座標：站起來的那一段（sitW 慢慢變 0）這一站可能沒有坐面（劇情裡站起來、seatY = 0），
            // 用 0 的話屁股會被拉到 y = 0（整個人沉進地底下再冒出來），所以沿用最後一次真的坐的高度
            float seatY = Scripted && ScriptedSeatY > 0f ? ScriptedSeatY : stops[index].seatY;
            if (seatY > 0f) lastSeatY = seatY; else seatY = lastSeatY;
            if (seatY > 0f) PoseSit(seatY, sitW, up, fwd, side, s);
        }
        if (actW > 0.001f) PoseWork(stops[index].act, actW, time, up, fwd, side, s);
        if (crouchW > 0.001f) PoseCrouch(crouchW, time, up, fwd, side, s);
        if (readW > 0.001f) PoseRead(readW, time, up, fwd, side, s);
        PoseHop(hopW, time, up, fwd, side, s);
        if (fan != null && fanW > 0.001f) PoseFan(fanW, time, up, fwd, side, s);
        if (doorHandW > 0.001f) PoseDoorHands(doorHandW, up, fwd, side, s);
        if (injuredLeftArm) PoseInjuredArm(up, fwd, side, s);
        // 站著、走路時一隻腳踩到石基座上、身體中心還沒到（斜斜地沿著石基座邊走）：只把那隻腳抬到石頭上（膝蓋多彎一點），不插進石頭
        if (sitW < 0.05f && crouchW < 0.05f)
        {
            FootOverStone(lUp, lLow, lFoot, fwd, s);
            FootOverStone(rUp, rLow, rFoot, fwd, s);
        }
    }

    /// <summary>這隻腳的正下方有房子牆腳的石基座、腳踝比石頭頂 + 腳踝高度還低：用兩節 IK 把腳抬上去（腳掌角度不變）</summary>
    void FootOverStone(Transform upLeg, Transform low, Transform foot, Vector3 fwd, float s)
    {
        if (upLeg == null || low == null || foot == null) return;
        // 路線上的地面高度（扣掉整個人已經被抬高的量），在這隻腳的正下方找石頭
        Vector3 sole = new Vector3(foot.position.x, transform.position.y - stoneLift, foot.position.z);
        float top = StoneLift(sole);
        if (top <= 0f) return;
        float need = sole.y + top + AnkleHeight * s - foot.position.y;
        if (need <= 0.005f) return;
        Quaternion footRot = foot.rotation;
        ReachIK(upLeg, low, foot, foot.position + Vector3.up * need, low.position + fwd * 0.5f * s, 1f);
        foot.rotation = footRot;
    }

    /// <summary>
    /// 受傷的左手：整隻手臂無力地垂在身體旁邊（稍微離開身體、手肘微彎），走路、做事都不會擺；最後才擺，蓋掉所有動作。
    /// 跟著胸口的方向（身體前傾、扭腰時手跟著）。垂著跟模型原本的姿勢很接近，衣服不會被拉走。
    /// </summary>
    void PoseInjuredArm(Vector3 up, Vector3 fwd, Vector3 side, float s)
    {
        if (lArm == null || lFore == null || lHand == null) return;
        Vector3 bodyUp = spine != null ? spine.TransformDirection(Vector3.up) : up;
        if (Vector3.Dot(bodyUp, up) < 0.3f) bodyUp = up;
        Vector3 bodyFwd = Vector3.ProjectOnPlane(fwd, bodyUp).normalized;
        Vector3 bodySide = Vector3.Cross(bodyUp, bodyFwd); // 身體的右邊
        Aim(lArm, lFore, -bodyUp * 0.97f + bodyFwd * 0.06f - bodySide * 0.16f, 1f);
        Aim(lFore, lHand, -bodyUp * 0.93f + bodyFwd * 0.22f - bodySide * 0.06f, 1f);
    }

    /// <summary>手掌中心：手腕往中指根部 60%（沒有手指骨頭就沿前臂方向往前 5 cm）</summary>
    internal static Vector3 Palm(Transform hand, Transform middle, Transform fore, float s)
    {
        if (middle != null) return Vector3.Lerp(hand.position, middle.position, 0.6f);
        Vector3 d = fore != null ? (hand.position - fore.position).normalized : Vector3.zero;
        return hand.position + d * 0.05f * s;
    }

    /// <summary>
    /// 手掌轉向 want（繞手指的方向轉）：手掌法線 = 中指方向 × 拇指方向（左手反過來），只轉手腕不動手臂。
    /// </summary>
    internal static void TurnPalm(Transform hand, Transform middle, Transform thumb, bool left, Vector3 want, float w)
    {
        if (hand == null || middle == null || thumb == null || w <= 0.001f) return;
        Vector3 along = (middle.position - hand.position).normalized;
        Vector3 toThumb = thumb.position - hand.position;
        Vector3 normal = Vector3.Cross(along, toThumb).normalized * (left ? -1f : 1f);
        Vector3 a = Vector3.ProjectOnPlane(normal, along), b = Vector3.ProjectOnPlane(want, along);
        if (a.sqrMagnitude < 1e-6f || b.sqrMagnitude < 1e-6f) return;
        float angle = Vector3.SignedAngle(a, b, along) * w;
        hand.rotation = Quaternion.AngleAxis(angle, along) * hand.rotation;
    }

    /// <summary>拿扇子：右手前臂抬到胸前，扇子立在手上、扇面朝著自己，手腕慢慢左右搧</summary>
    void PoseFan(float w, float time, Vector3 up, Vector3 fwd, Vector3 side, float s)
    {
        float e = Mathf.SmoothStep(0f, 1f, w);
        Aim(rArm, rFore, -up * 0.85f + fwd * 0.3f + side * 0.2f, e);
        Aim(rFore, rHand, up * 0.55f + fwd * 0.6f - side * 0.25f, e);
        if (rHand == null || !fan.gameObject.activeSelf) return;
        float wave = Mathf.Sin(time * 2.4f) * 22f;
        Vector3 face = Quaternion.AngleAxis(wave, up) * (-fwd * 0.75f - side * 0.35f).normalized; // 扇面朝自己（往臉搧）
        Vector3 fanUp = (up + side * 0.25f + fwd * 0.1f).normalized;
        // 扇骨握在手掌裡：扇軸（扇子的原點）在手掌中心下面一點，扇子從虎口往上伸出去
        Vector3 grip = Palm(rHand, rMiddle, rFore, s);
        fan.SetPositionAndRotation(grip - fanUp * 0.03f * s, Quaternion.LookRotation(-face, fanUp));
    }

    /// <summary>看書：上臂垂在身側、前臂往前往內收到胸前，雙手捧著書；低頭看，大約每 7 秒右手翻一頁</summary>
    void PoseRead(float w, float time, Vector3 up, Vector3 fwd, Vector3 side, float s)
    {
        float e = Mathf.SmoothStep(0f, 1f, w);
        float page = Mathf.Repeat(time / 7f, 1f);
        float flip = page > 0.9f ? Mathf.Sin((page - 0.9f) / 0.1f * Mathf.PI) : 0f; // 翻頁：右手往左上掀一下
        if (spine != null) spine.rotation = Quaternion.AngleAxis(6f * e, side) * spine.rotation;
        // 兩手分開托著書的兩邊（書約 28 cm 寬，兩個手掌相距約 20 cm）
        Aim(lArm, lFore, -up * 0.9f + fwd * 0.32f - side * 0.16f, e);
        Aim(rArm, rFore, -up * 0.9f + fwd * 0.32f + side * 0.16f, e);
        Aim(lFore, lHand, fwd * 0.85f + up * 0.32f + side * 0.2f, e);
        Aim(rFore, rHand, fwd * 0.85f + up * (0.32f + 0.25f * flip) - side * (0.2f + 0.4f * flip), e);
        if (head != null) head.rotation = Quaternion.AngleAxis((24f + Mathf.Sin(time * 0.5f) * 3f) * e, side) * head.rotation;

        if (book == null || lHand == null || rHand == null || !book.gameObject.activeSelf) return;
        // 書放在兩隻手掌上：書的下面貼著兩個手掌中心，書頁朝著眼睛；兩隻手掌朝上托著書
        Vector3 lp = Palm(lHand, lMiddle, lFore, s), rp = Palm(rHand, rMiddle, rFore, s);
        Vector3 mid = (lp + rp) * 0.5f;
        Vector3 eye = head != null ? head.position + fwd * 0.08f * s : mid + up * 0.4f * s - fwd * 0.3f * s;
        Vector3 toEye = (eye - mid).normalized;
        TurnPalm(lHand, lMiddle, lThumb, true, toEye, e);
        TurnPalm(rHand, rMiddle, rThumb, false, toEye, e * (1f - flip));
        lp = Palm(lHand, lMiddle, lFore, s);
        if (flip < 0.01f) rp = Palm(rHand, rMiddle, rFore, s);
        mid = (lp + rp) * 0.5f;
        Vector3 top = Vector3.ProjectOnPlane(fwd, toEye);
        if (top.sqrMagnitude < 1e-4f) top = up;
        book.SetPositionAndRotation(mid + toEye * 0.03f, Quaternion.LookRotation(top.normalized, toEye));
    }

    // 腳的骨頭（腳踝）離腳底多高（× 縮放）：坐下時腳放回地上用。站著時量出來的不準（待機動畫會抬腳、站在台階邊），用固定值
    const float AnkleHeight = 0.08f;
    static readonly RaycastHit[] sitHits = new RaycastHit[8];

    void PoseSit(float seatY, float w, Vector3 up, Vector3 fwd, Vector3 side, float s)
    {
        // 屁股坐在坐面正中間（這一站的位置就是坐面中心），稍微往前一點點；以前只往下降，骨盆在身體前面的人會坐到椅子外面
        Vector3 seat = new Vector3(transform.position.x, seatY + 0.1f * s, transform.position.z) + fwd * 0.04f * s;
        hips.position = Vector3.Lerp(hips.position, seat, w);
        // 大腿往前平放。前面有矮桌（藥師磨藥的桌子，桌面比膝蓋還低）：平放的話膝蓋會撞進桌面，
        // 大腿就往下斜，讓大腿上緣在桌子邊緣那裡低於桌面底下、膝蓋收到桌面底下
        float drop = 0.05f;
        float thighLen = lUp != null && lLow != null ? Vector3.Distance(lUp.position, lLow.position) : 0.45f * s;
        var rayFrom = new Vector3(transform.position.x, seatY + 0.02f * s, transform.position.z);
        if (Physics.Raycast(rayFrom, fwd, out var th, thighLen * 1.3f, ~(1 << 2), QueryTriggerInteraction.Ignore) && !th.collider.transform.IsChildOf(transform))
        {
            float top = th.collider.bounds.max.y;
            if (top > seatY + 0.02f * s && top < seatY + 0.35f * s)
            {
                float hipY = seatY + 0.1f * s;
                float under = top - 0.07f * s;               // 桌面的厚度
                float need = (hipY + 0.075f * s - under) / Mathf.Max(0.05f, th.distance); // 大腿的半徑
                drop = Mathf.Clamp(need, 0.05f, 0.84f);       // 最多往下 40°
            }
        }
        Aim(lUp, lLow, fwd - side * 0.12f - up * drop, w);
        Aim(rUp, rLow, fwd + side * 0.12f - up * drop, w);
        // 小腿往下、腳平踩在地上（膝蓋正下方稍微往前）；搆不到地面（坐在棧橋邊）就自然垂著。
        // 比坐面還高的東西不是地面（桌面）：腳不會被放到桌子上
        float floorCeil = seatY - 0.05f * s;
        PlantFoot(lUp, lLow, lFoot, w, up, fwd, side, s, floorCeil);
        PlantFoot(rUp, rLow, rFoot, w, up, fwd, side, s, floorCeil);
        Aim(lArm, lFore, -up * 0.85f + fwd * 0.35f - side * 0.08f, w);
        Aim(rArm, rFore, -up * 0.85f + fwd * 0.35f + side * 0.08f, w);
        Aim(lFore, lHand, fwd - up * 0.35f, w);
        Aim(rFore, rHand, fwd - up * 0.35f, w);
    }

    /// <summary>蹲下：屁股降到膝蓋高度附近，膝蓋往前、小腿往後收，低頭看地上，右手往前下方伸</summary>
    /// <summary>
    /// 坐著時把腳放到地上：小腿長度固定，腳落在膝蓋前下方剛好踩到地面的地方。
    /// 椅子比腿高（小腿伸直還踩不到地）：大腿往下斜一點讓膝蓋降下來；地面遠到怎樣都踩不到（坐在棧橋邊）就自然垂著。
    /// </summary>
    void PlantFoot(Transform upLeg, Transform low, Transform foot, float w, Vector3 up, Vector3 fwd, Vector3 side, float s, float floorCeil = float.PositiveInfinity)
    {
        if (upLeg == null || low == null || foot == null) return;
        float shin = Vector3.Distance(low.position, foot.position);
        float thigh = Vector3.Distance(upLeg.position, low.position);
        Quaternion footRot = foot.rotation;
        float ground = GroundBelow(low.position, shin * 1.8f, floorCeil);
        float ankle = AnkleHeight * s;
        float dh = low.position.y - (ground + ankle);
        bool reachable = !float.IsNegativeInfinity(ground) && dh < shin + thigh * 0.5f;
        if (reachable && dh > shin * 0.97f)
        {
            // 膝蓋要降多少才踩得到：大腿繞左右軸往下轉
            float need = dh - shin * 0.97f;
            float angle = Mathf.Asin(Mathf.Clamp(need / Mathf.Max(0.05f, thigh), 0f, 0.6f)) * Mathf.Rad2Deg;
            upLeg.rotation = Quaternion.AngleAxis(angle * w, side) * upLeg.rotation;
            ground = GroundBelow(low.position, shin * 1.8f, floorCeil);
            if (float.IsNegativeInfinity(ground)) reachable = false;
            else dh = low.position.y - (ground + ankle);
        }
        Vector3 dir;
        if (!reachable) dir = -up + fwd * 0.12f; // 搆不到：垂著
        else
        {
            float dh2 = Mathf.Clamp(dh, 0.05f * s, shin);
            float forward = Mathf.Sqrt(Mathf.Max(0f, shin * shin - dh2 * dh2));
            dir = -up * dh2 + fwd * forward;
        }
        Aim(low, foot, dir, w);
        foot.rotation = Quaternion.Slerp(foot.rotation, footRot, 0.5f); // 腳掌大致維持原本的角度
    }

    /// <summary>
    /// 走路 / 上下門口台階經過房子牆腳的石基座（HouseStoneColliders）：腳抬到石頭上，不穿進石頭裡（慢慢抬、慢慢放下）。
    /// 往前（dir）多看 0.2 m：腳尖碰到石頭之前就開始抬。
    /// </summary>
    Vector3 OverStone(Vector3 p, Vector3 dir)
    {
        Vector3 ahead = Flat(dir).normalized * 0.2f;
        stoneLift = Mathf.SmoothDamp(stoneLift, Mathf.Max(StoneLift(p), StoneLift(p + ahead)), ref stoneLiftVel, 0.06f);
        return p + Vector3.up * stoneLift;
    }

    /// <summary>
    /// 走路這一段的起點和終點高度差超過 12 cm：腳底高度照路線底下真的地面（地板、台階、石基座的頂；只看起點和終點高度之間的），
    /// 往前多看 0.25 m（先抬腳），平滑地跟上。高度差小的一段照直線（不會爬上路邊的長椅、桌子）
    /// </summary>
    float StepSurface(Vector3 p, Vector3 dir)
    {
        float s = transform.lossyScale.y;
        float lo = Mathf.Min(from.y, to.y), hi = Mathf.Max(from.y, to.y);
        if (hi - lo < 0.12f * s) return p.y;
        Vector3 ahead = Flat(dir).normalized * 0.25f * s;
        float a = SurfaceBetween(p, lo, hi), b = SurfaceBetween(p + ahead, lo, hi);
        float target = float.IsNegativeInfinity(a) && float.IsNegativeInfinity(b) ? p.y : Mathf.Max(a, b);
        stepY = Mathf.SmoothDamp(stepY, target, ref stepYVel, 0.07f);
        return stepY;
    }

    float SurfaceBetween(Vector3 p, float lo, float hi)
    {
        float best = float.NegativeInfinity;
        int n = Physics.RaycastNonAlloc(new Vector3(p.x, hi + 0.3f, p.z), Vector3.down, sitHits, hi - lo + 0.5f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = sitHits[i].collider;
            float y = sitHits[i].point.y;
            if (y > hi + 0.05f || y < lo - 0.1f || c.transform.IsChildOf(transform) || c is CharacterController) continue;
            if (c.GetComponentInParent<NpcRoutine>() != null || c.GetComponentInParent<PlayerHealth>() != null) continue;
            best = Mathf.Max(best, y);
        }
        return best;
    }

    /// <summary>p（腳底）正下方 / 稍微上面有沒有房子牆腳的石基座（StoneSlab_01）：有的話要抬多高才踩在石頭上（其他東西不管）</summary>
    static float StoneLift(Vector3 p)
    {
        // 從 0.6 m 高往下找：石基座擺在房子的地基高度，房子前面的街道比較低（斜坡）時石頭頂會比路高出 0.35 m 以上
        int n = Physics.RaycastNonAlloc(p + Vector3.up * 0.6f, Vector3.down, sitHits, 0.65f, ~0, QueryTriggerInteraction.Ignore);
        float lift = 0f;
        for (int i = 0; i < n; i++)
            if (sitHits[i].collider.name.StartsWith("StoneSlab_01")) lift = Mathf.Max(lift, sitHits[i].point.y - p.y);
        return lift;
    }

    float GroundBelow(Vector3 from, float range, float maxY = float.PositiveInfinity)
    {
        float ground = float.NegativeInfinity;
        int n = Physics.RaycastNonAlloc(from, Vector3.down, sitHits, range, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (!sitHits[i].collider.transform.IsChildOf(transform) && sitHits[i].point.y <= maxY) ground = Mathf.Max(ground, sitHits[i].point.y);
        return ground;
    }

    void PoseCrouch(float w, float time, Vector3 up, Vector3 fwd, Vector3 side, float s)
    {
        float rest = hips.position.y - transform.position.y;
        hips.position -= up * rest * 0.5f * w;
        Aim(lUp, lLow, fwd * 0.9f - up * 0.25f - side * 0.25f, w);
        Aim(rUp, rLow, fwd * 0.9f - up * 0.25f + side * 0.25f, w);
        Aim(lLow, lFoot, -up - fwd * 0.55f, w);
        Aim(rLow, rFoot, -up - fwd * 0.55f, w);
        if (spine != null) spine.rotation = Quaternion.AngleAxis(32f * w, side) * spine.rotation;
        if (head != null) head.rotation = Quaternion.AngleAxis((22f + Mathf.Sin(time * 1.3f) * 6f) * w, side) * head.rotation;
        float poke = Mathf.Sin(time * 2.4f) * 0.12f;
        Aim(rArm, rFore, fwd * 0.6f - up * 0.75f + side * 0.15f, w);
        Aim(rFore, rHand, fwd * 0.7f - up * (0.6f + poke), w);
        Aim(lArm, lFore, -up * 0.8f + fwd * 0.4f - side * 0.2f, w);
        Aim(lFore, lHand, fwd - up * 0.3f, w);
    }

    /// <summary>蹦跳：整個人往上彈（模型往上移），跳到空中時膝蓋往上收</summary>
    void PoseHop(float w, float time, Vector3 up, Vector3 fwd, Vector3 side, float s)
    {
        var model = animator.transform;
        if (!modelRestSet) { modelRest = model.localPosition; modelRestSet = true; }
        if (w <= 0.001f) { model.localPosition = modelRest; return; }
        float h = Mathf.Abs(Mathf.Sin(time * 4.2f));
        model.localPosition = modelRest;
        model.position += up * h * 0.32f * s * w;
        float tuck = h * w;
        Aim(lUp, lLow, fwd * 0.6f - up * 0.8f - side * 0.1f, tuck);
        Aim(rUp, rLow, fwd * 0.6f - up * 0.8f + side * 0.1f, tuck);
        Aim(lLow, lFoot, -up - fwd * 0.3f, tuck);
        Aim(rLow, rFoot, -up - fwd * 0.3f, tuck);
        Aim(lArm, lFore, up * 0.6f - side * 0.6f + fwd * 0.2f, w * 0.8f);
        Aim(rArm, rFore, up * 0.6f + side * 0.6f + fwd * 0.2f, w * 0.8f);
    }

    float lastStrike = -1f;

    void PoseWork(Act act, float w, float time, Vector3 up, Vector3 fwd, Vector3 side, float s)
    {
        switch (act)
        {
            case Act.Hammer:
            {
                // 一下約 1.2 秒：慢慢舉高到頭後面 → 快速往前下敲 → 停一下
                float p = Mathf.Repeat(time * 0.83f, 1f);
                float k = p < 0.55f ? Mathf.SmoothStep(0f, 1f, p / 0.55f) : p < 0.68f ? 1f - Mathf.SmoothStep(0f, 1f, (p - 0.55f) / 0.13f) : 0f;
                if (spine != null) spine.rotation = Quaternion.AngleAxis(12f * w, side) * spine.rotation;
                Vector3 armUp = up * 0.85f + fwd * 0.2f + side * 0.25f, armDown = fwd * 0.75f - up * 0.45f + side * 0.1f;
                Vector3 foreUp = up * 0.3f - fwd * 0.6f, foreDown = fwd * 0.5f - up * 0.85f;
                Aim(rArm, rFore, Vector3.Slerp(armDown.normalized, armUp.normalized, k), w);
                Aim(rFore, rHand, Vector3.Slerp(foreDown.normalized, foreUp.normalized, k), w);
                // 左手扶著鐵砧上的東西
                Aim(lArm, lFore, fwd * 0.6f - up * 0.7f - side * 0.2f, w);
                Aim(lFore, lHand, fwd - up * 0.2f, w);
                // 敲下去的瞬間：叮一聲、冒火花
                if (w > 0.9f && p >= 0.68f && p < 0.72f && time - lastStrike > 0.5f)
                {
                    lastStrike = time;
                    Vector3 at = transform.position + fwd * 0.75f * s + up * 0.75f;
                    GameAudio.Play("SFX/RPG/metalPot1", at, 0.55f, Random.Range(1.3f, 1.5f), 0.05f, 1f, 25f);
                    CombatVFX.Impact(at, new Color(1f, 0.7f, 0.3f));
                }
                break;
            }
            case Act.Tend:
            {
                // 彎腰顧爐火：右手往前下方慢慢撥動
                if (spine != null) spine.rotation = Quaternion.AngleAxis(18f * w, side) * spine.rotation;
                float o = Mathf.Sin(time * 2f) * 0.18f;
                Aim(rArm, rFore, fwd * 0.7f - up * 0.6f + side * 0.2f + up * o, w);
                Aim(rFore, rHand, fwd - up * 0.2f + up * o, w);
                break;
            }
            case Act.Grind:
            {
                // 磨藥：身體往前傾、低頭看藥缽；左手扶著藥缽，右手拿藥杵在缽裡畫圈
                if (spine != null) spine.rotation = Quaternion.AngleAxis(16f * w, side) * spine.rotation;
                if (head != null) head.rotation = Quaternion.AngleAxis(22f * w, side) * head.rotation;
                float a = time * 3.4f;
                Vector3 circle = (side * Mathf.Cos(a) + fwd * Mathf.Sin(a)) * 0.1f;
                Aim(lArm, lFore, -up * 0.75f + fwd * 0.5f - side * 0.08f, w);
                Aim(lFore, lHand, fwd * 0.75f - up * 0.35f + side * 0.4f, w);
                Aim(rArm, rFore, -up * 0.7f + fwd * 0.55f + side * 0.1f + circle * 0.6f, w);
                Aim(rFore, rHand, fwd * 0.7f - up * 0.55f - side * 0.3f + circle, w);
                if (tool != null && rHand != null && tool.gameObject.activeSelf)
                    tool.SetPositionAndRotation(rHand.position + fwd * 0.03f * s, Quaternion.FromToRotation(Vector3.up, (-up + fwd * 0.15f).normalized));
                break;
            }
            case Act.Hoe:
            {
                // 一下約 1.6 秒：慢慢把鍬舉過頭（k → 1）→ 很快往前下方鋤下去 → 停一下、往回拉
                float p = Mathf.Repeat(time * 0.62f, 1f);
                float k = p < 0.5f ? Mathf.SmoothStep(0f, 1f, p / 0.5f) : p < 0.6f ? 1f - Mathf.SmoothStep(0f, 1f, (p - 0.5f) / 0.1f) : 0f;
                float pull = p >= 0.6f ? Mathf.Sin((p - 0.6f) / 0.4f * Mathf.PI) * 0.25f : 0f;   // 鋤下去之後往回拉一點
                if (spine != null) spine.rotation = Quaternion.AngleAxis((24f - 16f * k) * w, side) * spine.rotation;
                Vector3 armUp = up * 0.85f + fwd * 0.4f, armDown = fwd * 0.85f - up * 0.5f - fwd * pull;
                Vector3 foreUp = up * 0.95f + fwd * 0.05f, foreDown = fwd * 0.6f - up * 0.75f;
                Vector3 a = Vector3.Slerp(armDown.normalized, armUp.normalized, k), f = Vector3.Slerp(foreDown.normalized, foreUp.normalized, k);
                // 兩隻手一前一後握在鍬柄上
                Aim(rArm, rFore, a + side * 0.1f, w);
                Aim(rFore, rHand, f, w);
                Aim(lArm, lFore, a - side * 0.18f + fwd * 0.1f, w);
                Aim(lFore, lHand, f - side * 0.05f + fwd * 0.15f, w);
                if (tool != null && rHand != null && tool.gameObject.activeSelf)
                {
                    // 鍬柄從手往前下方伸到地上（舉起來時往上、往後），鍬刃朝人這一邊、插進土裡
                    Vector3 handle = Vector3.Slerp((fwd * 0.78f - up * 0.62f).normalized, (up * 0.86f - fwd * 0.5f).normalized, k);
                    Vector3 grip = lHand != null ? Vector3.Lerp(rHand.position, lHand.position, 0.35f) : rHand.position;
                    tool.SetPositionAndRotation(grip, Quaternion.LookRotation(Vector3.Cross(side, handle), handle));
                }
                // 鋤進土裡的瞬間：悶悶的一聲、土噴起來
                if (w > 0.9f && p >= 0.6f && p < 0.64f && time - lastStrike > 0.5f)
                {
                    lastStrike = time;
                    Vector3 at = transform.position + fwd * 1.05f * s + up * 0.05f;
                    GameAudio.Play("SFX/RPG/chop", at, 0.3f, Random.Range(0.55f, 0.7f), 0.05f, 1f, 18f);
                    CombatVFX.Puff(at, up * 0.8f - fwd * 0.3f, new Color(0.42f, 0.32f, 0.22f, 0.8f));
                }
                break;
            }
            case Act.Plant:
            {
                // 插秧：上身往前彎，右手往下把秧苗插進泥裡（一下約 1.1 秒，左右換位置），左手在身前拿著一把秧苗
                if (spine != null) spine.rotation = Quaternion.AngleAxis(52f * w, side) * spine.rotation;
                if (head != null) head.rotation = Quaternion.AngleAxis(-12f * w, side) * head.rotation;   // 頭稍微抬起來看前面
                float p = Mathf.Repeat(time * 0.9f, 1f);
                float dip = p < 0.35f ? Mathf.SmoothStep(0f, 1f, p / 0.35f) : p < 0.55f ? 1f - Mathf.SmoothStep(0f, 1f, (p - 0.35f) / 0.2f) : 0f;
                float sway = Mathf.Sin(time * 0.45f * Mathf.PI) * 0.22f;
                Aim(rArm, rFore, -up * 0.9f + fwd * 0.3f + side * (0.12f + sway), w);
                Aim(rFore, rHand, -up * (0.6f + 0.6f * dip) + fwd * 0.35f + side * sway * 0.5f, w);
                Aim(lArm, lFore, -up * 0.8f + fwd * 0.35f - side * 0.2f, w);
                Aim(lFore, lHand, fwd * 0.55f - up * 0.45f + side * 0.35f, w);
                if (w > 0.9f && p >= 0.33f && p < 0.37f && time - lastStrike > 0.5f && rHand != null)
                {
                    lastStrike = time;
                    Vector3 at = new Vector3(rHand.position.x, transform.position.y + 0.08f, rHand.position.z);
                    CombatVFX.Puff(at, up, new Color(0.55f, 0.6f, 0.55f, 0.5f));
                }
                break;
            }
            case Act.Wipe:
            {
                // 彎腰擦長椅：右手在前下方左右來回
                if (spine != null) spine.rotation = Quaternion.AngleAxis(28f * w, side) * spine.rotation;
                float o = Mathf.Sin(time * 3.2f) * 0.6f;
                Aim(rArm, rFore, fwd * 0.7f - up * 0.7f + side * 0.15f, w);
                Aim(rFore, rHand, fwd * 0.6f - up * 0.5f + side * o, w);
                Aim(lArm, lFore, fwd * 0.4f - up * 0.8f - side * 0.2f, w);
                break;
            }
        }
    }

    static void Aim(Transform bone, Transform child, Vector3 dir, float w)
    {
        if (bone == null || child == null || w <= 0.001f || dir.sqrMagnitude < 1e-6f) return;
        Vector3 cur = child.position - bone.position;
        if (cur.sqrMagnitude < 1e-6f) return;
        bone.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(cur, dir.normalized), w) * bone.rotation;
    }

    void OnDrawGizmosSelected()
    {
        if (stops == null) return;
        Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.8f);
        for (int i = 0; i < stops.Length; i++)
        {
            Gizmos.DrawWireSphere(stops[i].position, 0.25f);
            Gizmos.DrawLine(stops[i].position, stops[(i + 1) % stops.Length].position);
        }
    }
}
