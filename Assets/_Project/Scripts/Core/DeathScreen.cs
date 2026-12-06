using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 玩家倒下時的畫面（自動執行，每個場景都有；PlayerHealth.OnDied 觸發，不改 PlayerHealth）：
///   1. 畫面慢慢變暗、染成暗紅（四周更暗）
///   2. 中間落下一張宣紙，墨字「遭到擊倒」，底下一行小字寫死因，右下角一個朱印「敗」
///   3. 照死因把紙撕開：被刀劍、法術打倒 → 一道刀光斜斜劃過，紙裂成上下兩半飛開落下；
///      被野獸打倒（龍、虎、百足、殭屍、蜘蛛……）→ 三道爪痕撕過，紙裂成四條往兩邊掉
///   4. 全黑，接著換成遊戲統一的載入畫面（StoryLoadingScreen）：要換場景的（抬回村子、孤島重來）等換場景的那一個，
///      在原地重生的開一個原地等的（ShowUntil：重生了才跑完）；Game Over 就直接淡掉露出 Game Over 畫面。字都是選單的標楷體
/// 換場景的倒下（道場、孤島，VillageReturn）會等撕完、全黑了才開始載入（Torn）。
/// 紙是程式畫的（米白、纖維、毛邊）；撕開的紙片用 GL 畫成多邊形，字一個一個跟著所在的紙片飛。
/// </summary>
public sealed class DeathScreen : MonoBehaviour
{
    static DeathScreen instance;
    /// <summary>正在播（從倒下到淡掉）</summary>
    public static bool Playing => instance != null && instance.playing;
    /// <summary>紙已經撕開、畫面全黑了：換場景的可以開始載入</summary>
    public static bool Torn => instance != null && instance.playing && instance.T >= BlackAt;

    const float PaperIn = 0.7f, TearAt = 2.6f, BlackAt = 3.5f;
    static readonly FieldInfo ReasonField = typeof(PlayerHealth).GetField("deathReason", BindingFlags.Instance | BindingFlags.NonPublic);

    PlayerHealth hooked;
    bool playing, claw, tearPlayed, sawLoading;
    float startedAt, fadeOutFrom = -1f;
    string reason;
    Scene deathScene;
    static Texture2D paperTex, vignetteTex;
    static Material glMat;
    GUIStyle bigStyle, smallStyle, sealStyle;

