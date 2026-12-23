using XmasNostr.Model;

namespace XmasNostr.View.Karateka;

/// <summary>
/// 空手家のボーン。ボーン名（spine_01 など）との対応 BoneIdNames は生成される。
/// 左右の対は必ず L, R の順に並べる（L + 1 が R になることを使う）。
/// </summary>
[SnakeCaseNames]
public enum BoneId
{
    Pelvis, Spine01, Spine02, Spine03, Neck01, Head,
    ClavicleL, ClavicleR, UpperarmL, UpperarmR, LowerarmL, LowerarmR, HandL, HandR,
    ThighL, ThighR, CalfL, CalfR, FootL, FootR, BallL, BallR,
    Index01L, Index01R, Index02L, Index02R, Index03L, Index03R,
    Middle01L, Middle01R, Middle02L, Middle02R, Middle03L, Middle03R,
    Ring01L, Ring01R, Ring02L, Ring02R, Ring03L, Ring03R,
    Pinky01L, Pinky01R, Pinky02L, Pinky02R, Pinky03L, Pinky03R,
    Thumb01L, Thumb01R, Thumb02L, Thumb02R, Thumb03L, Thumb03R,
}
