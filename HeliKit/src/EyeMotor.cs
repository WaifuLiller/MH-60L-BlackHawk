using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// Turns the camera under the nose to what is locked, as the game's picture from it does: one target, or the middle of several. Only its looks; the picture and the weapons are the game's own business.
    /// While it follows something its view holds still in the world, however the helicopter moves under it, as the real ones do; without a target it goes back to looking ahead and stays with the nose.
    /// </summary>
    internal sealed class EyeMotor : MonoBehaviour
    {
        public Aircraft Craft; public AeroPart Nose; public Transform Still, Yaw, Tip; public float Down, Up, Rest; public Vector3 Hinge;

        private static readonly int toNose = Shader.PropertyToID("_ToNose");
        private readonly EyeAim aim = new EyeAim(); private Renderer[] glass; private MaterialPropertyBlock block; private Vector3 look, last; private float since; private bool follows, told, set;

        private void LateUpdate()
        {
            if (Craft == null || Still == null || Craft.disabled || Nose == null || Nose.IsDetached()) return;
            aim.Down = Down; aim.Up = Up; if (!set) { set = true; aim.Lift = Rest; } bool sees = Target(out Vector3 to);
            // A lock that goes for a moment, or changes from one to the next: it keeps looking where the last one was, and only then goes home.
            if (sees) { last = to; since = 0f; } else if (follows && (since += Time.deltaTime) < 1f) { sees = true; to = last; }
            if (sees)
            {
                Vector3 way = Still.InverseTransformDirection(to); EyeAim.Angles(way.x, way.y, way.z, aim.Yaw, out float yaw, out float lift);
                if (follows) { Vector3 held = Still.InverseTransformDirection(look); EyeAim.Angles(held.x, held.y, held.z, aim.Yaw, out float y, out float l); aim.Hold(y, l, yaw, lift, Time.deltaTime); } else aim.Step(yaw, lift, Time.deltaTime);
            }
            else if (!follows && told && aim.At(0f, Rest)) return;
            else aim.Step(0f, Rest, Time.deltaTime);
            follows = sees; Yaw.localRotation = Quaternion.AngleAxis(aim.Yaw, Vector3.up); Quaternion tips = Quaternion.AngleAxis(Rest - aim.Lift, Vector3.right); Tip.localRotation = tips; Tip.localPosition = Hinge - tips * Hinge; look = Tip.parent.TransformDirection(Quaternion.AngleAxis(-aim.Lift, Vector3.right) * Vector3.forward); Tell();
        }

        /// <summary>Which way the target is; the place is the one our side knows of, as in the game's own picture.</summary>
        private bool Target(out Vector3 to)
        {
            to = Vector3.zero; List<Unit> list = Craft.weaponManager != null ? Craft.weaponManager.GetTargetList() : null; if (list == null || list.Count == 0) return false;
            Vector3 low = Vector3.one * float.MaxValue, high = -low; int n = 0;
            foreach (Unit u in list)
            {
                if (u == null || u.disabled && list.Count > 1) continue; Vector3 at = Craft.NetworkHQ != null && Craft.NetworkHQ.GetTrackingData(u.persistentID) is TrackingInfo known ? known.GetPosition().ToLocalPosition() : u.transform.position;
                low = Vector3.Min(low, at); high = Vector3.Max(high, at); n++;
            }
            if (n == 0) return false; to = (low + high) * 0.5f - Still.position; return to.sqrMagnitude > 1f;
        }

        /// <summary>The nose above is mirrored in the windows and does not turn with them (Optic.shader).</summary>
        private void Tell()
        {
            told = true; if (glass == null) { glass = Tip.GetComponentsInChildren<Renderer>(true).Where(r => r.sharedMaterials.Any(m => m != null && m.HasProperty("_ToHead"))).ToArray(); block = new MaterialPropertyBlock(); }
            Matrix4x4 turn = Matrix4x4.Rotate(Yaw.localRotation) * Matrix4x4.TRS(Tip.localPosition, Tip.localRotation, Vector3.one); foreach (Renderer r in glass) if (r != null) { r.GetPropertyBlock(block); block.SetMatrix(toNose, turn); r.SetPropertyBlock(block); }
        }
    }
}
