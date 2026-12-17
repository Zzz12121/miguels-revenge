using UnityEngine;

/// <summary>
/// 百足駭骨的「骨灰墨」：焦黑墨＋骨灰白霧＋暗紅墨＋HDR 餘燼紅（預設配色寫在 InkSpatter）。
/// 用法：SkeletonCentipedeAshInk.For(boss)，每隻百足一支筆，獨立物件（分身被刪掉後骨灰仍會飄完）。
/// </summary>
public sealed class SkeletonCentipedeAshInk : InkSpatter
{
    public static SkeletonCentipedeAshInk For(Component owner) => For<SkeletonCentipedeAshInk>(owner);
}
