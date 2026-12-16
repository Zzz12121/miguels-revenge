using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// 複製出來的村民（田裡的農夫、空屋旁走動的村民）換裝：衣服換顏色、身材高矮胖瘦，才不會跟原本的村民長得一模一樣。
///   - 哪裡是衣服：Resources/VillagerLooks/（貼圖名稱）_Clothes.png，Art/JapaneseVillage/villager_clothes_masks.py 從模型的骨架權重算好的：
///     頭、脖子、手、腳的那幾塊（UV 島）不換；身體、手臂、腿上的布整塊換（一塊布不會換一半留斑點）；
///     看起來是皮膚（跟臉一樣的顏色）、白布（圍裙、內衣領）、很淺的布那幾塊不換。男村民另外要四種配色的貼圖不一樣的那幾塊才算衣服
///   - 換法：新顏色 × 原本的亮度 / 衣服的平均亮度（紋路、皺摺、陰影照舊）
///   - 什麼時候算：貼圖用 AsyncGPUReadback 讀回來、在背景執行緒算，算好了一幀換一張（1024 × 1024，壓成 DXT1）；
///     剛進村子的頭一兩秒還是原本的衣服。同一張貼圖 + 同一種顏色只算一次，原本的材質不動，換成複製出來的材質
///   - 沒有衣服遮罩的模型不換顏色（只改身材）
/// Spawn：複製村民的模型、換裝，生一個照表走動、能對話的村民（VillageFarm 的農夫、VillageHouseWalkers 都用它）。
/// </summary>
public static class VillagerLooks
{
    const int Size = 1024;
    const string MaskFolder = "VillagerLooks/";

    /// <summary>讀回來的貼圖 / 遮罩（Size × Size，sRGB 的值）</summary>
    sealed class Source
    {
        public Color32[] px;
        public bool failed;
        public readonly List<Job> waiting = new List<Job>();
    }

    /// <summary>一個材質換一種顏色：等貼圖、遮罩讀回來 → 背景算 → 主執行緒做成貼圖、材質，換到等著的 Renderer 上</summary>
    sealed class Job
    {
        public (Material, string) key;
        public Material material;
        public Texture2D texture;
        public Color clothes;
        public float strength;
        public Source tex, mask;
        public Task<Color32[]> task;
        public readonly List<(Renderer renderer, int slot)> targets = new List<(Renderer, int)>();
    }

