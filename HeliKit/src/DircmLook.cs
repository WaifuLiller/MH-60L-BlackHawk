using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HeliKit
{
    internal static partial class Dress
    {
        /// <summary>One turret of the infrared jammer as it stands on the helicopter; everything on it hangs on Whole.</summary>
        internal sealed class Turret { internal Transform Whole, Yaw, Tip; }
        internal static readonly Dictionary<string, Turret> Turrets = new Dictionary<string, Turret>();
        /// <summary>What is there only without the jammer.</summary>
        internal static readonly List<Transform> Instead = new List<Transform>();

        /// <summary>
        /// Carriers for the turrets and for what they take the place of, before Draw joins pieces into one mesh: only so can they be hidden and turned.
        /// A turret called x has the pieces x_base, x_glass, x_yaw and x_head, all with their origin in the middle of the dome.
        /// </summary>
        private static void TurretRiders()
        {
            Turrets.Clear(); Instead.Clear(); var has = new HashSet<string>(Model.Pieces.Select(p => Plain(p.Name)));
            Transform Carrier(string name, Model.Piece p, Transform on) { var t = new GameObject(Heli.Key + " " + name).transform; t.SetParent(on, false); t.SetPositionAndRotation(World(p.At), Quaternion.identity); return t; }
            foreach (string name in DircmSettings.Heads.Select(h => h.Look).Where(n => n != null))
            {
                string[] four = { name + "_base", name + "_glass", name + "_yaw", name + "_head" };
                if (!four.All(has.Contains)) { Heli.Log.LogWarning($"{Heli.Key}: the model has not all of {string.Join(", ", four)}, the jammer works without being seen."); continue; }
                Model.Piece p = Model.Find(four[0]); var t = new Turret { Whole = Carrier(name, p, Host(p.Part).transform) }; t.Yaw = Carrier(name + " turns", p, t.Whole); t.Tip = Carrier(name + " tips", p, t.Yaw);
                riders[four[0]] = riders[four[1]] = t.Whole; riders[four[2]] = t.Yaw; riders[four[3]] = t.Tip; t.Whole.gameObject.SetActive(false); Turrets[name] = t;
            }
            if (Turrets.Count == 0) return;
            foreach (string name in DircmSettings.Instead.Where(has.Contains)) { Model.Piece p = Model.Find(name); Transform t = Carrier(name + " without the jammer", p, Host(p.Part).transform); riders[name] = t; Instead.Add(t); }
        }
    }
}
