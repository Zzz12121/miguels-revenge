using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

/// <summary>
/// 貓娘的頭髮、尾巴用 Dynamic Bone 晃動。PlayerLoadout 開場時掛上，不用改 Prefab：
///   - 頭髮：SB_HairBack / SB_HairL / SB_HairR 三串（PlayerSpringBoneInstaller 加的骨頭）。原本由隊友的 SpringBoneSystem 晃，
///           這裡把它的 SB_Hair 設定拿掉、重建（裙子照舊給它管），頭髮改給 Dynamic Bone，不會兩套一起算
///   - 尾巴：Tail_01 ~ Tail_07。PlayerTailAnimator 照舊擺出貓尾巴的姿勢（左右甩、捲尾巴、拍地），
///           Dynamic Bone 在它之後把那個姿勢當目標加上慣性：跑、轉身、跳的時候會甩、會晃
///   - 身體的碰撞（頭、胸、腰、兩條大腿）：頭髮不會穿進頭和肩膀，尾巴不會穿進腿
///
/// Dynamic Bone 是 Asset Store 的付費套件，repo 是公開的，所以不放進 git（.gitignore 的 Assets/DynamicBone/）：
/// 要晃動的人自己把套件匯入到 Assets/DynamicBone（或任何地方都可以）。這裡用反射找 DynamicBone 這個類別，
/// 沒有匯入也能編譯，只是頭髮、尾巴照原本的樣子（頭髮給 SpringBoneSystem、尾巴只有 PlayerTailAnimator）。
/// Dynamic Bone 元件本身關著，由這裡在 DefaultExecutionOrder(32500)（所有擺姿勢的程式之後）呼叫它的 Update / LateUpdate，
/// 不用改套件的程式。換場景、復活、被傳送（一幀移動太遠）時重設，不會甩一大下。
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(32500)] // PlayerTailAnimator（10000）、FinisherForm / PlayerLoadout（31100 ~ 32000）擺完姿勢之後
public sealed class PlayerDynamicBones : MonoBehaviour
{
    [Header("頭髮")]
    [Range(0f, 1f)] public float hairDamping = 0.12f;
    [Range(0f, 1f)] public float hairElasticity = 0.06f;
    [Range(0f, 1f)] public float hairStiffness = 0.25f;
    [Range(0f, 1f)] public float hairInert = 0.2f;

    [Header("尾巴")]
    [Range(0f, 1f)] public float tailDamping = 0.18f;
    [Range(0f, 1f)] public float tailElasticity = 0.05f;
    [Range(0f, 1f)] public float tailStiffness = 0.12f;
    [Range(0f, 1f)] public float tailInert = 0.35f;

    [Tooltip("一幀內移動超過這個距離（公尺）就當作傳送：重設頭髮、尾巴")]
    public float teleportDistance = 2f;

    // 模型身高約 1.0 單位時，髖部到頭的距離（跟 SpringBoneSystem.hipsToHead 一樣，貓戰士 0.277）
    const float HipsToHead = 0.277f;
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    static readonly Type DbType = FindType("DynamicBone");
    static readonly Type ColliderType = FindType("DynamicBoneCollider");
    static readonly Type ColliderBaseType = FindType("DynamicBoneColliderBase");
    static readonly MethodInfo DbUpdate = Method("Update"), DbLateUpdate = Method("LateUpdate"),
                               DbSetup = Method("SetupParticles"), DbReset = Method("ResetParticlesPosition");

    /// <summary>有沒有匯入 Dynamic Bone</summary>
    public static bool Available => DbType != null && ColliderType != null && ColliderBaseType != null
                                    && DbUpdate != null && DbLateUpdate != null && DbSetup != null;

    readonly List<Component> bones = new List<Component>();
    Vector3 lastPosition;
    bool built, failed;

