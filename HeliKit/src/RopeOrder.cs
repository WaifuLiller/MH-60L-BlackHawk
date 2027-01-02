namespace HeliKit
{
    /// <summary>
    /// What the trigger means while the ropes are out and men sit in the doors or in the cabin, and who goes when. Nothing of the game in it: MH60\tools\ordertest plays every way through it.
    /// The men go by themselves as soon as the ropes hang still: the press that threw them was the order. The next press stops them, the next sends the rest; held for a second it stops them too and lets the ropes go once they are empty. When all are down and clear the ropes go by themselves.
    /// The men out of the cabin get up when the ropes are out and wait in the doors; they sit down again when nobody is to go any more, or when it does not hang still for long (Up).
    /// A press that sends counts when it is let go, or holding it would first throw two men out.
    /// </summary>
    internal sealed class RopeOrder
    {
        internal enum Stage { Going, Stopped, Ending, Done }
        /// <summary>One door's rope now. Ready: it hangs still enough for a man; There: the next man sits on the sill or crouches in the door; Sill: he sits on it; Follow: whoever is on it is so far down that the next may take hold; Waiting: men still aboard on that side; Taken: somebody has his hands on it, reaches for it or has just let go; Hangs: the same without those who only reach; Near: somebody is down, but not yet clear of it.</summary>
        internal struct Door { internal bool Ready, There, Sill, Taken, Hangs, Near, Follow; internal int Waiting; }

        internal const float Long = 1f, Together = 3f, Clears = 10f, Restless = 15f;      // s: a long press; the first in one door waits this long for the one in the other; after that nobody is waited for who is down but stays beside the rope; not still for so long: the men of the cabin sit down again
        internal const string Wait = "Men go when the ropes hang still", Come = "Men are coming to the doors", Stop = "Men stopped. Fire: go on, hold: drop the ropes";
        internal Stage Now { get; private set; }
        /// <summary>The men of the cabin shall be out of their seats.</summary>
        internal bool Up { get; private set; }
        internal string Text { get; private set; }      // to be shown, taken by Said
        internal string Said() { string t = Text; Text = null; return t; }

        private bool pressed, sends, begun, walk; private float held, alone, down, restless;

        /// <summary>A new press, not one that has been held since before the ropes were out. waiting: men still aboard.</summary>
        internal void Press(int waiting)
        {
            if (Now == Stage.Done) return; pressed = true; held = 0f; sends = Now != Stage.Going && waiting > 0;
            if (Now == Stage.Going && waiting > 0 && !begun) { Text = walk ? Come : Wait; return; }      // pressed again because nobody has moved yet: that is no order to stop
            if (Now == Stage.Going && waiting > 0) { Now = Stage.Stopped; Text = Stop; }
        }

        /// <summary>Once a picture. down: the trigger is still held; steady: the helicopter hangs still enough for men in its doors. True when the ropes shall go now.</summary>
        internal bool Step(float dt, bool down, bool steady, in Door right, in Door left, out bool goRight, out bool goLeft)
        {
            goRight = goLeft = false; if (Now == Stage.Done) return false; int waiting = right.Waiting + left.Waiting; bool taken = right.Taken || left.Taken;
            if (pressed && down) { held += dt; if (held >= Long) { pressed = sends = false; if (Now != Stage.Ending) { Now = Stage.Ending; if (taken) Text = "Ropes drop when the last man is off"; } } }
            else if (pressed) { pressed = false; if (sends) { Now = Stage.Going; Text = right.Ready || left.Ready ? "Men going" : Wait; } }
            // Who only reaches waits for stillness himself, so he must not keep the others standing.
            restless = steady ? 0f : restless + dt; if (Now == Stage.Going && steady) Up = true; else if (Now == Stage.Ending || restless > Restless && !(right.Hangs || left.Hangs)) Up = false;

            if (taken) this.down = 0f; else this.down += dt;
            if (!taken && (Now == Stage.Ending || waiting == 0 && (!(right.Near || left.Near) || this.down > Clears))) { Now = Stage.Done; Up = false; return true; }
            if (Now != Stage.Going) return false;

            bool r = right.Waiting > 0 && right.Ready && right.There && (!right.Taken || right.Follow), l = left.Waiting > 0 && left.Ready && left.There && (!left.Taken || left.Follow);
            walk = right.Waiting > 0 && right.Ready && !right.There || left.Waiting > 0 && left.Ready && !left.There;
            // The first two leave together. Who sits in his door does not wait for one who still has to come out of the cabin.
            if (!begun && right.Waiting > 0 && left.Waiting > 0 && right.Sill == left.Sill && r != l) { alone += dt; if (alone < Together) return false; }
            if (!(r || l)) { if (!begun) alone = 0f; return false; }
            if (!begun) Text = "Men going. Fire: stop them"; begun = true; goRight = r; goLeft = l; return false;
        }
    }
}
