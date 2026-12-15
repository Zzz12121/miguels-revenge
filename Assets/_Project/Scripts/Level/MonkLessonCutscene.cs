using System.Collections;
using System.Reflection;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// 跟僧侶修行（BossRematchScene 的「修行」選項）：畫面暗下來，把玩家帶進祠堂，演三段短短的修行，最後選一項能力：
///   1. 靜坐・調息：在祠堂正中盤腿坐下，雙手放在膝上，身前一縷香煙（身上的武器都收起來不見）
///   2. 對樁・練刀：到祠堂後面的習武場，空地上立一根木樁，對著它連砍幾刀（真的出刀，木樁咚咚響、木屑亂飛、微微晃）
///   3. 讀經・悟道：回到祠堂東側跪坐，雙手捧著一本書，一頁一頁翻（武器一樣不見）
///   4. 回到祠堂正中選一項能力（MonkLessonMenu：進階能力，有時混進另外兩種基礎能力）；選完就留在祠堂裡
/// 每一段之間黑一下換鏡頭（Cinemachine，蓋過玩家的鏡頭），上下黑邊，下面一條破紙寫著這一段的名字。
/// 坐、跪的姿勢是程式擺的（沒有動畫檔）：在所有擺姿勢的程式之後（DefaultExecutionOrder 32400，Dynamic Bone 之前）
/// 把髖部放低、腳和手用兩節 IK 拉到位置。祠堂的位置照 JapaneseVillageBuilder（中心 x = 0、z = ShrineZ = 143）。
/// </summary>
[DefaultExecutionOrder(32400)]
public sealed class MonkLessonCutscene : MonoBehaviour
{
    public static bool Running { get; private set; }

    static readonly Vector3 ShrineCenter = new Vector3(0f, 0f, 143f);
    const float Fade = 0.45f, Segment = 4.6f;
    static readonly MethodInfo BeginAttack = typeof(MeleeCombat).GetMethod("BeginAttack", BindingFlags.Instance | BindingFlags.NonPublic);

    enum Pose { None, Meditate, Kneel }

    System.Action<bool> onDone;
    PlayerHealth player;
    ThirdPersonController motor;
    CharacterController body;
    MeleeCombat melee;
    PlayerWeaponPresenter presenter;
    Animator anim;
    Transform hips, lThigh, lKnee, lFoot, rThigh, rKnee, rFoot, lArm, lFore, lHand, rArm, rFore, rHand, head, chest;
    float legLen = 0.8f, savedLunge;
    bool savedInput, locked;

    Pose pose;
    float poseW;
    Vector3 floorPoint, facing;
    Transform book, page;
    /// <summary>靜坐時整個姿勢往上抬的高度（腿長的比例）</summary>
    const float MeditateLift = 0.09f;
    // 打坐、讀經時藏起來的武器（大刀、弓、箭筒、盾……）
    readonly System.Collections.Generic.List<Renderer> hiddenWeapons = new System.Collections.Generic.List<Renderer>();

    CinemachineCamera vcam;
    float black, blackTarget, letterbox;
    string caption;

    /// <summary>播修行的過場。onDone(true) = 選了一項能力</summary>
    public static void Play(System.Action<bool> onDone)
    {
        if (Running) { onDone?.Invoke(false); return; }
        var go = new GameObject("MonkLessonCutscene");
        var c = go.AddComponent<MonkLessonCutscene>();
        c.onDone = onDone;
        c.StartCoroutine(c.Run());
    }

