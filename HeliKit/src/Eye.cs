using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HeliKit
{
    internal static partial class Dress
    {
        /// <summary>
        /// The camera under the nose, if it is to turn: what turns sideways only (its housing), what tips in it as well (the ball with its windows), all with their origin on the upright axis; where the other axis crosses it, how far below level it looks as modelled, and how far down and up it may look.
        /// </summary>
        internal static (string[] Turns, string[] Tips, Vector3 Hinge, float Dips, float Down, float Up)? Eye;

        private static void EyeRiders(Aircraft craft)
        {
            if (Eye == null) return; var e = Eye.Value; var has = new HashSet<string>(Model.Pieces.Select(p => Plain(p.Name))); string[] gone = e.Turns.Concat(e.Tips).Where(n => !has.Contains(n)).ToArray();
            if (gone.Length > 0) { Heli.Log.LogWarning($"{Heli.Key}: the model has no {string.Join(", ", gone)}, the camera under the nose stays still."); return; }
            Transform Carrier(string name, Model.Piece p, Transform on) { var t = new GameObject(Heli.Key + " " + name).transform; t.SetParent(on, false); t.SetPositionAndRotation(World(p.At), Quaternion.identity); return t; }
            Model.Piece ball = Model.Find(e.Tips[0]); AeroPart nose = Host(ball.Part); Transform still = Carrier("camera", ball, nose.transform), yaw = Carrier("camera turns", ball, still), tip = Carrier("camera tips", ball, yaw);
            foreach (string n in e.Turns) riders[n] = yaw; foreach (string n in e.Tips) riders[n] = tip;
            var m = craft.gameObject.AddComponent<EyeMotor>(); m.Craft = craft; m.Nose = nose; m.Still = still; m.Yaw = yaw; m.Tip = tip; m.Down = e.Down; m.Up = e.Up; m.Rest = -e.Dips; m.Hinge = e.Hinge;
        }
    }
}
