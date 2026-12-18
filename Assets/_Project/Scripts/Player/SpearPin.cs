using System.Collections;
using UnityEngine;

/// <summary>
/// 長槍的一般招式「釘槍亂拳」：攻擊 → 格擋 → 攻擊（SpearArts.Update 判定；有冷卻，不用技能條）。
///   1. 釘住：跳到敵人頭上，雙手把槍往下一插、放手，槍貫穿敵人釘在地上（敵人被定住：借虛空連斬的 HoldVictim）
///   2. 亂拳：落到敵人面前，左右拳越打越快（pinPunches 拳），最後一拳最重；開始揍的時候鏡頭拉近（ThirdPersonCamera.distance）
///   3. 貫心：跳起來抓住槍把它拔出來、收回手上，往後一收，對準敵人的中心全力一刺（紅色爆開、貫穿到後面）
///   4. 往後跳開 backstep 公尺拉開距離，鏡頭同時拉回原本的遠近
/// 整段無敵；釘下去、最後一刺打中算普攻（累積技能條），亂拳不累積（不然一招就集滿）。
/// </summary>
public sealed partial class SpearArts
{
    [Header("釘槍亂拳（攻擊 → 格擋 → 攻擊）")]
    [Tooltip("槍釘下去：baseDamage × 這個")]
    public float pinMultiplier = 2.07f;   // 整招合計約 500（沒升級、含 WeaponSkillBalance.SpearSkill）
    [Tooltip("每一拳：baseDamage × 這個（最後一拳 4 倍）")]
    public float punchMultiplier = .276f;
    public int pinPunches = 6;
    [Tooltip("最後一刺：baseDamage × 這個")]
    public float finishMultiplier = 4.84f;
    [Tooltip("揍的時候鏡頭拉到多近（公尺；原本比這個近就不動）")]
    public float pinZoomDistance = 3.4f;
    [Tooltip("最後一刺之後往後跳多遠")]
    public float backstep = 5f;

    // 釘住時雙手握的地方（離槍尖多遠）
    const float PinRight = 1.75f, PinLeft = 1.3f;

