using UnityEngine;
using Form = PlayerInkArts.Form;
using static InkGesture;

public partial class ThirdPersonCamera
{
    PlayerInkArts framedArt;
    Vector3 artAngle, artPivot;
    float artFov;

    // The animation's 60 authored intervals are shared with the hands and hit sweeps.
    // The camera can carry its momentum through the branching cut and a roll cancel.
    static void SwordShot(Form move, float f, out Vector3 angle, out Vector3 offset, out float fov)
    {
        // offset.z is the change in follow distance. Positive pitch lifts the camera.
        if (move is Form.Dash or Form.Return)
        {
            bool turn = move == Form.Return;
            float sign = turn ? -1f : 1f;
            float load = Pulse(f, 0, 8, 9, 18);
            float pass = Pulse(f, 7, 19, 24, 40);
            float trail = Pulse(f, 18, 33, 37, 59);
            angle = new Vector3(-4.1f * load - 1.7f * pass + 2.2f * trail,
                sign * (4.6f * load + 3.5f * pass - 3.7f * trail),
                sign * (2.4f * load - 3.65f * pass + 1.12f * trail));
            offset = new Vector3(sign * (.27f * load - .213f * trail),
                -.118f * load + .095f * trail, -.763f * load + .292f * pass - .361f * trail);
            fov = -2.1f * load + (turn ? 4.81f : 7.17f) * pass - 1.58f * trail;
        }
        else if (move == Form.Lotus)
        {
            float draw = Pulse(f, 0, 10, 12, 24);
            float orbit = Pulse(f, 9, 23, 29, 42);
            float loose = Pulse(f, 31, 41, 44, 60);
            angle = new Vector3(-2.7f * draw + 9.81f * orbit + 2.43f * loose,
                -4.8f * draw + 6.27f * orbit - 2.71f * loose,
                -1.41f * draw + 2.54f * orbit - 1.64f * loose);
            offset = new Vector3(-.228f * draw + .314f * orbit, .145f * loose,
                -.656f * draw + .814f * orbit - .287f * loose);
            fov = -2.41f * draw + 4.71f * orbit + 1.26f * loose;
        }
        else
        {
            float hoist = Pulse(f, 0, 25, 32, 39);
            float hold = Pulse(f, 19, 31, 33, 38);
            float strike = Pulse(f, 33, 38.4f, 40, 50);
            float crest = Pulse(f, 38, 45, 47, 60);
            angle = new Vector3(-8.24f * hoist - 1.03f * hold + 6.71f * strike + 3.32f * crest,
                6.97f * hoist - 3.24f * strike - 2.19f * crest,
                2.82f * hoist + .53f * hold - 3.71f * strike);
            offset = new Vector3(.338f * hoist - .17f * strike, .412f * hoist - .184f * strike,
                -.984f * hoist - .172f * hold + .511f * strike + .153f * crest);
            fov = -3.71f * hoist - 1.12f * hold + 7.32f * strike + .78f * crest;
        }
    }

    void FrameSwordArt(ref Vector3 pivot, ref float dist, ref float viewPitch, ref float viewYaw, ref float fov)
    {
        bool playing = targetMotor && targetMotor.SwordFootwork;
        if (!playing && artAngle == Vector3.zero && artPivot == Vector3.zero && artFov == 0f) return;
        if (playing && (!framedArt || framedArt.transform != target))
            framedArt = target.GetComponent<PlayerInkArts>();
        Vector3 angle = default, offset = default;
        float field = 0f;
        bool valid = playing && framedArt && framedArt.Playing && targetMotor.inputEnabled;
        if (valid) SwordShot(framedArt.Motion, framedArt.Frame, out angle, out offset, out field);
        float blend = Mathf.Clamp01(cameraShakeIntensity) * (1f - aimBlend);
        if (InkboundFinale.InSequence || !targetMotor || !targetMotor.inputEnabled || targetMotor.LockedOutsideSwordArt) blend = 0f;
        float ease = blend <= .0001f ? 1f : 1f - Mathf.Exp(-Time.deltaTime * (valid ? 34f : 24f));
        // Don't feed temporary framing back into aim, input, the player's zoom or lock-on.
        artAngle = Vector3.Lerp(artAngle, angle * blend, ease);
        artPivot = Vector3.Lerp(artPivot, offset * blend, ease);
        artFov = Mathf.Lerp(artFov, field * blend, ease);
        if (!valid && artAngle.sqrMagnitude < .0001f && artPivot.sqrMagnitude < .0001f && Mathf.Abs(artFov) < .01f)
        {
            artAngle = artPivot = Vector3.zero;
            artFov = 0;
        }

        float room = 1f - interiorFraming * .77f;
        float scale = room * Mathf.InverseLerp(.61f, 4.8f, dist);
        float manual = Mathf.Lerp(.18f, 1f, Mathf.InverseLerp(0, .32f, Time.unscaledTime - lastManualLook));
        float arc = scale * manual * (LockedTarget ? .72f : 1f);
        if (impactImpulse) impactImpulse.Bank = artAngle.z * room;
        fov += artFov * Mathf.Lerp(.65f, 1f, room);
        if (scale <= 0 || artAngle == Vector3.zero && artPivot == Vector3.zero) return;

        viewYaw += artAngle.y * arc;
        viewPitch = Mathf.Clamp(viewPitch + artAngle.x * arc, minPitch, maxPitch);
        Vector3 delta = (Quaternion.Euler(0f, viewYaw, 0f) * Vector3.right * artPivot.x +
            Vector3.up * artPivot.y) * scale;
        pivot = ClampPivot(pivot + delta);
        dist = Mathf.Max(.6f, dist + artPivot.z * scale);
        if (lowAngleFraming && viewPitch < 0f)
        {
            float clearance = pivot.y - (target.position.y + FeetOffset() + minCameraHeight);
            float drop = Mathf.Sin(-viewPitch * Mathf.Deg2Rad);
            if (drop > .01f) dist = Mathf.Min(dist, Mathf.Max(.6f, clearance / drop));
        }
    }
}