    IEnumerator Run()
    {
        Running = true;
        player = PlayerHealth.Find();
        if (player == null) { Finish(false); yield break; }
        Acquire();

        blackTarget = 1f;
        while (black < 0.999f) yield return null;
        letterbox = 1f;

        // 祠堂裡的三個位置（地板高度照守祠的師父站的地方往下找）
        var trial = FindAnyObjectByType<ShrineTrial>();
        float floorGuess = trial != null && trial.master != null ? trial.master.transform.position.y : player.FeetY;
        Vector3 f = Vector3.forward, r = Vector3.right;   // 祠堂的門朝南：面向北邊（祭壇）
        Vector3 meditate = Floor(ShrineCenter + f * 1.5f, floorGuess);
        Vector3 dummy = YardSpot();
        Vector3 reading = Floor(ShrineCenter + r * 6.5f + f * 0.5f, floorGuess);
        BeginCamera();

        // 1. 靜坐
        Place(meditate, f);
        presenter?.SheatheNow();
        HideWeapons(true);
        pose = Pose.Meditate;
        poseW = 1f;
        SetCamera(meditate + new Vector3(1.6f, 0.75f, 2.4f), meditate + Vector3.up * 0.5f);
        caption = "靜坐・調息";
        yield return Reveal();
        for (float t = 0f; t < Segment; t += Time.deltaTime)
        {
            if (Mathf.Repeat(t, 0.5f) < Time.deltaTime) CombatVFX.Puff(meditate + f * 0.7f + Vector3.up * 0.3f, Vector3.up, new Color(0.85f, 0.85f, 0.82f));
            yield return null;
        }
        yield return Hide();
        pose = Pose.None;
        HideWeapons(false);

        // 2. 對樁（祠堂後面的習武場）
        Place(dummy, f);
        var post = BuildPost(dummy + f * 1.75f, -f);
        SetCamera(dummy + new Vector3(-3.2f, 1.4f, 0.9f), dummy + f * 0.9f + Vector3.up * 0.9f);
        caption = "習武場・對樁練刀";
        if (melee != null) { savedLunge = melee.lungeForce; melee.lungeForce = 0f; melee.OnSwingActive += StrikePost; }
        if (locked) motor.UnlockActions();   // 出刀要能動作；移動照樣關著（inputEnabled = false）
        currentPost = post;
        yield return Reveal();
        float nextSwing = 0.3f;
        Vector3 toPost = post.position - player.transform.position;
        toPost.y = 0f;
        sparFace = toPost.sqrMagnitude > 0.01f ? toPost.normalized : f;
        var orbit = Orbit();
        float savedYaw = orbit != null ? orbit.yaw : 0f;
        for (float t = 0f; t < Segment; t += Time.deltaTime)
        {
            if (t >= nextSwing && melee != null && !melee.IsAttacking)
            {
                nextSwing = t + Random.Range(0.55f, 0.8f);
                FacePost();
                if (BeginAttack == null || !(bool)BeginAttack.Invoke(melee, null)) melee.BeginDashSlash(0.25f, sparFace, 0f);
            }
            // 玩家的刀照遊戲鏡頭的方向（ThirdPersonCamera.yaw）砍，過場鏡頭在側面：每一幀都把身體和遊戲鏡頭的方向轉回木樁
            FacePost();
            WobblePost(post);
            yield return null;
        }
        sparFace = Vector3.zero;
        if (orbit != null) orbit.yaw = savedYaw;
        yield return Hide();
        if (melee != null) { melee.CancelAttack(); melee.lungeForce = savedLunge; melee.OnSwingActive -= StrikePost; }
        if (locked) motor.LockActions();
        currentPost = null;
        Destroy(post.gameObject);

        // 3. 讀經
        Place(reading, f);
        presenter?.SheatheNow();
        HideWeapons(true);
        pose = Pose.Kneel;
        BuildBook();
        SetCamera(reading + new Vector3(-1.3f, 1.05f, 1.9f), reading + Vector3.up * 0.55f + f * 0.2f);
        caption = "讀經・悟道";
        GameAudio.Play("SFX/RPG/bookOpen", reading, 0.8f, 1f, 0.05f, 0.5f, 20f);
        yield return Reveal();
        float nextFlip = 1f;
        for (float t = 0f; t < Segment; t += Time.deltaTime)
        {
            if (t >= nextFlip) { nextFlip = t + 1.4f; flipStart = Time.time; GameAudio.Play("SFX/RPG/bookFlip" + Random.Range(1, 4), reading, 0.7f, 1f, 0.05f, 0.5f, 20f); }
            yield return null;
        }
        yield return Hide();
        pose = Pose.None;
        HideWeapons(false);
        if (book != null) Destroy(book.gameObject);

        // 4. 回到祠堂正中，選一項能力
        Place(meditate, f);
        EndCamera();
        letterbox = 0f;
        caption = null;
        GameAudio.Play("SFX/Magic/power_up", meditate, 0.7f, 1f, 0f, 0.4f, 20f);
        blackTarget = 0f;
        while (black > 0.4f) yield return null;
        var lesson = MonkLessonMenu.Open();
        bool chose = lesson != null;
        while (lesson != null) yield return null;   // 選完選單會把自己刪掉
        Finish(chose);
    }

