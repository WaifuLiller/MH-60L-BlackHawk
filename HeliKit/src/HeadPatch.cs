using System.Collections.Generic; using System.Reflection; using System.Reflection.Emit;
using HarmonyLib; using UnityEngine;

namespace HeliKit
{
    /// <summary>Pass this class to Harmony.PatchAll. In our helicopter only: how far down the view turns, and a head tracker's lean, by our limits in place of the game's.</summary>
    internal static class HeadPatch
    {
        private static Vector3 lean; private static Quaternion turn; private static bool read, broken;

        [HarmonyPatch(typeof(CameraCockpitState), nameof(CameraCockpitState.UpdateState)), HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Reads(IEnumerable<CodeInstruction> code)
        {
            int n = 0, stops = 0; foreach (CodeInstruction c in code)
            {
                if (c.opcode == OpCodes.Ldc_R4 && c.operand is float f && f == HeadRoom.GamesDown) { stops++; yield return c; yield return new CodeInstruction(OpCodes.Ldarg_1); yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(HeadPatch), nameof(Lowest))); continue; }
                if (c.operand is MethodInfo m && m.DeclaringType == typeof(HeadTrackerManager) && m.Name == nameof(HeadTrackerManager.GetOffset)) { n++; c.opcode = OpCodes.Call; c.operand = AccessTools.Method(typeof(HeadPatch), nameof(Read)); } yield return c;
            }
            if (stops != 1) Heli.Log.LogWarning($"{Heli.Key}: the game stops the look down in {stops} places, expected one.");
            if (n != 1) { broken = true; Heli.Log.LogWarning($"{Heli.Key}: the game reads the head tracker in {n} places, expected one: its own limits for the head stay."); }
        }
        private static bool Ours(CameraStateManager cam) => !GunSeat.On && cam.followingUnit is Aircraft a && Heli.Is(a) && GameManager.IsLocalAircraft(a);
        private static float Lowest(float games, CameraStateManager cam) => Ours(cam) ? HeadRoom.LookDown : games;
        private static (Vector3 position, Quaternion rotation) Read(Vector3 at, Quaternion view) { (Vector3 position, Quaternion rotation) r = HeadTrackerManager.GetOffset(at, view); lean = r.position; turn = r.rotation; read = true; return r; }

        [HarmonyPatch(typeof(CameraCockpitState), nameof(CameraCockpitState.UpdateState)), HarmonyPrefix] private static void Before() => read = false;
        [HarmonyPatch(typeof(CameraCockpitState), nameof(CameraCockpitState.UpdateState)), HarmonyPostfix]
        private static void Widened(CameraStateManager cam)
        {
            if (!read || broken || !Ours(cam)) return;
            float round = turn.eulerAngles.y; if (round > 180f) round -= 360f; lean.x += Mathf.Lerp(0f, 0.2f, Mathf.Abs(round * 0.015f) - 0.5f) * Mathf.Sign(round);      // the game's own lean with the look
            cam.transform.localPosition = HeadRoom.Limit(lean);
        }
    }
}
