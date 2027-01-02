namespace HeliKit
{
    /// <summary>
    /// What the trigger means while the helicopter stands on its wheels and men are to get out on foot. Nothing of the game in it: MH60\tools\ordertest plays every way through it.
    /// The first press sends them all, the next stops them, the next sends the rest. When it no longer stands, whoever is still inside stays there; after the next landing it takes a new press.
    /// </summary>
    internal sealed class ExitOrder
    {
        internal enum Stage { Idle, Going, Stopped }
        internal const float Loose = 0.35f, Shows = 2f, Stuck = 5f;      // s: so long may the wheels hang in the air, for a bump; between two showings of the text while stopped; without anybody moving until it says why
        internal const string Go = "Men getting out. Fire: stop them", Stop = "Men stopped. Fire: go on", Land = "Land first: men get out on foot", None = "No men aboard", Out = "All men out", Rest = "The rest stays aboard", Room = "Men wait: no room beside the door", Water = "Water below: men stay aboard";      // Water: also at the ropes
        internal Stage Now { get; private set; }
        internal bool On => Now != Stage.Idle;
        private string text; private float loose, shown, still;
        internal string Said() { string t = text; text = null; return t; }

        /// <summary>A new press of the trigger. stands: on its wheels; aboard: men who can still get out.</summary>
        internal void Press(bool stands, int aboard)
        {
            if (Now == Stage.Going) { if (aboard == 0) return; Now = Stage.Stopped; text = Stop; shown = 0f; return; }      // the last ones are on their way: nothing left to stop
            if (!stands) { text = Land; return; } if (aboard == 0) { if (Now == Stage.Idle) text = None; return; }
            Now = Stage.Going; loose = still = 0f; text = Go;
        }

        /// <summary>Once a picture. busy: somebody is on his way through the cabin or out of the door, and not only waits in it. True in the picture in which it ends with men aboard: they shall sit down.</summary>
        internal bool Step(float dt, bool stands, int aboard, bool busy)
        {
            if (Now == Stage.Idle) return false; loose = stands ? 0f : loose + dt;
            if (loose > Loose) { Now = Stage.Idle; if (aboard > 0) text = Rest; return true; }
            if (aboard == 0 && !busy) { Now = Stage.Idle; text = Out; return false; }
            if (Now == Stage.Stopped) { shown += dt; if (shown > Shows) { shown = 0f; text = Stop; } return false; }
            still = busy || aboard == 0 ? 0f : still + dt; if (still > Stuck) { still = 0f; text = Room; } return false;
        }
    }
}