    // ---------------------------------------------------------------- 流程

    IEnumerator Reveal()
    {
        blackTarget = 0f;
        while (black > 0.02f) yield return null;
    }

    IEnumerator Hide()
    {
        blackTarget = 1f;
        while (black < 0.999f) yield return null;
    }

    void Acquire()
    {
        motor = player.GetComponent<ThirdPersonController>();
        body = player.GetComponent<CharacterController>();
        melee = player.GetComponent<MeleeCombat>();
        presenter = player.GetComponentInChildren<PlayerWeaponPresenter>(true);
        anim = presenter != null ? presenter.GetComponentInChildren<Animator>(true) : null;
        if (anim == null) anim = player.GetComponentInChildren<Animator>(true);
        if (anim != null && anim.isHuman)
        {
            Transform B(HumanBodyBones b) => anim.GetBoneTransform(b);
            hips = B(HumanBodyBones.Hips);
            lThigh = B(HumanBodyBones.LeftUpperLeg); lKnee = B(HumanBodyBones.LeftLowerLeg); lFoot = B(HumanBodyBones.LeftFoot);
            rThigh = B(HumanBodyBones.RightUpperLeg); rKnee = B(HumanBodyBones.RightLowerLeg); rFoot = B(HumanBodyBones.RightFoot);
            lArm = B(HumanBodyBones.LeftUpperArm); lFore = B(HumanBodyBones.LeftLowerArm); lHand = B(HumanBodyBones.LeftHand);
            rArm = B(HumanBodyBones.RightUpperArm); rFore = B(HumanBodyBones.RightLowerArm); rHand = B(HumanBodyBones.RightHand);
            head = B(HumanBodyBones.Head);
            chest = B(HumanBodyBones.UpperChest) ?? B(HumanBodyBones.Chest);
            if (lThigh != null && lKnee != null && lFoot != null)
                legLen = Vector3.Distance(lThigh.position, lKnee.position) + Vector3.Distance(lKnee.position, lFoot.position);
        }
        if (motor != null)
        {
            savedInput = motor.inputEnabled;
            motor.LockActions();
            locked = true;
            motor.inputEnabled = false;
            motor.StopHorizontalMotion();
        }
        player.SetSkillInvulnerability(this, true);
        VitalsHud.Hidden = true;
        InteractPrompt.Block(this);
    }

    /// <summary>
    /// 習武場上對樁的位置：祠堂背牆後面的院子（z 150 ~ 186，照 JapaneseVillageBuilder），挑一個離木頭人都有距離的空地，
    /// 地面從高處往下找
    /// </summary>
    Vector3 YardSpot()
    {
        var dummies = FindObjectsByType<TrainingDummy>(FindObjectsSortMode.None);
        Vector2[] spots = { new Vector2(0f, 156f), new Vector2(-8f, 160f), new Vector2(8f, 160f), new Vector2(-14f, 170f), new Vector2(0f, 175f) };
        foreach (var s in spots)
        {
            bool clear = true;
            foreach (var d in dummies)
            {
                Vector3 dp = d.transform.position;
                if (new Vector2(dp.x - s.x, dp.z - s.y).sqrMagnitude < 4f * 4f) { clear = false; break; }
            }
            if (clear) return YardGround(s);
        }
        return YardGround(spots[0]);
    }

    static Vector3 YardGround(Vector2 xz)
    {
        Vector3 from = new Vector3(xz.x, 140f, xz.y);
        float best = float.MaxValue;
        Vector3 found = new Vector3(xz.x, ShrineCenter.y, xz.y);
        foreach (var h in Physics.RaycastAll(from, Vector3.down, 200f, ~0, QueryTriggerInteraction.Ignore))
            if (h.normal.y > 0.6f && h.distance < best && h.collider.GetComponentInParent<PlayerHealth>() == null)
            {
                best = h.distance;
                found = h.point;
            }
        return found;
    }