    // 撕開的紙片：每一片是一條帶子（兩條邊界中間），各自往外飛、旋轉
    sealed class Piece
    {
        public System.Func<float, float> lo, hi;   // 邊界（blade：y = f(x)；claw：x = f(y)）
        public Vector2 vel;
        public float spin;
        public Vector2 center;
    }
    readonly List<Piece> pieces = new List<Piece>();
    readonly List<System.Func<float, float>> cuts = new List<System.Func<float, float>>();
    float W, H;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => instance = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (instance != null) return;
        var go = new GameObject("DeathScreen");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<DeathScreen>();
    }

    float T => Time.unscaledTime - startedAt;

    void Update()
    {
        var p = PlayerHealth.Find();
        if (p != hooked)
        {
            if (hooked != null) hooked.OnDied -= OnDied;
            hooked = p;
            if (hooked != null) hooked.OnDied += OnDied;
        }
        if (!playing) return;
        float t = T;
        if (!tearPlayed && t >= TearAt) Tear();
        if (t >= BlackAt && fadeOutFrom < 0f)
        {
            var gm = GameManager.Instance;
            if (FindAnyObjectByType<StoryLoadingScreen>() != null) sawLoading = true;   // 換場景的載入畫面出來了
            else if (gm != null && gm.IsGameOver) { }                                    // Game Over：直接淡掉
            else if (!VillageReturn.Carrying && t >= BlackAt + 0.2f)
            {
                // 在原地重生：開統一的載入畫面，等重生了才跑完
                var player = hooked;
                StoryLoadingScreen.ShowUntil(() => player == null || !player.IsDead);
                sawLoading = true;
            }
            else if (t < BlackAt + 15f) return;                                          // 等換場景的載入畫面
            fadeOutFrom = Time.unscaledTime;
        }
        // 黑幕淡掉，底下是載入畫面（或 Game Over 畫面）
        if (fadeOutFrom >= 0f && Time.unscaledTime - fadeOutFrom > 0.5f) playing = false;
    }

    void OnDied()
    {
        if (playing) return;
        reason = hooked != null ? ReasonField?.GetValue(hooked) as string : null;
        if (string.IsNullOrEmpty(reason)) reason = "被打倒了";
        claw = IsBeast(reason);
        playing = true;
        tearPlayed = sawLoading = false;
        fadeOutFrom = -1f;
        startedAt = Time.unscaledTime;
        deathScene = SceneManager.GetActiveScene();
        BuildPieces();
    }

    /// <summary>被野獸打倒（爪痕）還是被刀劍、法術打倒（刀光）</summary>
    static bool IsBeast(string r)
    {
        foreach (var k in new[] { "龍", "虎", "百足", "爪", "殭屍", "蜘蛛", "咬", "獸", "蝙蝠", "沙蟲", "火燒" })
            if (r.Contains(k)) return true;
        return false;
    }

    // ---------------------------------------------------------------- 紙片

    void BuildPieces()
    {
        W = Mathf.Min(620f, Screen.width * 0.5f);
        H = W * 0.6f;
        pieces.Clear();
        cuts.Clear();
        var rnd = new System.Random();
        float J(float amp) => (float)(rnd.NextDouble() * 2.0 - 1.0) * amp;
        if (!claw)
        {
            // 一刀：從左下往右上斜斜劃過（邊緣有一點毛）
            float y0 = H * Random.Range(0.55f, 0.68f), y1 = H * Random.Range(0.3f, 0.42f);
            var noise = new float[33];
            for (int i = 0; i < noise.Length; i++) noise[i] = J(2.5f);
            System.Func<float, float> cut = x => Mathf.Lerp(y0, y1, x / W) + noise[Mathf.Clamp((int)(x / W * 32f), 0, 32)];
            cuts.Add(cut);
            pieces.Add(new Piece { lo = _ => 0f, hi = cut, vel = new Vector2(140f, -260f), spin = -18f, center = new Vector2(W * 0.5f, H * 0.25f) });
            pieces.Add(new Piece { lo = cut, hi = _ => H, vel = new Vector2(-120f, 60f), spin = 14f, center = new Vector2(W * 0.5f, H * 0.75f) });
        }
        else
        {
            // 三道爪痕：從右上往左下斜著撕，邊緣鋸齒狀；紙裂成四條
            float lean = -0.42f;
            var bases = new[] { W * 0.3f, W * 0.5f, W * 0.7f };
            foreach (float b in bases)
            {
                var noise = new float[33];
                for (int i = 0; i < noise.Length; i++) noise[i] = J(7f);
                float bb = b + J(12f);
                cuts.Add(y => bb + lean * (y - H * 0.5f) + noise[Mathf.Clamp((int)(y / H * 32f), 0, 32)]);
            }
            var bounds = new List<System.Func<float, float>> { _ => 0f };
            bounds.AddRange(cuts);
            bounds.Add(_ => W);
            for (int i = 0; i < 4; i++)
            {
                float dir = i < 2 ? -1f : 1f;
                pieces.Add(new Piece
                {
                    lo = bounds[i], hi = bounds[i + 1],
                    vel = new Vector2(dir * Random.Range(110f, 220f), Random.Range(-180f, -40f)),
                    spin = dir * Random.Range(10f, 28f),
                    center = new Vector2((bases[Mathf.Min(i, 2)] + (i == 0 ? 0f : bases[i - 1])) * 0.5f + (i == 3 ? W * 0.15f : 0f), H * 0.5f),
                });
            }
        }
    }

    void Tear()
    {
        tearPlayed = true;
        var at = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
        if (claw)
        {
            GameAudio.Play("SFX/Gen/swing_whoosh_1", at, 0.9f, 0.8f, 0.05f, 0f);
            GameAudio.Play("SFX/RPG/cloth2", at, 1f, 0.7f, 0.05f, 0f);
        }
        else
        {
            GameAudio.Play("SFX/Blade/katana_swing_2", at, 1f, 0.9f, 0.05f, 0f);
            GameAudio.Play("SFX/RPG/cloth2", at, 0.9f, 0.85f, 0.05f, 0f);
        }
    }

    /// <summary>這個點（紙的座標）在哪一片紙上</summary>
    int PieceOf(Vector2 p)
    {
        for (int i = 0; i < pieces.Count; i++)
        {
            float s = claw ? p.x : p.y, u = claw ? p.y : p.x;
            if (s >= pieces[i].lo(u) && s <= pieces[i].hi(u)) return i;
        }
        return 0;
    }

    // ---------------------------------------------------------------- 畫

    void OnGUI()
    {
        if (!playing) return;
        GUI.depth = -1400;   // 蓋在 VillageReturn 的黑幕（-1300）、GameManager 的淡入淡出上面
        float t = T;
        float fade = fadeOutFrom >= 0f ? 1f - Mathf.Clamp01((Time.unscaledTime - fadeOutFrom) / 0.5f) : 1f;
        var prev = GUI.color;
        var full = new Rect(0f, 0f, Screen.width, Screen.height);

        // 1. 變暗、染紅（四周更暗）
        float red = Mathf.SmoothStep(0f, 1f, t / 1.1f);
        GUI.color = new Color(0.32f, 0.01f, 0.01f, 0.5f * red * fade);
        GUI.DrawTexture(full, Texture2D.whiteTexture);
        GUI.color = new Color(0f, 0f, 0f, 0.35f * red * fade);
        GUI.DrawTexture(full, Texture2D.whiteTexture);
        GUI.color = new Color(0.08f, 0f, 0f, 0.85f * red * fade);
        GUI.DrawTexture(full, Vignette());

        // 2、3. 宣紙、撕開
        float paperK = Mathf.SmoothStep(0f, 1f, (t - PaperIn) / 0.55f);
        float tearT = Mathf.Max(0f, t - TearAt);
        if (paperK > 0f && tearT < 1.4f && Event.current.type == EventType.Repaint) DrawPaper(paperK, tearT, fade);
        if (paperK > 0f && tearT < 1.4f) DrawText(paperK, tearT, fade);
        if (tearT > 0f && tearT < 0.35f && Event.current.type == EventType.Repaint) DrawSlash(tearT);

        // 4. 全黑、載入條
        float black = Mathf.SmoothStep(0f, 1f, (t - (TearAt + 0.3f)) / (BlackAt - TearAt - 0.3f));
        if (black > 0f)
        {
            GUI.color = new Color(0f, 0f, 0f, black * fade);
            GUI.DrawTexture(full, Texture2D.whiteTexture);
        }
        GUI.color = prev;
    }

    GUIStyle Style(int size)
    {
        var s = new GUIStyle(GUI.skin.label) { fontSize = size, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
        if (MenuSkin.Font != null) s.font = MenuSkin.Font;
        return s;
    }

    Vector2 PaperOrigin(float paperK)
    {
        // 從上面一點落下來
        float drop = (1f - paperK) * -40f;
        return new Vector2((Screen.width - W) * 0.5f, (Screen.height - H) * 0.45f + drop);
    }

    /// <summary>紙片 i 在 tearT 時的位移、旋轉（螢幕座標）</summary>
    (Vector2 offset, float angle) Motion(int i, float tearT)
    {
        if (tearT <= 0f || i >= pieces.Count) return (Vector2.zero, 0f);
        var pc = pieces[i];
        Vector2 off = pc.vel * tearT + new Vector2(0f, 0.5f * 900f * tearT * tearT);
        return (off, pc.spin * tearT * 2.2f);
    }

    static Vector2 Rotate(Vector2 p, Vector2 pivot, float degrees)
    {
        float r = degrees * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
        Vector2 d = p - pivot;
        return pivot + new Vector2(d.x * c - d.y * s, d.x * s + d.y * c);
    }

    void DrawPaper(float paperK, float tearT, float fade)
    {
        if (glMat == null)
        {
            glMat = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
        }
        glMat.mainTexture = Paper();
        Vector2 o = PaperOrigin(paperK);
        float alpha = paperK * fade * (tearT > 0.7f ? 1f - (tearT - 0.7f) / 0.7f : 1f);
        GL.PushMatrix();
        glMat.SetPass(0);
        GL.LoadPixelMatrix(0f, Screen.width, Screen.height, 0f);
        GL.Begin(GL.TRIANGLES);
        GL.Color(new Color(1f, 1f, 1f, alpha));
        if (tearT <= 0f)
        {
            // 還沒撕：一整張（畫成一片）
            Quad(o, new Vector2(0f, 0f), new Vector2(W, 0f), new Vector2(W, H), new Vector2(0f, H), Vector2.zero, 0f, Vector2.zero);
        }
        else
        {
            const int N = 24;
            for (int i = 0; i < pieces.Count; i++)
            {
                var pc = pieces[i];
                var (off, ang) = Motion(i, tearT);
                Vector2 pivot = o + pc.center;
                for (int k = 0; k < N; k++)
                {
                    float u0 = (claw ? H : W) * k / N, u1 = (claw ? H : W) * (k + 1) / N;
                    Vector2 a, b, c, d;
                    if (!claw)
                    {
                        a = new Vector2(u0, pc.lo(u0)); b = new Vector2(u1, pc.lo(u1));
                        c = new Vector2(u1, pc.hi(u1)); d = new Vector2(u0, pc.hi(u0));
                    }
                    else
                    {
                        a = new Vector2(pc.lo(u0), u0); b = new Vector2(pc.hi(u0), u0);
                        c = new Vector2(pc.hi(u1), u1); d = new Vector2(pc.lo(u1), u1);
                    }
                    Quad(o, a, b, c, d, off, ang, pivot);
                }
            }
        }
        GL.End();
        GL.PopMatrix();
    }

    /// <summary>紙上的一塊四邊形（紙的座標 a~d）→ 螢幕：位移 + 繞 pivot 轉</summary>
    void Quad(Vector2 o, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Vector2 off, float ang, Vector2 pivot)
    {
        Vector2 Sa(Vector2 p) => Rotate(o + p, pivot, ang) + off;
        Vector2 Uv(Vector2 p) => new Vector2(p.x / W, 1f - p.y / H);
        void V(Vector2 p) { var uv = Uv(p); GL.TexCoord2(uv.x, uv.y); var s = Sa(p); GL.Vertex3(s.x, s.y, 0f); }
        V(a); V(b); V(c);
        V(a); V(c); V(d);
    }

    void DrawText(float paperK, float tearT, float fade)
    {
        bigStyle ??= Style(64);
        smallStyle ??= Style(22);
        sealStyle ??= Style(26);
        Vector2 o = PaperOrigin(paperK);
        float ink = Mathf.SmoothStep(0f, 1f, (T - PaperIn - 0.35f) / 0.6f) * fade * (tearT > 0.7f ? 1f - (tearT - 0.7f) / 0.7f : 1f);
        var m0 = GUI.matrix;
        void Glyph(string ch, Vector2 at, GUIStyle st, Color col, float box)
        {
            int i = PieceOf(at);
            var (off, ang) = Motion(i, tearT);
            Vector2 pivot = o + (i < pieces.Count ? pieces[i].center : Vector2.zero);
            Vector2 s = Rotate(o + at, pivot, ang) + off;
            GUI.matrix = m0;
            if (ang != 0f) GUIUtility.RotateAroundPivot(ang, s);
            GUI.color = col;
            GUI.Label(new Rect(s.x - box * 0.5f, s.y - box * 0.5f, box, box), ch, st);
        }
        // 大字「遭到擊倒」
        const string title = "遭到擊倒";
        float step = 78f;
        for (int i = 0; i < title.Length; i++)
            Glyph(title[i].ToString(), new Vector2(W * 0.5f + (i - (title.Length - 1) * 0.5f) * step, H * 0.4f), bigStyle, new Color(MenuSkin.Ink.r, MenuSkin.Ink.g, MenuSkin.Ink.b, ink), 90f);
        // 死因
        string why = reason ?? "";
        float s2 = 24f;
        for (int i = 0; i < why.Length; i++)
            Glyph(why[i].ToString(), new Vector2(W * 0.5f + (i - (why.Length - 1) * 0.5f) * s2, H * 0.66f), smallStyle, new Color(MenuSkin.Ink.r, MenuSkin.Ink.g, MenuSkin.Ink.b, ink * 0.75f), 30f);
        // 朱印「敗」
        Vector2 sealAt = new Vector2(W * 0.85f, H * 0.8f);
        {
            int i = PieceOf(sealAt);
            var (off, ang) = Motion(i, tearT);
            Vector2 pivot = o + (i < pieces.Count ? pieces[i].center : Vector2.zero);
            Vector2 s = Rotate(o + sealAt, pivot, ang) + off;
            GUI.matrix = m0;
            if (ang != 0f) GUIUtility.RotateAroundPivot(ang, s);
            GUI.color = new Color(MenuSkin.Cinnabar.r, MenuSkin.Cinnabar.g, MenuSkin.Cinnabar.b, ink * 0.9f);
            GUI.DrawTexture(new Rect(s.x - 20f, s.y - 20f, 40f, 40f), Texture2D.whiteTexture);
            GUI.color = new Color(0.98f, 0.92f, 0.85f, ink);
            GUI.Label(new Rect(s.x - 20f, s.y - 20f, 40f, 40f), "敗", sealStyle);
        }
        GUI.matrix = m0;
    }

    /// <summary>撕開那一瞬間：刀光（一道白亮的光沿著切口）或三道暗紅的爪痕，超出紙的兩端</summary>
    void DrawSlash(float tearT)
    {
        if (glMat == null) return;
        Vector2 o = PaperOrigin(1f);
        float a = 1f - tearT / 0.35f;
        glMat.mainTexture = Texture2D.whiteTexture;
        GL.PushMatrix();
        glMat.SetPass(0);
        GL.LoadPixelMatrix(0f, Screen.width, Screen.height, 0f);
        GL.Begin(GL.TRIANGLES);
        foreach (var cut in cuts)
        {
            // 沿著切口取幾個點，往外延伸一點，畫一條粗細有變化的帶子
            const int N = 20;
            float len = claw ? H : W;
            for (int k = 0; k < N; k++)
            {
                float u0 = Mathf.Lerp(-0.15f, 1.15f, k / (float)N) * len, u1 = Mathf.Lerp(-0.15f, 1.15f, (k + 1) / (float)N) * len;
                Vector2 p0 = claw ? new Vector2(cut(Mathf.Clamp(u0, 0f, len)) + (u0 - Mathf.Clamp(u0, 0f, len)) * -0.42f, u0) : new Vector2(u0, cut(Mathf.Clamp(u0, 0f, len)));
                Vector2 p1 = claw ? new Vector2(cut(Mathf.Clamp(u1, 0f, len)) + (u1 - Mathf.Clamp(u1, 0f, len)) * -0.42f, u1) : new Vector2(u1, cut(Mathf.Clamp(u1, 0f, len)));
                Vector2 dir = (p1 - p0).normalized, n = new Vector2(-dir.y, dir.x);
                float mid = 1f - Mathf.Abs(k / (float)N - 0.5f) * 2f;
                float w = (claw ? 5f : 7f) * (0.3f + mid) * (0.6f + a * 0.6f);
                GL.Color(claw ? new Color(0.45f, 0.02f, 0.02f, a) : new Color(1f, 0.97f, 0.88f, a));
                Vector2 A = o + p0 + n * w, B = o + p1 + n * w, C = o + p1 - n * w, D = o + p0 - n * w;
                GL.TexCoord2(0, 0); GL.Vertex3(A.x, A.y, 0); GL.Vertex3(B.x, B.y, 0); GL.Vertex3(C.x, C.y, 0);
                GL.Vertex3(A.x, A.y, 0); GL.Vertex3(C.x, C.y, 0); GL.Vertex3(D.x, D.y, 0);
            }
        }
        GL.End();
        GL.PopMatrix();
    }

    // ---------------------------------------------------------------- 程式畫的紙、暗角

    /// <summary>宣紙：米白、淡淡的纖維、邊緣毛毛的（透明）</summary>
    static Texture2D Paper()
    {
        if (paperTex != null) return paperTex;
        const int w = 512, h = 308;
        paperTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        var px = new Color32[w * h];
        var rnd = new System.Random(11);
        var fibers = new float[w * h];
        for (int f = 0; f < 900; f++)
        {
            float x = (float)rnd.NextDouble() * w, y = (float)rnd.NextDouble() * h, ang = (float)rnd.NextDouble() * Mathf.PI;
            float len = 6f + (float)rnd.NextDouble() * 22f;
            for (float s = 0; s < len; s += 0.7f)
            {
                int xi = (int)(x + Mathf.Cos(ang) * s), yi = (int)(y + Mathf.Sin(ang) * s);
                if (xi >= 0 && xi < w && yi >= 0 && yi < h) fibers[yi * w + xi] = 1f;
            }
        }
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float n = Mathf.PerlinNoise(x * 0.02f, y * 0.02f) * 0.6f + Mathf.PerlinNoise(x * 0.11f, y * 0.11f) * 0.4f;
                Color c = new Color(0.95f, 0.92f, 0.84f) * (0.93f + 0.07f * n);
                c = Color.Lerp(c, new Color(0.86f, 0.82f, 0.72f), fibers[y * w + x] * 0.35f);
                // 毛邊：離邊緣越近越透明，邊界不規則
                float edge = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
                float ragged = 6f + Mathf.PerlinNoise(x * 0.07f + 3f, y * 0.07f) * 10f;
                c.a = Mathf.Clamp01((edge - ragged * 0.4f) / ragged);
                px[y * w + x] = c;
            }
        paperTex.SetPixels32(px);
        paperTex.Apply();
        return paperTex;
    }

    static Texture2D Vignette()
    {
        if (vignetteTex != null) return vignetteTex;
        const int S = 128;
        vignetteTex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        var px = new Color32[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float d = new Vector2((x + 0.5f) / S - 0.5f, (y + 0.5f) / S - 0.5f).magnitude / 0.707f;
                float a = Mathf.SmoothStep(0.35f, 1f, d);
                px[y * S + x] = new Color(1f, 1f, 1f, a);
            }
        vignetteTex.SetPixels32(px);
        vignetteTex.Apply();
        return vignetteTex;
    }
}
