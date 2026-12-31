using System.Collections.Generic;
using System.Linq;

namespace HeliKit
{
    /// <summary>How far back and down a door gun may swing beside what hangs on its own side. Nothing of the engine or the game in it (UH60\tools\wingtest).</summary>
    internal readonly struct GunReach
    {
        /// <summary>One weapon. Inner, Outer: heading from the nose where the swing ends with it at that place. Under: half angle of the cone around StoresSettings.Under kept clear when it hangs at the inner place, 0 none.</summary>
        internal sealed class Room { internal string Weapon; internal float Inner, Outer, Under; }

        internal readonly float Stop, Under;
        internal GunReach(float stop, float under) { Stop = stop; Under = under; }

        /// <summary>hung: what the loadout has on this side, by all the names it goes by, and the kind of place. The narrowest of all counts; worst for a weapon that is not in the table; bare: the wing with nothing on this side.</summary>
        internal static GunReach For(IEnumerable<(string[] names, int kind)> hung, Room[] rooms, float bare, GunReach worst)
        {
            float stop = bare, under = 0f;
            foreach (var (names, kind) in hung)
            {
                Room r = rooms.FirstOrDefault(x => names.Contains(x.Weapon)); bool inner = kind != WingChoice.Outer;
                float s = r == null ? worst.Stop : inner ? r.Inner : r.Outer, u = r == null ? worst.Under : inner ? r.Under : 0f;
                if (s < stop) stop = s; if (u > under) under = u;
            }
            return new GunReach(stop, under);
        }
    }
}