    static readonly Dictionary<(Material, string), Material> cache = new Dictionary<(Material, string), Material>();
    static readonly Dictionary<(Material, string), Job> pending = new Dictionary<(Material, string), Job>();
    static readonly Dictionary<Texture, Source> sources = new Dictionary<Texture, Source>();
    static readonly Dictionary<string, Texture2D> masks = new Dictionary<string, Texture2D>();
    static Pump pump;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        cache.Clear();
        pending.Clear();
        sources.Clear();
        masks.Clear();
        pump = null;
    }

    /// <summary>
    /// 身材：整個人（root）高 height 倍、左右前後再寬 width 倍（胖瘦）。root 只有轉 y，左右前後放寬就是世界的水平方向
    /// （NpcRoutine 照 root 的 y 大小算步伐、彎腰的幅度，寬一點不影響）
    /// </summary>
    public static void Shape(Transform root, float height, float width)
    {
        if (root == null) return;
        root.localScale = Vector3.Scale(root.localScale, new Vector3(height * width, height, height * width));
    }

    /// <summary>
    /// 複製場景裡村民的模型（sources 依序找，第一個找得到的）生一個會照表走動、能對話的村民：衣服換成 clothes、身材 height / width，
    /// 加上碰撞、對話（MerchantNPC，不賣東西）、日常（NpcRoutine）、閒聊（VillageChatter）。
    /// guide / repeat 是沒有自己台詞的人的介紹和招呼；lines / choice 是有事要玩家幫忙的人自己的台詞和選項；tool 是做事拿的東西（鍬）
    /// </summary>
    public static MerchantNPC Spawn(Scene scene, string name, string[] sources, string speaker, NpcRoutine.Stop[] stops, float walkSpeed,
        Color clothes, float height, float width, string[] guide, string[] repeat,
        System.Func<string[]> lines = null, System.Func<DialogueChoice> choice = null, Transform tool = null, float strength = 1f)
    {
        GameObject src = null;
        Transform model = null;
        foreach (var s in sources)
        {
            src = GameObject.Find(s);
            model = src != null ? src.transform.Find("Model") : null;
            if (model != null) break;
        }
        if (model == null || stops == null || stops.Length == 0)
        {
            Debug.LogWarning($"[VillagerLooks] 找不到村民的模型，{speaker} 不出現");
            if (tool != null) Object.Destroy(tool.gameObject);
            return null;
        }
        var go = new GameObject(name);
        SceneManager.MoveGameObjectToScene(go, scene);
        go.transform.SetPositionAndRotation(stops[0].position, Quaternion.Euler(0f, stops[0].yaw, 0f));
        go.transform.localScale = src.transform.lossyScale;
        var m = Object.Instantiate(model.gameObject, go.transform, false);
        m.name = "Model";
        m.transform.SetLocalPositionAndRotation(model.localPosition, model.localRotation);
        m.transform.localScale = model.localScale;
        // 只留模型和 Animator：複製過來的村民行為（走路、拿東西）都拿掉；
        // 接動畫事件的 AnimationEventSink 留著（走路動畫裡有 OnFootstep，沒有人接 Console 會一直跳錯誤）
        foreach (var b in m.GetComponentsInChildren<MonoBehaviour>(true)) if (!(b is AnimationEventSink)) Object.Destroy(b);
        var anim = m.GetComponent<Animator>();
        if (anim != null)
        {
            anim.applyRootMotion = false;
            if (anim.GetComponent<AnimationEventSink>() == null) anim.gameObject.AddComponent<AnimationEventSink>();
        }
        Recolor(m, clothes, strength);
        Shape(go.transform, height, width);

        var capsule = go.AddComponent<CapsuleCollider>();
        capsule.center = new Vector3(0f, 0.9f, 0f);
        capsule.height = 1.8f;
        capsule.radius = 0.3f;
        var npc = go.AddComponent<MerchantNPC>();
        npc.speakerName = speaker;
        npc.sellsGoods = false;
        npc.facePlayerOnTalk = true;
        npc.interactRange = 3f;
        npc.guideLines = guide ?? new string[0];
        npc.repeatLines = repeat ?? new string[0];
        // 有自己台詞 / 選項（幫忙）的人先接好，VillageChatter 才會把閒聊接在後面
        npc.linesProvider = lines;
        npc.choiceProvider = choice;

        if (tool != null)
        {
            tool.SetParent(go.transform, true);
            tool.gameObject.SetActive(false);
        }
        var routine = go.AddComponent<NpcRoutine>();
        routine.stops = stops;
        routine.animator = anim;
        routine.tool = tool;
        routine.walkSpeed = walkSpeed;
        routine.yieldToOthers = true;   // 走在村裡、田裡會跟原本的村民擦身而過：讓路，不要穿過去
        VillageChatter.InstallOne(npc);   // 也有一套話題（村子的 Install 已經跑過的話它不會再裝到這些人身上）
        return npc;
    }


    /// <summary>
    /// model 底下所有 Renderer 的衣服換成 clothes 的顏色（clothes = 衣服整體的平均顏色；strength = 換多少，1 = 全換）。
    /// 背景算好才換上（第一次大約一兩秒）；同一種顏色算過的馬上換
    /// </summary>
    public static void Recolor(GameObject model, Color clothes, float strength = 1f)
    {
        // 沒有顯示卡（-nographics）讀不到貼圖：不換
        if (model == null || strength <= 0f || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
        string look = $"{ColorUtility.ToHtmlStringRGB(clothes)}|{strength:0.00}";
        foreach (var r in model.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
            var mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                if (m == null) continue;
                var key = (m, look);
                if (cache.TryGetValue(key, out var made) && made != null) { mats[i] = made; changed = true; continue; }
                if (pending.TryGetValue(key, out var job)) { job.targets.Add((r, i)); continue; }
                var tex = BaseMap(m);
                var mask = tex != null ? MaskFor(tex) : null;
                if (mask == null) continue;
                job = new Job { key = key, material = m, texture = tex, clothes = clothes, strength = strength };
                job.targets.Add((r, i));
                pending[key] = job;
                job.tex = Request(tex, job);
                job.mask = Request(mask, job);
                TryStart(job);
                if (pump == null)
                {
                    var go = new GameObject("VillagerLooks") { hideFlags = HideFlags.HideInHierarchy };
                    Object.DontDestroyOnLoad(go);
                    pump = go.AddComponent<Pump>();
                }
            }
            if (changed) r.sharedMaterials = mats;
        }
    }

    static Texture2D BaseMap(Material m)
    {
        if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") is Texture2D t) return t;
        return m.HasProperty("_MainTex") ? m.mainTexture as Texture2D : null;
    }

    /// <summary>貼圖的衣服遮罩：T_JV_VillagerWoman_Base → T_JV_VillagerWoman_Clothes；男村民的四種配色（T_JV_Villager_Base_Brown……）共用 T_JV_Villager_Clothes</summary>
    static Texture2D MaskFor(Texture2D tex)
    {
        if (masks.TryGetValue(tex.name, out var hit)) return hit;
        Texture2D mask = null;
        string n = tex.name;
        int i = n.IndexOf("_Base");
        if (i > 0) mask = Resources.Load<Texture2D>(MaskFolder + n.Substring(0, i) + "_Clothes");
        masks[tex.name] = mask;
        return mask;
    }

    /// <summary>把貼圖畫到 Size × Size 的 RenderTexture 再讀回來（原本的貼圖不能讀也可以）；有 AsyncGPUReadback 就不卡主執行緒</summary>
    static Source Request(Texture t, Job job)
    {
        if (sources.TryGetValue(t, out var src))
        {
            if (src.px == null && !src.failed) src.waiting.Add(job);
            return src;
        }
        src = new Source();
        sources[t] = src;
        src.waiting.Add(job);
        var rt = RenderTexture.GetTemporary(Size, Size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(t, rt);
        if (SystemInfo.supportsAsyncGPUReadback)
        {
            AsyncGPUReadback.Request(rt, 0, TextureFormat.RGBA32, req =>
            {
                RenderTexture.ReleaseTemporary(rt);
                if (req.hasError) src.failed = true;
                else src.px = req.GetData<Color32>().ToArray();
                Ready(src);
            });
        }
        else
        {
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var copy = new Texture2D(Size, Size, TextureFormat.RGBA32, false, false);
            copy.ReadPixels(new Rect(0, 0, Size, Size), 0, 0, false);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            src.px = copy.GetPixels32();
            Object.Destroy(copy);
            Ready(src);
        }
        return src;
    }

    static void Ready(Source src)
    {
        var list = src.waiting.ToArray();
        src.waiting.Clear();
        foreach (var job in list) TryStart(job);
    }

    static void TryStart(Job job)
    {
        if (job.task != null) return;
        if (job.tex.failed || job.mask.failed) { pending.Remove(job.key); return; }
        if (job.tex.px == null || job.mask.px == null) return;
        Color32[] a = job.tex.px, m = job.mask.px;
        Color c = job.clothes;
        float s = job.strength;
        job.task = Task.Run(() => Paint(a, m, c, s));
    }

    /// <summary>
    /// 換好顏色的像素（背景執行緒跑，只碰陣列）：衣服（遮罩的 r）換成 clothes × 原本的亮度 / 衣服的平均亮度，紋路、陰影留著
    /// </summary>
    static Color32[] Paint(Color32[] a, Color32[] mask, Color clothes, float strength)
    {
        int n = Mathf.Min(a.Length, mask.Length);
        var lum = new float[n];
        double lumSum = 0, weightSum = 0;
        for (int i = 0; i < n; i++)
        {
            var p = a[i];
            float l = (.299f * p.r + .587f * p.g + .114f * p.b) / 255f;
            float w = mask[i].r / 255f;
            lum[i] = l;
            lumSum += l * w;
            weightSum += w;
        }
        var output = new Color32[n];
        float mean = weightSum > 1 ? Mathf.Max(.02f, (float)(lumSum / weightSum)) : 1f;
        for (int i = 0; i < n; i++)
        {
            var p = a[i];
            float w = mask[i].r / 255f * strength;
            if (w <= 0f) { output[i] = new Color32(p.r, p.g, p.b, 255); continue; }
            float k = lum[i] / mean;
            float nr = Mathf.Clamp01(clothes.r * k), ng = Mathf.Clamp01(clothes.g * k), nb = Mathf.Clamp01(clothes.b * k);
            output[i] = new Color32(
                (byte)(Mathf.Lerp(p.r / 255f, nr, w) * 255f + .5f),
                (byte)(Mathf.Lerp(p.g / 255f, ng, w) * 255f + .5f),
                (byte)(Mathf.Lerp(p.b / 255f, nb, w) * 255f + .5f),
                255);
        }
        return output;
    }

    /// <summary>算好的做成貼圖、材質（壓成 DXT1），換到等著的 Renderer 上（還是原本材質的那一格才換）</summary>
    static void Finish(Job job)
    {
        pending.Remove(job.key);
        if (job.task.IsFaulted || job.task.Result == null)
        {
            Debug.LogWarning($"[VillagerLooks] {job.material.name} 換色失敗：{job.task.Exception?.GetBaseException().Message}");
            return;
        }
        string tag = ColorUtility.ToHtmlStringRGB(job.clothes);
        var made = new Texture2D(Size, Size, TextureFormat.RGB24, true, false)
        {
            name = $"{job.texture.name}_{tag}",
            wrapMode = job.texture.wrapMode,
            filterMode = job.texture.filterMode,
            anisoLevel = job.texture.anisoLevel,
        };
        made.SetPixels32(job.task.Result);
        made.Apply(true, false);
        made.Compress(false);   // 壓成 DXT1（1024 × 1024 含 mipmap 從 4 MB 變 0.7 MB）
        made.Apply(false, true);
        var nm = new Material(job.material) { name = $"{job.material.name}_{tag}" };
        if (nm.HasProperty("_BaseMap")) nm.SetTexture("_BaseMap", made);
        if (nm.HasProperty("_MainTex")) nm.SetTexture("_MainTex", made);
        cache[job.key] = nm;
        foreach (var (r, slot) in job.targets)
        {
            if (r == null) continue;
            var mats = r.sharedMaterials;
            if (slot >= mats.Length || mats[slot] != job.material) continue;
            mats[slot] = nm;
            r.sharedMaterials = mats;
        }
    }

    /// <summary>每幀把一個算好的換上去（一次全換會卡一下）；全部做完把讀回來的像素丟掉</summary>
    sealed class Pump : MonoBehaviour
    {
        readonly List<Job> ready = new List<Job>();

        void Update()
        {
            if (pending.Count == 0)
            {
                if (sources.Count > 0) sources.Clear();
                return;
            }
            ready.Clear();
            foreach (var job in pending.Values) if (job.task != null && job.task.IsCompleted) { ready.Add(job); break; }
            foreach (var job in ready) Finish(job);
        }
    }
}