    IEnumerator Pin(Transform enemy, IDamageable damageable)
    {
        Begin(Move.Pin);
        try
        {
            Vector3 dir = Vector3.ProjectOnPlane(enemy.position - transform.position, Vector3.up);
            if (dir.sqrMagnitude < .01f) dir = transform.forward;
            dir.Normalize();
            float radius = Radius(enemy, out float top);
            float ground = GroundY(transform.position, out float gy) ? gy : transform.position.y - groundOffset;
            float feet = LandingGround(enemy.position, enemy, ground);
            float height = Mathf.Clamp(top - feet, .6f, 4f);
            top = feet + height;
            Hold(null, enemy, damageable, 0f);     // 定住：招式自己放開（最後一刺）
            Vector3 home = enemy.position;
            Vector3 center = AimPoint(enemy, feet, height);
            Vector3 feetPoint = new Vector3(enemy.position.x, feet, enemy.position.z);
            Transform tip = Tip;

            // 槍釘下去的線：從頭上斜斜往下、往敵人後面一點，槍尖插進地面 0.35 m
            Vector3 pinDir = (Vector3.down + dir * .22f).normalized;
            Vector3 pinTip = feetPoint + dir * .12f - Vector3.up * .35f;
            // 高的敵人：槍插不到地上，槍尾露出頭頂 0.45 m 就好（不然整支槍埋在身體裡）
            pinTip.y = Mathf.Max(pinTip.y, top + .45f + PlayerLoadout.SpearLength * pinDir.y);
            float above = (top + .25f - pinTip.y) / -pinDir.y;          // 槍尖在頭頂上 0.25 m 時離最後的位置多遠
            Vector3 tipStart = pinTip - pinDir * above;
            Vector3 hover = RootForGrip(tipStart - pinDir * (.5f * (PinRight + PinLeft)), dir);

            // ── 1. 跳到敵人頭上：雙手把槍舉起來、槍尖朝下 ──
            Play("Jump", .05f);
            GameAudio.Play("SFX/Gen/jump_whoosh_2", transform.position, 1f, .9f, .05f, 1f, 25f);
            CombatVFX.Ring(transform.position - Vector3.up * groundOffset + Vector3.up * .05f, Red, 1.4f);
            Vector3 from = transform.position;
            const float rise = .28f;
            for (float t = 0f; t < rise; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / rise);
                Vector3 p = Vector3.Lerp(from, hover, Mathf.SmoothStep(0f, 1f, u));
                p.y = Mathf.Lerp(from.y, hover.y, Mathf.Sin(u * Mathf.PI * .5f));
                transform.position = p;
                FaceDir(dir);
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u * 1.3f));
                Loose(k, tipStart, pinDir, 1f, PinRight, 1f, PinLeft);
                if (pose != null) { pose.arch = .7f * k; pose.strike = 0f; }
                if (tip != null && Time.frameCount % 2 == 0) CombatVFX.Puff(tip.position, Random.onUnitSphere, new Color(1f, .3f, .2f, .7f), true);
                if (tip != null && Time.frameCount % 5 == 0) ElectricFx.Play(ElectricFx.Branch, tip.position, 1.2f, Red, 40f, tip, Vector3.down);
                PadRumble.Pulse(.2f + .4f * u, .1f + .3f * u, .06f);
                yield return null;
            }

            // ── 2. 往下插、放手：槍自己貫穿下去釘在地上 ──
            Play("Fall", .04f);
            GameAudio.Play("SFX/Gen/swing_whoosh_2", transform.position, 1f, .8f, .05f, 1f, 25f);
            if (tip != null) tipTrail = CombatVFX.Trail(tip, RedHot, .2f);
            Vector3 stabFrom = transform.position;
            const float drive = .8f, stab = .07f, fly = .06f;
            for (float t = 0f; t < stab; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / stab);
                float s = drive * u * u;
                transform.position = stabFrom + pinDir * s;
                Loose(1f, tipStart + pinDir * s, pinDir, 1f, PinRight, 1f, PinLeft);
                if (pose != null) { pose.strike = u; pose.arch = .7f * (1f - u); }
                yield return null;
            }
            Vector3 flyFrom = tipStart + pinDir * drive;
            for (float t = 0f; t < fly; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / fly);
                Loose(1f, Vector3.Lerp(flyFrom, pinTip, u), pinDir);
                yield return null;
            }
            Loose(1f, pinTip, pinDir);
            CombatVFX.EndTrail(tipTrail); tipTrail = null;
            PinHit(enemy, damageable, Damage(pinMultiplier), center, true, true);
            CombatVFX.Impact(center, RedDeep);
            CombatVFX.Slash(center + Vector3.up * .6f, pinDir, RedHot);
            SlamBurst(feetPoint);
            CombatHitStop.Request(.06f, .05f);

            // ── 3. 落到敵人面前 ──
            Vector3 stand = feetPoint - dir * (radius + .5f);
            if (GroundY(stand, out float gs)) stand.y = gs + groundOffset; else stand.y = feet + groundOffset;
            stand = ClearBack(stand, -dir);   // 百足這種大型敵人：身體比 radius 大，站的地方往後退到碰不到
            Vector3 dropFrom = transform.position;
            const float drop = .18f;
            for (float t = 0f; t < drop; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / drop);
                transform.position = Vector3.Lerp(dropFrom, stand, Mathf.SmoothStep(0f, 1f, u)) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * .35f);
                FaceDir(dir);
                Loose(1f, pinTip, pinDir);
                if (pose != null) { pose.strike = 1f - u; pose.arch = 0f; }
                PlayerLoadout.Fists = new PlayerLoadout.FistPose { rightW = u, leftW = u, curl = u, right = Guard(true), left = Guard(false) };
                Zoom(Mathf.SmoothStep(0f, 1f, u));   // 開始揍：鏡頭拉近
                yield return null;
            }
            transform.position = stand;
            Play("Idle", .05f);
            GameAudio.Play("SFX/Gen/jump_land_2", transform.position, .8f, 1f, .05f, 1f, 20f);

            // ── 4. 亂拳：左右交替，越打越快 ──
            Zoom(1f);
            int n = Mathf.Max(4, pinPunches);
            float recoil = 0f;
            for (int i = 0; i < n; i++)
            {
                bool rightHand = i % 2 == 0;
                bool last = i == n - 1;
                float dur = last ? .17f : Mathf.Lerp(.11f, .058f, i / (float)(n - 1));
                Vector3 side = transform.right * Random.Range(-.12f, .12f);
                Vector3 hitAt = center + Vector3.up * Random.Range(-.1f, .32f) + side - dir * (radius * .8f);
                if (last) hitAt = center + Vector3.up * .18f - dir * (radius * .8f);
                bool hit = false;
                for (float t = 0f; t < dur; t += Time.deltaTime)
                {
                    float u = Mathf.Clamp01(t / dur);
                    // 前 40% 打出去、後面收回來
                    float ext = u < .4f ? 1f - (1f - u / .4f) * (1f - u / .4f) : 1f - Mathf.SmoothStep(0f, 1f, (u - .4f) / .6f);
                    Vector3 g = Guard(rightHand);
                    Vector3 fist = Vector3.Lerp(g, hitAt - dir * .06f, ext);
                    float twist = (rightHand ? -22f : 22f) * ext * (last ? 1.4f : 1f);
                    PlayerLoadout.Fists = new PlayerLoadout.FistPose
                    {
                        rightW = 1f, leftW = 1f, curl = 1f, twist = twist, lean = 8f * ext,
                        right = rightHand ? fist : Guard(true), left = rightHand ? Guard(false) : fist,
                    };
                    if (!hit && u >= .4f)
                    {
                        hit = true;
                        recoil = last ? 1.8f : 1f;
                        Punch(damageable, enemy, hitAt, dir, last, i, Damage(last ? punchMultiplier * 4f : punchMultiplier));
                    }
                    recoil = Mathf.MoveTowards(recoil, 0f, Time.deltaTime * 9f);
                    if (enemy != null) enemy.position = home + dir * (.07f * recoil);
                    // 腳下往前踩一點點（打出去時重心往前）
                    if (model != null) model.localPosition = modelPos + transform.forward * (.06f * ext) + Vector3.down * .06f;
                    Loose(1f, pinTip, pinDir);
                    PadRumble.Pulse(.3f, .2f, .05f);
                    yield return null;
                }
            }
            if (enemy != null) enemy.position = home;

            // ── 5. 跳起來抓住槍、拔出來收回手上（往後一收） ──
            Play("Jump", .05f);
            GameAudio.Play("SFX/RPG/drawKnife3", transform.position, 1f, .8f, .05f, 1f, 25f);
            float gripDist = (pinTip.y - (top + .12f)) / pinDir.y;          // 握在頭頂上方 0.12 m 的槍桿
            gripDist = Mathf.Clamp(gripDist, 1.6f, PlayerLoadout.SpearLength - .3f);
            Vector3 grabMid = pinTip - pinDir * gripDist;
            Vector3 grabRoot = grabMid - Vector3.up * (shoulderLift - .2f) - dir * .25f;
            Vector3 flatTo = feetPoint - dir * (radius + .25f);
            grabRoot.x = flatTo.x; grabRoot.z = flatTo.z;
            grabRoot = ClearBack(grabRoot, -dir, 3f);
            Vector3 back = stand - dir * .35f;
            if (GroundY(back, out float gb)) back.y = gb + groundOffset;
            back = ClearBack(back, -dir);
            Vector3 aimDir = (center - (back + Vector3.up * shoulderLift)).normalized;
            aimDir = (aimDir + dir * 2f).normalized;   // 幾乎是平的，稍微往敵人中心
            const float reach = .12f, rip = .23f;
            Vector3 jumpFrom = transform.position;
            for (float t = 0f; t < reach; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / reach);
                transform.position = Vector3.Lerp(jumpFrom, grabRoot, Mathf.SmoothStep(0f, 1f, u));
                FaceDir(dir);
                float g = Mathf.SmoothStep(0f, 1f, u);
                float d = Vector3.Distance(pinTip, grabMid);
                Loose(1f, pinTip, pinDir, g, d + .22f, g, d - .22f);
                PlayerLoadout.Fists = new PlayerLoadout.FistPose { rightW = 1f - g, leftW = 1f - g, curl = 1f - g, right = Guard(true), left = Guard(false) };
                if (model != null) model.localPosition = modelPos;
                yield return null;
            }
            PlayerLoadout.Fists = default;
            bool sprayed = false;
            Vector3 ripFrom = transform.position;
            for (float t = 0f; t < rip; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / rip);
                transform.position = Vector3.Lerp(ripFrom, back, Mathf.SmoothStep(0f, 1f, u)) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * .3f);
                FaceDir(dir);
                // 槍先順著插的方向往上拔，後半段轉回手上、往後收好（雙手持槍的架式）
                float up = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / .55f)) * (above + .5f);
                float blend = 1f - Mathf.SmoothStep(0f, 1f, (u - .4f) / .6f);
                float d = Vector3.Distance(pinTip, grabMid);
                Loose(blend, pinTip - pinDir * up, pinDir, 1f, d + .22f, 1f, d - .22f);
                Art(1f, Mathf.SmoothStep(0f, 1f, u), 0f, 0f, aimDir);
                if (!sprayed && up > above * .6f)
                {
                    sprayed = true;
                    Vector3 exit = new Vector3(feetPoint.x, top, feetPoint.z);
                    CombatVFX.Impact(exit, RedDeep);
                    for (int i = 0; i < 6; i++) CombatVFX.Puff(exit, (Vector3.up + Random.insideUnitSphere * .7f).normalized, new Color(.85f, .1f, .08f, .75f), true);
                    GameAudio.Play("SFX/RPG/knifeSlice2", exit, 1f, .8f, .05f, 1f, 30f);
                }
                yield return null;
            }
            PlayerLoadout.Loose = default;
            transform.position = back;
            Play("Idle", .05f);

            // ── 6. 蓄勢：蹲低、槍往後收，槍尖聚紅光 ──
            const float windup = .17f;
            for (float t = 0f; t < windup; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / windup);
                FaceDir(dir);
                Art(1f, 1f, 0f, 0f, aimDir);
                if (model != null) model.localPosition = modelPos + Vector3.down * (.16f * Mathf.SmoothStep(0f, 1f, u));
                if (tip != null)
                {
                    var o = Random.onUnitSphere * .7f;
                    CombatVFX.Puff(tip.position + o, -o, new Color(1f, .25f, .15f, .8f), true);
                    if (Time.frameCount % 3 == 0) ElectricFx.Play(ElectricFx.Branch, tip.position, 1.2f, Red, 44f, tip, aimDir);
                }
                PadRumble.Pulse(.3f + .5f * u, .2f + .4f * u, .06f);
                yield return null;
            }

            // ── 7. 貫心：往前一步全力刺進中心 ──
            GameAudio.Play("SFX/Gen/swing_whoosh_3", transform.position, 1f, .85f, .05f, 1f, 25f);
            if (tip != null) tipTrail = CombatVFX.Trail(tip, RedHot, .22f);
            Vector3 lungeFrom = transform.position;
            Vector3 lungeTo = feetPoint - dir * (radius + .25f);
            if (GroundY(lungeTo, out float gl)) lungeTo.y = gl + groundOffset; else lungeTo.y = lungeFrom.y;
            lungeTo = ClearBack(lungeTo, -dir);
            const float thrust = .09f;
            for (float t = 0f; t < thrust; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / thrust);
                transform.position = Vector3.Lerp(lungeFrom, lungeTo, 1f - (1f - u) * (1f - u));
                FaceDir(dir);
                Art(1f, 1f - u, Mathf.SmoothStep(0f, 1f, u * 1.5f), 0f, aimDir);
                if (model != null) model.localPosition = modelPos + Vector3.down * (.16f * (1f - u));
                Ghosts(.25f);
                yield return null;
            }
            Art(1f, 0f, 1f, 0f, aimDir);
            PinHit(enemy, damageable, Damage(finishMultiplier), center, true, true);
            FinishBurst(center, dir);
            CombatVFX.EndTrail(tipTrail); tipTrail = null;
            ReleaseHold();   // 放開：敵人照自己的反應（被打退 / 倒下）

            // ── 8. 刺著停一下 ──
            for (float t = 0f; t < .16f; t += Time.deltaTime) { Art(1f, 0f, 1f, 0f, aimDir); yield return null; }

            // ── 9. 往後跳開拉開距離，鏡頭拉回原本的遠近，槍收回架式 ──
            Play("Jump", .05f);
            GameAudio.Play("SFX/Gen/jump_whoosh_2", transform.position, .8f, 1.15f, .05f, 1f, 25f);
            CombatVFX.Puff(transform.position - Vector3.up * groundOffset + Vector3.up * .05f, -dir, RedDust);   // 蹬地往後跳
            GameAudio.Play("SFX/RPG/clothBelt2", transform.position, .8f, 1f, .05f, 1f, 20f);
            Vector3 hopFrom = transform.position;
            Vector3 hopTo = hopFrom - dir * backstep;
            {
                // 後面有牆：跳到牆前面就好
                float room = backstep;
                foreach (var h in Physics.SphereCastAll(hopFrom + Vector3.up * .3f, .35f, -dir, backstep, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (h.transform.IsChildOf(transform) || h.collider.GetComponentInParent<IDamageable>() != null || h.collider is CharacterController) continue;
                    if (h.distance > 0f) room = Mathf.Min(room, Mathf.Max(0f, h.distance - .1f));
                }
                hopTo = hopFrom - dir * room;
            }
            if (GroundY(hopTo, out float gh)) hopTo.y = gh + groundOffset; else hopTo.y = hopFrom.y;
            const float hop = .5f, settle = .16f;
            for (float t = 0f; t < hop; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / hop);
                transform.position = Vector3.Lerp(hopFrom, hopTo, 1f - (1f - u) * (1f - u)) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * .8f);
                FaceDir(dir);
                float k = 1f - Mathf.SmoothStep(0f, 1f, u);
                Art(1f, .5f * (1f - k), k, 0f, Vector3.Slerp(aimDir, (dir - Vector3.up * .05f).normalized, u));
                Zoom(k);
                if (pose != null) pose.strike = 0f;
                if (model != null) model.localPosition = modelPos;
                yield return null;
            }
            transform.position = hopTo;
            EndZoom();
            Play("Land", .05f);
            CombatVFX.Puff(hopTo - Vector3.up * groundOffset + Vector3.up * .05f, dir, RedDust);
            Vector3 ready = (dir - Vector3.up * .05f).normalized;
            for (float t = 0f; t < settle; t += Time.deltaTime)
            {
                float k = 1f - Mathf.SmoothStep(0f, 1f, t / settle);
                Art(k, .5f * k, 0f, 0f, ready);
                yield return null;
            }
        }
        finally { Cleanup(); }
    }

    /// <summary>一般招式打中：直接扣血（沒有強敵的技能傷害上限）；fillsGauge = 算普攻、累積技能條</summary>
    void PinHit(Transform enemy, IDamageable damageable, float amount, Vector3 point, bool heavy, bool fillsGauge)
    {
        if (TargetGone(enemy, damageable) || !CalligraphyWorldIsolation.Allows(enemy)) return;
        damageable.TakeDamage(amount, point);
        combat.ReportSkillHit(amount, damageable, point, heavy, countsAsSkill: !fillsGauge);
    }

    // ---------------- 鏡頭拉近 / 拉回 ----------------

    ThirdPersonCamera zoomCam;
    float zoomSaved;
    bool zoomed;

    /// <summary>k = 0 原本的遠近、1 = 拉到 pinZoomDistance</summary>
    void Zoom(float k)
    {
        if (!zoomed)
        {
            zoomCam = Camera.main != null ? Camera.main.GetComponent<ThirdPersonCamera>() : null;
            if (zoomCam == null) return;
            zoomSaved = zoomCam.distance;
            zoomed = true;
        }
        if (zoomCam == null) { zoomed = false; return; }
        zoomCam.distance = Mathf.Lerp(zoomSaved, Mathf.Min(zoomSaved, pinZoomDistance), Mathf.Clamp01(k));
    }

    /// <summary>鏡頭回到招式開始前的遠近（招式結束 / 中斷都會叫）</summary>
    void EndZoom()
    {
        if (zoomed && zoomCam != null) zoomCam.distance = zoomSaved;
        zoomed = false;
        zoomCam = null;
    }

    /// <summary>出拳之前手放的地方（拳頭在下巴前面、手肘收著）</summary>
    Vector3 Guard(bool right)
    {
        Vector3 s = right ? ShoulderR : ShoulderL;
        return s + transform.forward * .22f - Vector3.up * .1f + transform.right * (right ? -.08f : .08f);
    }

    void Punch(IDamageable damageable, Transform enemy, Vector3 point, Vector3 dir, bool last, int index, float amount)
    {
        PinHit(enemy, damageable, amount, point, last, false);
        CombatVFX.Impact(point, index % 3 == 0 ? RedHot : Red);
        if (index % 3 == 1) CombatVFX.Puff(point, (-dir + Random.insideUnitSphere * .4f).normalized, new Color(1f, .3f, .2f, .7f), true);
        if (index % 4 == 0 || last) ElectricFx.Play(ElectricFx.Branch, point, last ? 1.8f : 1f, Red, 40f, null, transform.right);
        GameAudio.Play(last ? "SFX/Gen/hit_heavy_2" : "SFX/Gen/hit_impact_" + (1 + index % 4), point, last ? 1f : .75f, last ? .9f : 1.1f + .02f * index, .06f, 1f, 30f);
        ThirdPersonCamera.ShakeMain(last ? .3f : .06f, last ? .2f : .06f);
        if (last)
        {
            CombatVFX.Slash(point, (dir + Vector3.up * .5f).normalized, RedHot);
            CombatHitStop.Request(.05f, .08f);
        }
    }

    /// <summary>貫心：中心炸開一團紅電、往後貫穿的一道紅光、地面震波</summary>
    void FinishBurst(Vector3 center, Vector3 dir)
    {
        CombatHitStop.Request(.1f, .04f);
        ElectricFx.Play(ElectricFx.Burst, center, 3.4f, RedHot, 30f);
        ElectricFx.Play(ElectricFx.Burst, center + dir * 1.2f, 2.4f, Red, 30f);
        for (int i = 0; i < 3; i++)
            ElectricFx.Play(ElectricFx.Streak, center + dir * (1.1f + i * 1.3f), 3.2f, Red, 36f, null, dir);
        ElectricFx.Play(ElectricFx.Bolt, center + Vector3.up * 1.2f, 3.8f, Red, 30f);
        CombatVFX.Impact(center, RedDeep);
        CombatVFX.Slash(center, dir, RedHot);
        CombatVFX.Slash(center + dir * .8f, dir, Red);
        Vector3 floor = center; floor.y -= Mathf.Min(1.05f, center.y - (transform.position.y - groundOffset));
        CombatVFX.Ring(floor + Vector3.up * .05f, Red, 3.6f);
        ShockwaveFx.Spawn(center, 3.4f, .4f, .4f);
        for (int i = 0; i < 10; i++)
            CombatVFX.Puff(center + dir * .4f, (dir + Random.insideUnitSphere * .8f).normalized, new Color(.9f, .12f, .08f, .8f), true);
        ThirdPersonCamera.ShakeMain(.6f, .4f);
        PadRumble.Pulse(1f, 1f, .35f);
        GameAudio.Play("SFX/Gen/hit_heavy_1", center, 1f, .7f, .05f, 1f, 40f);
        GameAudio.Play("SFX/RPG/knifeSlice", center, 1f, .6f, .05f, 1f, 40f);
    }
}
