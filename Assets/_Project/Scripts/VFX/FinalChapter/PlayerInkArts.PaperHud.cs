using UnityEngine;

/// <summary>
/// 技能 2~4 那一排：跟右下角的道具格、無名卷軸同一套破紙（GameUI.PaperPanel）。
/// 每一格 = 按鍵框 + 技能印記 + 墨色的名字（冷卻中是秒數），底下一筆技能顏色的墨：冷卻中 / 回斬 = 進度，可以放 = 技能條要花的格數。
/// 放不出來時那一格換成朱紅的布閃一下；技能條不夠 / 冷卻中整格淡掉。
/// 跟其他角落 HUD 一起照螢幕大小放大（GameUI.Hud），放在武器招式的圓下面、任務框（y = 150）上面。
/// PaperHud 關掉 = 回到原本的黑底印記列（PlayerInkArts.Hud.cs）。
/// </summary>
public sealed partial class PlayerInkArts
{
    /// <summary>開 = 破紙樣式（跟道具格、卷軸一樣）；關 = 原本的黑底印記列</summary>
    public static bool PaperHud = true;

    /// <summary>布上的技能顏色：原本的淡青、淡紫、淡金壓深，牛皮紙上才看得到</summary>
    static readonly Color[] paperInk = { new(.08f, .4f, .4f), new(.36f, .22f, .55f), new(.6f, .36f, .06f) };

    void DrawPaperHud()
    {
        using var hud = GameUI.Hud();
        const float h = 32f, gap = 10f, left = 20f;
        float moves = MoveCooldownHud.ScreenBottom / GameUI.HudScale;
        float y = range ? 50f : Mathf.Max(moves, 86f) + 6f;
        float keyW = 26f;
        for (int i = 0; i < 3; i++) keyW = Mathf.Max(keyW, GameUI.KeyCap.CalcSize(new GUIContent(keys[i])).x + 10f);
        float w = keyW + 108f;
        var sheet = InkKeyGuide.Sheet;
        Color oldColor = GUI.color, oldContent = GUI.contentColor;
        int depth = GUI.depth;
        GUI.depth = -52;
        for (int i = 0; i < 3; i++)
        {
            var which = order[i];
            var form = Forms[(int)which];
            bool again = i == 0 && Returning;
            float cd = again || range ? 0 : Remaining(which);
            bool lit = again || cd == 0 && (range || SkillGauge.Value + .001f >= form.cost * .1f);
            bool flashing = refused == which && Time.unscaledTime - refusedAt < .38f;
            float a = lit || flashing ? 1f : .55f;
            var r = new Rect(left + i * (w + gap), y, w, h);
            using (GameUI.PaperPanel(r, flashing))
            {
                bool onPaper = GameUI.OnPaperNow;
                if (onPaper) GUI.contentColor = Color.white;   // 顏色自己給
                Color tone = onPaper ? paperInk[i] : paper[i];
                Color text = onPaper ? MenuSkin.Ink : Color.white;
                GameUI.Key(new Rect(r.x + 8f, r.y + 5f, keyW, 22f), keys[i], a);
                if (sheet)
                {
                    GUI.color = new Color(tone.r, tone.g, tone.b, a);
                    GUI.DrawTextureWithTexCoords(new Rect(r.x + keyW + 13f, r.y + 5f, 22f, 22f), sheet, new Rect((again ? 3 : i) * .25f, 0, .25f, .5f));
                }
                string label = again ? "回斬" : form.title;
                if (cd > 0)
                {
                    int tick = Mathf.CeilToInt(cd * 10);
                    if (tick != lastTick[i] || seconds[i] == null) { lastTick[i] = tick; seconds[i] = (tick * .1f).ToString("0.0") + "s"; }
                    label = seconds[i];
                }
                GUI.color = new Color(text.r, text.g, text.b, a);
                float tx = r.x + keyW + 40f, tw = r.xMax - 8f - tx;
                GameUI.HudLabel(new Rect(tx, r.y, tw, h - 6f), label, GameUI.Small);
                // 底下一筆：冷卻 / 回斬的進度，或技能條要花幾格（夠的格子是技能色，不夠的淡淡的）
                float by = r.yMax - 8f;
                if (again || cd > 0)
                {
                    float fraction = again ? Mathf.InverseLerp(53, 31, Frame) : 1 - cd / form.cooldown;
                    GUI.color = new Color(tone.r, tone.g, tone.b, .18f);
                    GUI.DrawTexture(new Rect(tx, by, tw, 3f), Texture2D.whiteTexture);
                    GUI.color = new Color(tone.r, tone.g, tone.b, .95f);
                    GUI.DrawTexture(new Rect(tx, by, tw * Mathf.Clamp01(fraction), 3f), Texture2D.whiteTexture);
                }
                else
                    for (int j = 0; j < form.cost; j++)
                    {
                        bool have = range || SkillGauge.Value * 10 + .01f >= j + 1;
                        GUI.color = have ? new Color(tone.r, tone.g, tone.b, .95f) : new Color(tone.r, tone.g, tone.b, .22f);
                        GUI.DrawTexture(new Rect(tx + j * tw * .1f, by, tw * .1f - 1.5f, 3f), Texture2D.whiteTexture);
                    }
            }
            GUI.contentColor = oldContent;
        }
        GUI.depth = depth;
        GUI.color = oldColor;
    }
}