    /// <summary>打坐、讀經時把身上的武器藏起來（大刀、腰間的刀鞘、弓、箭筒、盾）；hide = false 還原</summary>
    void HideWeapons(bool hide)
    {
        foreach (var r in hiddenWeapons) if (r != null) r.forceRenderingOff = false;
        hiddenWeapons.Clear();
        if (!hide || player == null) return;
        void Add(Transform root)
        {
            if (root == null) return;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                if (!hiddenWeapons.Contains(r)) hiddenWeapons.Add(r);
        }
        if (presenter != null) Add(presenter.BladePivot);
        foreach (var t in player.GetComponentsInChildren<Transform>(true))
            if (t.name.StartsWith("Loadout_") || t.name == "WaistWeaponSocket" || t.name.IndexOf("Shield", System.StringComparison.OrdinalIgnoreCase) >= 0
                || t.name.IndexOf("Weapon", System.StringComparison.OrdinalIgnoreCase) >= 0 && t.GetComponent<Renderer>() != null)
                Add(t);
        foreach (var r in hiddenWeapons) r.forceRenderingOff = true;
    }

    void Finish(bool chose)
    {
        HideWeapons(false);
        if (player != null)
        {
            if (motor != null)
            {
                if (locked) motor.UnlockActions();
                motor.inputEnabled = true;
                motor.ResetMotion();
            }
            player.SetSkillInvulnerability(this, false);
        }
        locked = false;
        VitalsHud.Hidden = false;
        InteractPrompt.Unblock(this);
        EndCamera();
        Running = false;
        var done = onDone;
        onDone = null;
        done?.Invoke(chose);
        Destroy(gameObject, 0.6f);
        blackTarget = 0f;
    }

    void OnDestroy()
    {
        HideWeapons(false);
        if (!Running) return;
        // 中途換場景：還原
        if (melee != null && currentPost != null) { melee.lungeForce = savedLunge; melee.OnSwingActive -= StrikePost; }
        if (motor != null) { if (locked) motor.UnlockActions(); motor.inputEnabled = true; }
        if (player != null) player.SetSkillInvulnerability(this, false);
        VitalsHud.Hidden = false;
        InteractPrompt.Unblock(this);
        EndCamera();
        Running = false;
    }

    /// <summary>地板：從大約地板高度往上 1.3 m（屋頂底下）往下找，最近的一塊平面（不算玩家自己）</summary>
    static Vector3 Floor(Vector3 at, float guessY)
    {
        at.y = guessY;
        float best = float.MaxValue;
        Vector3 found = at;
        foreach (var h in Physics.RaycastAll(at + Vector3.up * 1.3f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore))
            if (h.normal.y > 0.8f && h.distance < best && h.collider.GetComponentInParent<PlayerHealth>() == null)
            {
                best = h.distance;
                found = h.point;
            }
        return found;
    }

    void Place(Vector3 feet, Vector3 forward)
    {
        floorPoint = feet;
        facing = forward;
        float lift = body != null ? body.height * 0.5f - body.center.y + body.skinWidth : 0.9f;
        var marker = new GameObject("LessonSpot").transform;
        marker.SetPositionAndRotation(feet + Vector3.up * (lift + 0.02f), Quaternion.LookRotation(forward));
        Residence.MovePlayer(player, marker);
        Destroy(marker.gameObject);
        if (motor != null) motor.StopHorizontalMotion();
    }

    // ---------------------------------------------------------------- 鏡頭、畫面

    void BeginCamera()
    {
        var tpc = FindAnyObjectByType<ThirdPersonCamera>();
        vcam = new GameObject("CM MonkLesson").AddComponent<CinemachineCamera>();
        if (tpc != null && tpc.cinemachineCamera != null) vcam.Lens = tpc.cinemachineCamera.Lens;
        var lens = vcam.Lens;
        lens.FieldOfView = 42f;
        vcam.Lens = lens;
        vcam.Priority = 1000;
        vcam.Prioritize();
    }

