using UnityEngine;
using UnityEngine.InputSystem;

#if UNITY_EDITOR
/// <summary>
/// 測試用（只在 Unity 編輯器裡有效，打包出去的遊戲沒有）：任何場景連按兩下 L，馬上拿到弓箭技能、換成弓、箭補滿。
/// 跟劇情裡埋伏弓箭手投降給弓（AmbushArcher）呼叫同一個 PlayerLoadout.GrantBow，之後用法完全一樣：
/// 切換武器鍵在刀 / 弓之間切換、按住格擋鍵瞄準、攻擊鍵射箭，箭射完換小刀、撿回箭換回弓。
/// 自己掛在一個跨場景的物件上，不用放進場景。
/// 注意：道場那幅畫附近（InkboundTownEntranceBridge）連按兩下 L 也會把畫叫出來，兩個會同時發生。
/// </summary>
public sealed class BowDebugGrant : MonoBehaviour
{
    const float DoubleTap = .45f;
    float lastL = float.NegativeInfinity;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (FindAnyObjectByType<BowDebugGrant>() != null) return;
        var go = new GameObject("[Debug] Bow Grant (double-tap L)");
        DontDestroyOnLoad(go);
        go.AddComponent<BowDebugGrant>();
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null || !kb.lKey.wasPressedThisFrame || GameUI.OverlayOpen) return;
        float now = Time.unscaledTime;
        if (now - lastL > DoubleTap) { lastL = now; return; }
        lastL = float.NegativeInfinity;
        var player = PlayerHealth.Find();
        if (player == null || player.IsDead || PlayerLoadout.Instance == null) return;
        PlayerLoadout.GrantBow();
        Debug.Log("[BowDebugGrant] 雙擊 L：給予弓箭、箭補滿");
    }
}
#endif
