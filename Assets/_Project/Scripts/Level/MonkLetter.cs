using UnityEngine;

/// <summary>
/// 僧侶的信：每次打倒道士（打完一輪）回到村子，暫居地的矮桌上會多一封僧侶寫的信，邀米格爾去習武場修行。
///   - 這一輪還有修行次數、也還有能學的才放（BossRematch.LessonsAvailable、CanLearn）
///   - 走近按 E 讀（跟石碑同一套卷軸，SteleInscription），讀過了（letter.monk.{輪數}）下次進村子就不放
///   - 在暫居地醒來時，米格爾說一句「桌上有一封信」
/// BossRematchScene.SetupVillage 呼叫 Place。
/// </summary>
public sealed class MonkLetter : MonoBehaviour
{
    static string ReadFlag(int cycles) => "letter.monk." + cycles;

    /// <summary>這一輪的信還沒讀、而且還有得修行</summary>
    public static bool Waiting =>
        BossRematch.BothDown && !StoryProgress.Has(ReadFlag(BossRematch.Cycles))
        && BossRematch.LessonsAvailable > 0 && BossRematch.CanLearn();

    /// <summary>放在暫居地矮桌上（戰鬥紀錄簿旁邊）；沒有要放就回傳 null</summary>
    public static MonkLetter Place()
    {
        if (!Waiting) return null;
        var home = FindFirstObjectByType<Residence>();
        if (home == null) return null;
        var book = FindFirstObjectByType<CombatHistoryBook>();
        Transform h = home.transform;
        Vector3 at = book != null
            ? book.transform.position + h.TransformDirection(new Vector3(-0.45f, 0f, 0.2f))
            : (home.wakePoint != null ? home.wakePoint.position + home.wakePoint.forward * 1.2f : h.position);
        // 往下找桌面（或地板）
        float top = at.y - 0.4f;
        foreach (var hit in Physics.RaycastAll(at + Vector3.up * 1.2f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore))
            if (hit.normal.y > 0.7f && hit.collider.GetComponentInParent<PlayerHealth>() == null) { top = Mathf.Max(top, hit.point.y); }
        if (top < at.y - 0.39f && book == null) top = at.y - 1f;

        var go = new GameObject("MonkLetter (僧侶的信)");
        go.transform.SetPositionAndRotation(new Vector3(at.x, top, at.z), Quaternion.Euler(0f, h.eulerAngles.y + 14f, 0f));
        var letter = go.AddComponent<MonkLetter>();
        letter.Build();
        return letter;
    }

    int cycles;
    SteleInscription scroll;

    void Build()
    {
        cycles = BossRematch.Cycles;
        // 摺好的信紙＋朱紅的封印
        var paper = Part(PrimitiveType.Cube, new Vector3(0f, 0.004f, 0f), new Vector3(0.2f, 0.008f, 0.28f), new Color(0.93f, 0.89f, 0.8f));
        var fold = Part(PrimitiveType.Cube, new Vector3(0f, 0.009f, 0.05f), new Vector3(0.196f, 0.002f, 0.12f), new Color(0.88f, 0.83f, 0.72f));
        var seal = Part(PrimitiveType.Cylinder, new Vector3(0f, 0.012f, -0.02f), new Vector3(0.05f, 0.003f, 0.05f), new Color(0.62f, 0.13f, 0.08f));
        var band = Part(PrimitiveType.Cube, new Vector3(0f, 0.0095f, -0.02f), new Vector3(0.2f, 0.0015f, 0.018f), new Color(0.55f, 0.42f, 0.25f));

        scroll = gameObject.AddComponent<SteleInscription>();
        scroll.title = "僧侶的信";
        scroll.promptText = "讀僧侶的信";
        scroll.readRadius = 1.9f;
        scroll.text = Text(cycles, BossRematch.LessonsAvailable);
        scroll.OnRead += Read;
    }

    GameObject Part(PrimitiveType type, Vector3 local, Vector3 scale, Color color)
    {
        var p = GameObject.CreatePrimitive(type);
        Destroy(p.GetComponent<Collider>());
        p.transform.SetParent(transform, false);
        p.transform.localPosition = local;
        p.transform.localScale = scale;
        var r = p.GetComponent<Renderer>();
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var m = new Material(shader);
        m.SetColor("_BaseColor", color);
        m.color = color;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.1f);
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return p;
    }

    void Read()
    {
        StoryProgress.Set(ReadFlag(cycles));
    }

    /// <summary>信的內容（cycles = 打完幾輪；lessons = 還能修行幾次）</summary>
    public static string Text(int cycles, int lessons)
    {
        string body;
        switch (cycles)
        {
            case 1:
                body = "米格爾施主：\n\n聽聞施主擊退了那位道人。\n勝負之外，還有該收的心。\n\n若身子撐得住，請到習武場一敘。\n打坐、讀書、打木樁，\n總有一樣用得上。";
                break;
            case 2:
                body = "米格爾施主：\n\n又一次擊退道人了。\n施主出手比上回穩，收招卻仍急。\n\n習武場的木樁還等著你。\n貧僧備了熱茶，得空便來。";
                break;
            case 3:
                body = "米格爾施主：\n\n聽說道人要帶大家出海了。\n海上不比陸地，一步錯不得。\n\n出海之前，再來習武場一趟，\n貧僧還有幾招沒教。";
                break;
            default:
                body = "米格爾施主：\n\n施主又擊退道人了。\n刀越磨越利，心也要越磨越靜。\n\n得空便到習武場來，\n貧僧在那裡等你。";
                break;
        }
        return body + $"\n\n（還可以修行 {lessons} 次）\n\n習武場　僧侶　合十";
    }

    /// <summary>在暫居地醒來、桌上有信時米格爾說的話</summary>
    public static readonly string[] Noticed = { "……桌上放著一封信？", "是僧侶的字。去看看寫了什麼。" };

    void OnDestroy()
    {
        if (scroll != null) scroll.OnRead -= Read;
    }
}