    void SetCamera(Vector3 at, Vector3 lookAt)
    {
        if (vcam == null) return;
        vcam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(lookAt - at));
        vcam.PreviousStateIsValid = false;
    }

    void EndCamera()
    {
        if (vcam != null) Destroy(vcam.gameObject);
        vcam = null;
        var cam = Camera.main != null ? Camera.main.GetComponent<ThirdPersonCamera>() : null;
        if (cam != null) cam.SnapToTarget();
    }

    void Update()
    {
        black = Mathf.MoveTowards(black, blackTarget, Time.unscaledDeltaTime / Fade);
    }

    void OnGUI()
    {
        if (black <= 0.001f && letterbox <= 0f) return;
        GUI.depth = -1250;
        var prev = GUI.color;
        if (letterbox > 0f)
        {
            float h = Screen.height * 0.085f;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, h), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0f, Screen.height - h, Screen.width, h), Texture2D.whiteTexture);
        }
        if (!string.IsNullOrEmpty(caption) && black < 0.6f)
            GameUI.PaperLine(Screen.height * 0.74f, caption, Color.white, 30);
        if (black > 0.001f)
        {
            GUI.color = new Color(0f, 0f, 0f, black);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        }
        GUI.color = prev;
    }

    // ---------------------------------------------------------------- 木樁

    Transform currentPost;
    Vector3 sparFace;   // 對樁時要面向的方向（零 = 不在對樁）

    void FacePost()
    {
        if (sparFace.sqrMagnitude < 0.01f || player == null) return;
        if (motor != null) motor.FaceDirection(sparFace);
        player.transform.rotation = Quaternion.LookRotation(sparFace);
        // 出刀方向 = 遊戲鏡頭的水平方向（PlayerCombat.GetAimDirection）：轉向木樁，刀才會往木樁砍
        var orbit = Orbit();
        if (orbit != null) orbit.yaw = Quaternion.LookRotation(sparFace).eulerAngles.y;
    }

    ThirdPersonCamera Orbit()
    {
        var ct = motor != null ? motor.cameraTransform : null;
        var o = ct != null ? ct.GetComponent<ThirdPersonCamera>() : null;
        if (o == null && Camera.main != null) o = Camera.main.GetComponent<ThirdPersonCamera>();
        return o;
    }
    float postHitAt = -10f;
    Vector3 postHitDir;

    static Material wood, darkWood, cover, pages;

    static Material Lit(ref Material m, Color c)
    {
        if (m != null) return m;
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        m = new Material(shader) { color = c };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.15f);
        return m;
    }

    static GameObject Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 euler, Vector3 scale, Material m)
    {
        var go = GameObject.CreatePrimitive(type);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = euler;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go;
    }

    /// <summary>一根木樁人偶：底座、主幹、兩隻木臂、中間綁一圈草繩（沒有碰撞，打不壞）</summary>
    static Transform BuildPost(Vector3 at, Vector3 faceTo)
    {
        var root = new GameObject("LessonPost").transform;
        root.SetPositionAndRotation(at, Quaternion.LookRotation(faceTo));
        var w = Lit(ref wood, new Color(0.55f, 0.38f, 0.22f));
        var d = Lit(ref darkWood, new Color(0.3f, 0.2f, 0.12f));
        Part(PrimitiveType.Cylinder, root, new Vector3(0f, 0.08f, 0f), Vector3.zero, new Vector3(0.7f, 0.08f, 0.7f), d);
        Part(PrimitiveType.Cylinder, root, new Vector3(0f, 0.9f, 0f), Vector3.zero, new Vector3(0.26f, 0.85f, 0.26f), w);
        Part(PrimitiveType.Cylinder, root, new Vector3(0f, 1.15f, 0.25f), new Vector3(90f, 0f, 0f), new Vector3(0.07f, 0.28f, 0.07f), w);
        Part(PrimitiveType.Cylinder, root, new Vector3(0f, 0.8f, 0.25f), new Vector3(90f, 0f, 0f), new Vector3(0.07f, 0.28f, 0.07f), w);
        Part(PrimitiveType.Cylinder, root, new Vector3(0f, 1.32f, 0f), Vector3.zero, new Vector3(0.28f, 0.06f, 0.28f), d);
        return root;
    }

    /// <summary>刀揮出去的那一刻（MeleeCombat.OnSwingActive）：木樁咚一聲、木屑飛出來、晃一下</summary>
    void StrikePost(int combo)
    {
        if (currentPost == null || player == null) return;
        Vector3 at = currentPost.position + Vector3.up * 1.05f;
        StartCoroutine(Knock(at, combo));
    }

    IEnumerator Knock(Vector3 at, int combo)
    {
        yield return new WaitForSeconds(0.06f);
        GameAudio.Play("SFX/RPG/chop", at, 0.85f, Random.Range(0.85f, 1.05f), 0.05f, 0.6f, 25f);
        CombatVFX.Impact(at + Vector3.back * 0.15f, new Color(0.75f, 0.58f, 0.35f));
        postHitAt = Time.time;
        postHitDir = facing;
    }

    void WobblePost(Transform post)
    {
        if (post == null) return;
        float t = Time.time - postHitAt;
        float k = t < 0f || t > 0.6f ? 0f : Mathf.Sin(t * 30f) * Mathf.Exp(-t * 7f) * 6f;
        Vector3 axis = Vector3.Cross(Vector3.up, postHitDir.sqrMagnitude > 0f ? postHitDir : Vector3.forward);
        post.rotation = Quaternion.AngleAxis(k, axis) * Quaternion.LookRotation(-facing);
    }

    // ---------------------------------------------------------------- 書

    float flipStart = -10f;

    /// <summary>一本攤開的書：深紅的封面、兩疊米色的書頁，中間一張會翻過去的書頁</summary>
    void BuildBook()
    {
        book = new GameObject("LessonBook").transform;
        var c = Lit(ref cover, new Color(0.45f, 0.1f, 0.07f));
        var p = Lit(ref pages, new Color(0.93f, 0.89f, 0.78f));
        float s = Mathf.Max(0.5f, legLen / 0.8f);
        foreach (int side in new[] { -1, 1 })
        {
            Part(PrimitiveType.Cube, book, new Vector3(side * 0.085f, -0.006f, 0f) * s, new Vector3(0f, 0f, side * -8f), new Vector3(0.17f, 0.008f, 0.23f) * s, c);
            Part(PrimitiveType.Cube, book, new Vector3(side * 0.08f, 0.006f, 0f) * s, new Vector3(0f, 0f, side * -8f), new Vector3(0.155f, 0.016f, 0.215f) * s, p);
        }
        var hinge = new GameObject("PageHinge").transform;
        hinge.SetParent(book, false);
        hinge.localPosition = new Vector3(0f, 0.016f, 0f) * s;
        Part(PrimitiveType.Cube, hinge, new Vector3(0.078f, 0f, 0f) * s, Vector3.zero, new Vector3(0.155f, 0.003f, 0.21f) * s, p);
        page = hinge;
    }

    // ---------------------------------------------------------------- 姿勢（坐、跪）

    void LateUpdate()
    {
        if (Running && sparFace.sqrMagnitude > 0.01f) FacePost();
        if (!Running || pose == Pose.None || hips == null || player == null) return;
        foreach (var hr in hiddenWeapons) if (hr != null) hr.forceRenderingOff = true;   // 別的腳本換武器時重新打開的話再關掉
        float w = poseW;
        float L = legLen;
        Vector3 f = facing, r = Vector3.Cross(Vector3.up, f), up = Vector3.up;
        float floor = floorPoint.y;
        Vector3 basePos = new Vector3(player.transform.position.x, floor, player.transform.position.z);

        if (pose == Pose.Meditate)
        {
            // 盤腿坐：髖部放到離地一點點，兩膝往外打開貼近地面，腳交叉收在身前；雙手放在膝上
            // 整個姿勢抬高一點（腿、腳有厚度，貼著地板算的話會陷進榻榻米）
            basePos += up * (MeditateLift * L);
            Vector3 hipsT = basePos + up * (0.2f * L) - f * (0.05f * L);
            hips.position = Vector3.Lerp(hips.position, new Vector3(hipsT.x, hipsT.y, hipsT.z), w);
            Leg(lThigh, lKnee, lFoot, -1f, basePos, hipsT, f, r, L, w, true);
            Leg(rThigh, rKnee, rFoot, 1f, basePos, hipsT, f, r, L, w, true);
            if (lKnee != null && lHand != null) Arm(lArm, lFore, lHand, lKnee.position + up * 0.08f * L - f * 0.02f * L, -1f, r, f, L, w);
            if (rKnee != null && rHand != null) Arm(rArm, rFore, rHand, rKnee.position + up * 0.08f * L - f * 0.02f * L, 1f, r, f, L, w);
            if (head != null) head.rotation = Quaternion.AngleAxis(10f * w, r) * head.rotation;
        }
        else
        {
            // 跪坐：坐在腳跟上，膝蓋在前面貼地；書捧在胸前，頭往下看
            Vector3 hipsT = basePos + up * (0.42f * L) - f * (0.08f * L);
            hips.position = Vector3.Lerp(hips.position, hipsT, w);
            Leg(lThigh, lKnee, lFoot, -1f, basePos, hipsT, f, r, L, w, false);
            Leg(rThigh, rKnee, rFoot, 1f, basePos, hipsT, f, r, L, w, false);
            if (head != null) head.rotation = Quaternion.AngleAxis(26f * w, r) * head.rotation;
            if (book != null && chest != null)
            {
                // 書放低（大約在腿上方）、托在兩隻手上，頭往下看書
                Vector3 center = chest.position + f * 0.3f * L - up * 0.44f * L;
                Vector3 eye = head != null ? head.position : chest.position + up * 0.3f * L;
                Vector3 n = (eye - center).normalized;
                Vector3 z = Vector3.ProjectOnPlane(f, n).normalized;
                book.SetPositionAndRotation(center, Quaternion.LookRotation(z, n));
                float s = Mathf.Max(0.5f, L / 0.8f);
                Arm(lArm, lFore, lHand, book.TransformPoint(new Vector3(-0.12f, -0.045f, -0.01f) * s), -1f, r, f, L, w);
                Arm(rArm, rFore, rHand, book.TransformPoint(new Vector3(0.12f, -0.045f, -0.01f) * s), 1f, r, f, L, w);
                // 翻頁：右邊那頁繞著書脊翻到左邊
                float k = Mathf.Clamp01((Time.time - flipStart) / 0.5f);
                if (page != null) page.localRotation = Quaternion.Euler(0f, 0f, Mathf.SmoothStep(0f, 1f, k) * 172f + 4f);
            }
        }
    }

    static void Leg(Transform thigh, Transform knee, Transform foot, float side, Vector3 basePos, Vector3 hipsT, Vector3 f, Vector3 r, float L, float w, bool crossLegged)
    {
        if (thigh == null || knee == null || foot == null) return;
        Vector3 kneeT, footT;
        if (crossLegged)
        {
            kneeT = hipsT + r * side * 0.44f * L + f * 0.26f * L;
            kneeT.y = basePos.y + 0.1f * L;
            footT = hipsT - r * side * 0.14f * L + f * 0.34f * L;
            footT.y = basePos.y + 0.06f * L;
        }
        else
        {
            kneeT = hipsT + f * 0.65f * L + r * side * 0.12f * L;
            kneeT.y = basePos.y + 0.05f * L;
            footT = hipsT - f * 0.08f * L + r * side * 0.09f * L;
            footT.y = basePos.y + 0.05f * L;
        }
        TwoBone(thigh, knee, foot, footT, kneeT, w);
    }

    static void Arm(Transform upper, Transform lower, Transform hand, Vector3 target, float side, Vector3 r, Vector3 f, float L, float w)
    {
        if (upper == null || lower == null || hand == null) return;
        Vector3 hint = upper.position + r * side * 0.35f * L - f * 0.15f * L - Vector3.up * 0.3f * L;
        TwoBone(upper, lower, hand, target, hint, w);
    }

    /// <summary>兩節 IK（跟 BenchSeat 同一套）：a-b-c 三個關節，c 拉到 target，b 往 hint 那邊彎</summary>
    static void TwoBone(Transform a, Transform b, Transform c, Vector3 target, Vector3 hint, float w)
    {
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