    static Type FindType(string name)
    {
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            var t = asm.GetType(name, false);
            if (t != null && typeof(MonoBehaviour).IsAssignableFrom(t)) return t;
        }
        return null;
    }

    static MethodInfo Method(string name) => DbType?.GetMethod(name, Any, null, Type.EmptyTypes, null);

    static void Set(object target, string field, object value)
    {
        var f = target.GetType().GetField(field, Any);
        if (f == null) return;
        if (f.FieldType.IsEnum && value is string s) value = Enum.Parse(f.FieldType, s);
        f.SetValue(target, value);
    }

    void Start() => Build();

    void Build()
    {
        if (built || failed) return;
        if (!Available) { failed = true; return; }   // 沒匯入 Dynamic Bone：維持原本的樣子
        var animator = FindAnimator();
        if (animator == null || !animator.isHuman) return;
        Transform visual = animator.transform;
        var map = new Dictionary<string, Transform>();
        foreach (var t in visual.GetComponentsInChildren<Transform>(true)) if (!map.ContainsKey(t.name)) map[t.name] = t;

        var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        var head = animator.GetBoneTransform(HumanBodyBones.Head);
        if (hips == null || head == null) return;
        // 模型 1 單位是幾公尺：碰撞、粗細都照這個換算
        float unit = Mathf.Max(0.01f, Vector3.Distance(hips.position, head.position) / HipsToHead);

        var colliders = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(ColliderBaseType));
        void Sphere(Transform bone, Transform toward, float t, float radius)
        {
            if (bone == null) return;
            var go = new GameObject("DB_Collider");
            go.transform.SetParent(bone, false);
            if (toward != null) go.transform.position = Vector3.Lerp(bone.position, toward.position, t);
            var c = go.AddComponent(ColliderType);
            Set(c, "m_Radius", radius * unit / Mathf.Max(1e-4f, Mathf.Abs(go.transform.lossyScale.x)));
            colliders.Add(c);
        }
        Sphere(head, null, 0f, 0.07f);
        Sphere(animator.GetBoneTransform(HumanBodyBones.UpperChest) ?? animator.GetBoneTransform(HumanBodyBones.Chest), null, 0f, 0.085f);
        Sphere(hips, null, 0f, 0.09f);
        Sphere(animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg), animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg), 0.5f, 0.06f);
        Sphere(animator.GetBoneTransform(HumanBodyBones.RightUpperLeg), animator.GetBoneTransform(HumanBodyBones.RightLowerLeg), 0.5f, 0.06f);

        float scale = Mathf.Max(1e-4f, Mathf.Abs(visual.lossyScale.x));

        // 頭髮：先從 SpringBoneSystem 拿掉（只留裙子、袖子給它），再交給 Dynamic Bone
        var hairRoots = new List<Transform>();
        foreach (var n in new[] { "SB_HairBack_1", "SB_HairL_1", "SB_HairR_1" })
            if (map.TryGetValue(n, out var b)) hairRoots.Add(b);
        if (hairRoots.Count > 0)
        {
            foreach (var spring in visual.GetComponentsInChildren<SpringBoneSystem>(true))
            {
                if (spring.settings == null) continue;
                var keep = new List<SpringBoneSystem.ChainSettings>();
                foreach (var s in spring.settings) if (s != null && s.namePrefix != "SB_Hair") keep.Add(s);
                if (keep.Count == spring.settings.Length) continue;
                spring.settings = keep.ToArray();
                spring.Build();
            }
            Add(visual.gameObject, hairRoots, hairDamping, hairElasticity, hairStiffness, hairInert,
                0.012f * unit / scale, new Vector3(0f, -0.004f, 0f) * unit / scale, colliders);
        }

        // 尾巴：Tail_01 往下整串（PlayerTailAnimator 先擺姿勢，這裡加慣性）
        if (map.TryGetValue("Tail_01", out var tailRoot))
            Add(visual.gameObject, new List<Transform> { tailRoot }, tailDamping, tailElasticity, tailStiffness, tailInert,
                0.02f * unit / scale, new Vector3(0f, -0.002f, 0f) * unit / scale, colliders);

        lastPosition = transform.position;
        built = bones.Count > 0;
    }

    void Add(GameObject host, List<Transform> roots, float damping, float elasticity, float stiffness, float inert,
             float radius, Vector3 gravity, IList colliders)
    {
        var db = host.AddComponent(DbType);
        // 元件關著：Unity 不會自己呼叫它，由這裡在所有姿勢擺完之後呼叫（不用改套件的執行順序）
        ((Behaviour)db).enabled = false;
        Set(db, "m_Roots", roots);
        Set(db, "m_UpdateMode", "Default");
        Set(db, "m_Multithread", false);
        Set(db, "m_Damping", damping);
        Set(db, "m_Elasticity", elasticity);
        Set(db, "m_Stiffness", stiffness);
        Set(db, "m_Inert", inert);
        Set(db, "m_Radius", radius);
        Set(db, "m_Gravity", gravity);
        var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(ColliderBaseType));
        foreach (var c in colliders) list.Add(c);
        Set(db, "m_Colliders", list);
        DbSetup.Invoke(db, null);
        bones.Add(db);
    }

    Animator FindAnimator()
    {
        var presenter = GetComponentInChildren<PlayerWeaponPresenter>(true);
        var a = presenter != null ? presenter.GetComponentInChildren<Animator>(true) : null;
        if (a == null) a = GetComponentInChildren<Animator>(true);
        return a;
    }

    void Update()
    {
        if (!built) return;
        foreach (var db in bones) if (db != null) DbUpdate.Invoke(db, null);   // 把骨頭放回原本的姿勢、記下這一幀要算
    }

    void LateUpdate()
    {
        if (!built) { Build(); return; }
        // 傳送 / 復活 / 換場景後一下子移動很遠：重設，不要甩一大下
        if ((transform.position - lastPosition).sqrMagnitude > teleportDistance * teleportDistance && DbReset != null)
            foreach (var db in bones) if (db != null) DbReset.Invoke(db, null);
        lastPosition = transform.position;
        foreach (var db in bones) if (db != null) DbLateUpdate.Invoke(db, null);
    }
}
