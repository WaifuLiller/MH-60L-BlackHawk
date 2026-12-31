using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// A cockpit to click in. The mod names the controls (ClickPick.Spots), this points at them, moves them and does what they are for. It never sets what a control shows: that is read from the helicopter, so a key on
    /// the keyboard and a click always agree. The game's own cursor stays hidden and locked: while it shows, the game blocks the trigger and the mouse look.
    /// </summary>
    internal static class Click
    {
        internal const int ShowPage = 0, Engines = 1, Use = 2;
        internal static readonly List<ClickControl> Controls = new List<ClickControl>(); internal static float Night;      // Night: 0 by day, 1 in the dark
        internal static bool On = true, Lean = true, Look;                    // Look: the dot always in the middle of the view
        internal static KeyCode Button = KeyCode.Mouse0, Back = KeyCode.Mouse1; internal static float Speed = 1f, Loud = 1f;
        /// <summary>Set by the mod: which display, which page.</summary>
        internal static Action<int, int> SetPage;
        /// <summary>Cover: a piece that can hide controls from a head that leans, its triangles in model space. KeyPiece: the piece all keys are one mesh of, where each of them is (model space), and how they go in (metres).</summary>
        internal static string KeyPiece, Cover; internal static readonly List<Vector3> Keys = new List<Vector3>(); internal static Vector3 KeyIn; internal static Vector3[] Covers = new Vector3[0];

        internal static void Fit(Aircraft craft, AircraftDefinition basis, AircraftDefinition d, Encyclopedia e)
        {
            ClickPick.Spot[] s = ClickPick.Spots.ToArray(); if (s.Length == 0) return; var c = craft.gameObject.AddComponent<ClickMode>(); c.Craft = craft;
            Transform still = Dress.HostOf("cockpit_R"); c.Hosts = s.Select(p => p.Rides != null && CockpitFit.Carriers.TryGetValue(p.Rides, out Transform t) ? t : still).ToArray();
            c.At = s.Select((p, i) => c.Hosts[i].InverseTransformPoint(Dress.World(p.At))).ToArray(); c.X = s.Select((p, i) => c.Hosts[i].InverseTransformDirection(p.X)).ToArray(); c.Y = s.Select((p, i) => c.Hosts[i].InverseTransformDirection(p.Y)).ToArray();
            if (KeyPiece != null && CockpitFit.Carriers.TryGetValue(KeyPiece, out Transform keys)) c.KeyShapes = keys.GetComponentsInChildren<MeshFilter>(true);
            if (CockpitFit.Carriers.TryGetValue("lever_engine_1", out Transform lever)) c.Lever = lever;
            Model.Piece cover = Cover != null ? Model.Find(Cover) : null; Covers = new Vector3[0];
            if (cover != null) { Vector3[] p = cover.Mesh.vertices; int[] t = cover.Mesh.triangles; Covers = t.Select(i => still.InverseTransformPoint(Dress.World(cover.At + cover.Turn * p[i]))).ToArray(); }
            c.Parts = Controls.Select(k => k.Piece != null && CockpitFit.Carriers.TryGetValue(k.Piece, out Transform p) ? p : null).ToArray();
            for (int i = 0; i < Controls.Count; i++) if (c.Parts[i] == null && Controls[i].Piece != null) Heli.Log.LogWarning($"{Heli.Key}: the model has no {Controls[i].Piece} of its own to click.");
            c.Still = still; c.Sound = ClickSound.Fit(craft, still);
            Heli.Log.LogInfo($"{Heli.Key}: {s.Length} places in the cockpit can be clicked, {(c.KeyShapes != null ? Keys.Count : 0)} keys go in, {c.Parts.Count(p => p != null)} knobs, lights and switches move, sounds {(c.Sound != null ? "yes" : "no")}.");
        }

        /// <summary>What the game's own key does (PilotPlayerState). The event starts the start-up film and tells it that the engines have been seen to; without it the first push of the throttle would switch them off again.</summary>
        internal static void Ignite(Aircraft craft)
        {
            craft.CmdToggleIgnition(); if (!craft.TryGetPilotPlayerState(out PilotPlayerState p) || p.hasUsedThrottle) return;
            p.hasUsedThrottle = true; (AccessTools.Field(typeof(PilotPlayerState), "OnFirstThrottleUse").GetValue(p) as Action<bool>)?.Invoke(true);
        }
    }

    /// <summary>On every one of our helicopters, awake only in the player's own while he sits in it. After CameraStateManager (2), which places the camera.</summary>
    [DefaultExecutionOrder(5)]
    internal sealed class ClickMode : MonoBehaviour
    {
        public Aircraft Craft; public Transform[] Hosts; public Vector3[] At, X, Y; public MeshFilter[] KeyShapes; public Transform[] Parts; public Transform Lever, Still; public ClickSound Sound;

        private const float Stays = 3f, StaysOn = 8f, Back = 20f;      // s: the dot after the last push of the mouse, the same while on a control, and until it starts from the middle again
        private const float Reach = 11f, Cling = 6f;                    // pixels at 1080 lines
        private const float Dwell = 0.2f, Sure = 2f, Again = 0.25f;     // s: looked at before the label comes up; for the second click in flight; between two pulls at a lever
        private const float StickSpeed = 900f;                          // pixels a second at 1080 lines, stick right over
        private static ClickMode now; private static bool dead;

        private float[] away, middle; private Vector2 dot; private float moved = -100f, since, sureUntil, next, pressed = -100f, nextLook, alpha; private int held = -1, down = -1; private bool own, failed, holding, padWas, slid; private float sticked = -100f;
        private ClickLook look; private ClickKeys keys; private ClickMoves moves; private float nextNight; private int used = -1, half; private string said; private int saidFor = -1;
        private Quaternion leverWas; private bool leverMoves; private float leverQuiet;

        /// <summary>The mod is being unloaded.</summary>
        internal static void Abandon() { dead = true; if (now != null) now.Leave(); }

        private void LateUpdate()
        {
            if (dead || failed) return;
            if (Time.unscaledTime >= nextLook) { nextLook = Time.unscaledTime + 1f; bool was = own; own = Craft != null && GameManager.IsLocalAircraft(Craft); if (own && !was) leverQuiet = Time.unscaledTime + 2f; }
            if (!own) { if (now == this) Leave(); return; }
            try { Step(); } catch (Exception e) { failed = true; Leave(); Heli.Log.LogError($"{Heli.Key}: the cockpit cannot be clicked: {e}"); }
        }

        private void Step()
        {
            CameraStateManager cam = SceneSingleton<CameraStateManager>.i; bool pad = ClickPad.Button != null && ClickPad.Button.Held(ClickPad.Pads), padDown = pad && !padWas; padWas = pad;
            bool inside = cam != null && cam.currentState == cam.cockpitState && cam.followingUnit == Craft && cam.cockpitCamRender != null && !GunSeat.On;
            if (inside) Levers();
            if (inside && moves == null && Parts != null && Parts.Length > 0) moves = new ClickMoves(Parts);
            if (moves != null)
            {
                if (Time.unscaledTime >= nextNight) { nextNight = Time.unscaledTime + 1f; LevelInfo level = NetworkSceneSingleton<LevelInfo>.i; Click.Night = level != null ? CockpitNight.Dark(level.GetAmbientLight()) : 0f; }
                moves.Step(holding || Time.unscaledTime - pressed < 0.07f ? used : -1, half, Time.unscaledDeltaTime, Sound);
            }
            if (keys != null) keys.Step(holding || Time.unscaledTime - pressed < 0.07f ? down : -1, Time.unscaledDeltaTime, Sound);
            if (!inside || !Click.On || Blocked()) { if (inside) Duck(cam, false); else Straight(); Hide(); return; }
            now = this; Camera eye = cam.cockpitCamRender; float w = eye.pixelWidth, h = eye.pixelHeight, scale = h / 1080f, time = Time.unscaledTime; bool tracked = Tracked(); Duck(cam, !tracked && !cam.cockpitState.padLock);
            Vector2 stick = Click.Look || ClickPad.Stick == null ? Vector2.zero : ClickPad.Stick.Push(ClickPad.Pads); if (stick != Vector2.zero) sticked = time;
            // Without a tracker the mouse turns the view; the stick can still take the dot out of the middle for a while.
            bool slides = !Click.Look && (tracked || time - sticked < (held >= 0 ? StaysOn : Stays)); if (slides && !tracked && !slid) moved = -100f; slid = slides && !tracked;
            if (slides)
            {
                UnityEngine.InputSystem.Mouse mouse = UnityEngine.InputSystem.Mouse.current; Vector2 push = tracked && mouse != null ? mouse.delta.ReadValue() : Vector2.zero;
                if (time - moved > Back) dot = new Vector2(w, h) * 0.5f;
                // Out of sight it takes a real push to bring it up, not a knock against the desk.
                bool shown = time - moved < (held >= 0 ? StaysOn : Stays); if (push.sqrMagnitude > (shown ? 0.01f : 9f) || stick != Vector2.zero) { if (!shown) held = -1; moved = time; dot += (push + stick * (StickSpeed * Mathf.Min(Time.unscaledDeltaTime, 0.05f))) * Click.Speed * scale; }
                dot.x = Mathf.Clamp(dot.x, 0f, w); dot.y = Mathf.Clamp(dot.y, 0f, h); if (!shown && moved != time && !holding) { held = -1; ClickPad.Mute(false, pad); Show(eye, scale, false, slides); return; }
            }
            else dot = new Vector2(w, h) * 0.5f;

            Ray r = eye.ScreenPointToRay(dot); int n = Hosts.Length; if (away == null) { away = new float[n]; middle = new float[n]; }
            float pixels = h * 0.5f / Mathf.Tan(eye.fieldOfView * 0.5f * Mathf.Deg2Rad); Transform of = null; Vector3 from = default, to = default;
            for (int i = 0; i < n; i++)
            {
                Transform t = Hosts[i]; if (t == null || !ClickPick.Spots[i].Here(CockpitFit.Shown)) { away[i] = middle[i] = float.PositiveInfinity; continue; }
                if (t != of) { of = t; from = t.InverseTransformPoint(r.origin); to = t.InverseTransformDirection(r.direction); }
                ClickPick.Spot s = ClickPick.Spots[i]; away[i] = ClickPick.Away(from, to, At[i], X[i], Y[i], s.Half, s.Ball, out middle[i]) * pixels; middle[i] *= pixels;
            }
            if (holding && !Input.GetKey(Click.Button) && !Input.GetKey(Click.Back) && !pad) holding = false;
            int over = held;
            // What hides behind something else is passed over for what is in front: one display's knob lies right behind the caution light.
            if (!holding) while ((over = ClickPick.Choose(away, middle, n, held, Reach * scale, Cling * scale)) >= 0 && Hidden(over, r.origin, time)) away[over] = float.PositiveInfinity;
            if (over != held) { held = over; since = time; sureUntil = 0f; }
            bool ready = held >= 0 && (slides || time - since >= Dwell);
            if (ready && (padDown || Input.GetKeyDown(Click.Button))) Press(held, time, 1);
            else if (ready && ClickPick.Spots[held].Act == Click.Use && Input.GetKeyDown(Click.Back)) Press(held, time, -1);
            ClickPad.Mute(ready || holding, pad);
            Show(eye, scale, slides || ready, slides);
        }

        private readonly ClickLean lean = new ClickLean(); private readonly ConsoleLean over = new ConsoleLean(); private Transform head; private Vector3 headAt;
        /// <summary>Moves the point the game hangs the cockpit camera on; the game reads it every frame.</summary>
        private void Duck(CameraStateManager cam, bool may)
        {
            Transform p = Craft.cockpitViewPoint; if (p == null || p.parent == null) return; if (head != p) { Straight(); head = p; headAt = p.localPosition; }
            Vector3 was = ClickLean.By * lean.Much + over.By, eye = Still.InverseTransformPoint(cam.cockpitCamRender.transform.position) - was, look = Still.InverseTransformDirection(cam.cockpitCamRender.transform.forward); may &= Click.Lean;
            lean.Step(eye, look, may, Time.unscaledDeltaTime); over.Step(eye, Still.InverseTransformPoint(p.parent.TransformPoint(headAt)), look, may, Time.unscaledDeltaTime);
            Vector3 by = ClickLean.By * lean.Much + over.By; if (by != was) p.localPosition = headAt + p.parent.InverseTransformVector(Still.TransformVector(by));
        }
        private void Straight() { if (head != null) head.localPosition = headAt; head = null; lean.Up(); over.Up(); }

        private float[] askAgain; private bool[] hidden;
        /// <summary>Behind the glareshield for this head; looked up ten times a second at most.</summary>
        private bool Hidden(int i, Vector3 eye, float time)
        {
            if (hidden == null) { hidden = new bool[Hosts.Length]; askAgain = new float[Hosts.Length]; } if (time < askAgain[i]) return hidden[i]; askAgain[i] = time + 0.1f; return hidden[i] = ClickPick.Covered(Click.Covers, Still.InverseTransformPoint(eye), Still.InverseTransformPoint(Hosts[i].TransformPoint(At[i])));
        }

        /// <summary>Menus, the big map, the radial menu, a hidden display, a lost helicopter: then a click is meant for something else.</summary>
        private bool Blocked()
        {
            if (Cursor.visible || CursorManager.GetFlags() != CursorFlags.None || !Application.isFocused || !GameManager.flightControlsEnabled || DynamicMap.mapMaximized || GameplayUI.UIHidden) return true;
            if (SceneSingleton<RadialMenuMain>.i != null && RadialMenuMain.IsInUse()) return true;
            if (Craft.disabled || Craft.cockpit == null || Craft.cockpit.IsDetached() || Craft.pilots.Length == 0 || Craft.pilots[0] == null || Craft.pilots[0].dead || Craft.HasEjected()) return true;
            return Craft.pilots[0].currentState != Craft.pilots[0].playerState;
        }

        /// <summary>A head tracker turns the view and the game leaves the mouse alone: then the mouse has the dot. After a second without the tracker the game gives the view back to the mouse.</summary>
        private static bool Tracked()
        {
            if (!PlayerSettings.useTrackIR || PlayerSettings.headTrackerType == HeadTrackerType.None) return false;
            return !(HeadTrackerManager.ActiveTracker is TrackIRComponent t) || t.m_trackirClient != null && t.m_hasReceivedGoodPose && t.m_staleDataDuration <= t.TrackingLostTimeoutSeconds;
        }

        private void Press(int i, float time, int way)
        {
            ClickPick.Spot s = ClickPick.Spots[i]; pressed = time; moved = time; if (slid) sticked = time; holding = true; down = s.Key; used = s.Act == Click.Use ? s.Which : -1; Vector3 at = Hosts[i].TransformPoint(At[i]);
            switch (s.Act)
            {
                case Click.ShowPage:
                    if (s.Key >= 0) { Sound?.Play(ClickSound.KeyDown, at); if (keys == null && KeyShapes != null) keys = new ClickKeys(KeyShapes, Hosts[i]); } else Sound?.Play(ClickSound.Tap, at);
                    if (s.Which < CockpitFit.Shown.Length && CockpitFit.Shown[s.Which] != s.Page) { CockpitFit.Blank(s.Which); Click.SetPage?.Invoke(s.Which, s.Page); }
                    break;
                case Click.Use:
                    ClickControl k = Click.Controls[s.Which]; bool two = k.Rock != 0f; half = two ? s.Page : 1; Sound?.Play(k.Turn != null ? ClickSound.KeyUp : ClickSound.KeyDown, at); k.Do?.Invoke(two ? s.Page : way, !two && way > 0); break;
                case Click.Engines:
                    if (time < next) return; next = time + Again;      // the lever makes its own sound when it moves
                    if (Craft.Ignition && Flies && time > sureUntil) { sureUntil = time + Sure; Sound?.Play(ClickSound.Tap, at); return; }
                    sureUntil = 0f; Click.Ignite(Craft); break;
            }
        }

        private CockpitLife life;
        private bool Flies => life != null || Craft.TryGetComponent(out life) ? life.Flies : !Craft.IsLanded();

        private string Words(ClickPick.Spot s)
        {
            if (s.Act == Click.ShowPage) return Pages.Names[s.Page]; if (s.Act == Click.Use) return Click.Controls[s.Which].Says();
            return !Craft.Ignition ? "START ENGINES" : Time.unscaledTime < sureUntil ? "CLICK AGAIN: STOP ENGINES" : "STOP ENGINES";
        }

        /// <summary>The engine levers are heard when they leave a stop and when they reach the next, whoever moved them.</summary>
        private void Levers()
        {
            if (Lever == null) return; float turned = Quaternion.Angle(leverWas, Lever.localRotation); leverWas = Lever.localRotation; bool moves = turned > 0.05f; if (moves == leverMoves) return; leverMoves = moves;
            if (Time.unscaledTime > leverQuiet && Time.timeScale > 0f) Sound?.Play(moves ? ClickSound.LeverGo : ClickSound.LeverIn, Lever.position);
        }

        private void Show(Camera eye, float scale, bool shown, bool slides)
        {
            alpha = Mathf.MoveTowards(alpha, shown ? 1f : 0f, Time.unscaledDeltaTime * (shown ? 8f : 4f)); if (alpha <= 0f && look == null) return;
            if (look == null) look = ClickLook.Make(); if (alpha <= 0f) { look.Off(); return; }
            float t = Time.unscaledTime - pressed, into = holding ? Mathf.Clamp01(t / 0.05f) : Mathf.Clamp01(1f - (t - 0.07f) / 0.12f);
            LevelInfo level = NetworkSceneSingleton<LevelInfo>.i; float light = Mathf.Lerp(1f, 0.4f, level != null ? CockpitNight.Dark(level.GetAmbientLight()) : 0f);
            look.Begin(alpha, light, scale); look.Dot(dot, held >= 0, slides); if (t < 0.28f) look.Ripple(dot, t / 0.28f);
            if (held >= 0 && Hosts[held] != null)
            {
                ClickPick.Spot s = ClickPick.Spots[held]; Transform h = Hosts[held]; Vector3 c = h.TransformPoint(At[held]); Vector2 low;
                if (s.Ball) { Vector3 m = eye.WorldToScreenPoint(c), side = eye.WorldToScreenPoint(c + eye.transform.right * s.Half.x); low = look.Round(m, Mathf.Abs(side.x - m.x), into); }
                else { Vector3 x = h.TransformDirection(X[held]) * s.Half.x, y = h.TransformDirection(Y[held]) * s.Half.y; low = look.Frame(eye.WorldToScreenPoint(c - x - y), eye.WorldToScreenPoint(c + x - y), eye.WorldToScreenPoint(c + x + y), eye.WorldToScreenPoint(c - x + y), into); }
                string words = Words(s); if (words != said || saidFor != held) { said = words; saidFor = held; }
                look.Say(said, low);
            }
            else look.Say(null, default);
            look.End();
        }

        private void Hide() { if (now == this) ClickPad.Unmute(); if (look != null) look.Off(); alpha = 0f; held = -1; holding = false; moved = -100f; sureUntil = 0f; }
        private void Leave() { Straight(); Hide(); if (look != null) Destroy(look.transform.root.gameObject); look = null; keys?.Dispose(); keys = null; moves?.Dispose(); moves = null; if (now == this) now = null; }
        private void OnDisable() { if (now == this) Leave(); }
        private void OnDestroy() { Leave(); }
    }

    /// <summary>Lets single keys of one mesh go in: a copy of the mesh for this helicopter, whose corners move.</summary>
    internal sealed class ClickKeys
    {
        private readonly MeshFilter[] shown; private readonly Mesh[] before; private readonly Mesh mesh; private readonly Vector3[] rest, at; private readonly int[] keyOf; private readonly float[] depth; private readonly Vector3 into; private bool moving;

        internal ClickKeys(MeshFilter[] shapes, Transform cockpit)
        {
            shown = shapes; before = shapes.Select(f => f.sharedMesh).ToArray(); mesh = UnityEngine.Object.Instantiate(before[0]); mesh.name = before[0].name + " moving"; mesh.hideFlags = HideFlags.HideAndDontSave; mesh.MarkDynamic();
            rest = mesh.vertices; at = (Vector3[])rest.Clone(); depth = new float[Click.Keys.Count]; into = Click.KeyIn; keyOf = Sort(rest, Click.Keys); foreach (MeshFilter f in shown) f.sharedMesh = mesh;
        }

        /// <summary>For each corner the key it belongs to: the nearest.</summary>
        internal static int[] Sort(Vector3[] corners, List<Vector3> keys)
        {
            var of = new int[corners.Length]; for (int i = 0; i < of.Length; i++) { float best = float.MaxValue; for (int k = 0; k < keys.Count; k++) { float d = (corners[i] - keys[k]).sqrMagnitude; if (d < best) { best = d; of[i] = k; } } }
            return of;
        }

        internal void Step(int pressed, float dt, ClickSound sound)
        {
            if (pressed < 0 && !moving) return; moving = false; bool changed = false;
            for (int k = 0; k < depth.Length; k++)
            {
                float was = depth[k], to = Mathf.MoveTowards(was, k == pressed ? 1f : 0f, dt / (k == pressed ? 0.045f : 0.09f)); if (to > 0f) moving = true; if (to == was) continue; depth[k] = to; changed = true;
                if (was >= 0.5f && to < 0.5f) sound?.Play(ClickSound.KeyUp, shown[0].transform.TransformPoint(Click.Keys[k]));
            }
            if (!changed) return; for (int i = 0; i < at.Length; i++) at[i] = rest[i] + into * depth[keyOf[i]]; mesh.SetVertices(at);
        }

        internal void Dispose() { for (int i = 0; i < shown.Length; i++) if (shown[i] != null) shown[i].sharedMesh = before[i]; if (mesh != null) UnityEngine.Object.Destroy(mesh); }
    }

    /// <summary>What the controls sound like: snd_click_(kind)1.wav and on. Played from where the control is.</summary>
    internal sealed class ClickSound : MonoBehaviour
    {
        internal const int KeyDown = 0, KeyUp = 1, Tap = 2, LeverGo = 3, LeverIn = 4; private static readonly string[] kinds = { "down", "up", "tap", "go", "in" }; private const int Takes = 3;
        public AudioSource From; public AudioClip[] Clips; private readonly int[] last = new int[5];

        internal static ClickSound Fit(Aircraft craft, Transform on)
        {
            foreach (string k in kinds) for (int i = 1; i <= Takes; i++) if (!Files.Has($"snd_click_{k}{i}.wav")) return null;
            var o = new GameObject(Heli.Key + " click sound"); o.transform.SetParent(on, false); var c = o.AddComponent<ClickSound>(); c.Clips = kinds.SelectMany(k => Enumerable.Range(1, Takes).Select(i => Sounds.Clip($"snd_click_{k}{i}.wav"))).ToArray();
            AudioSource a = c.From = o.AddComponent<AudioSource>(); a.playOnAwake = false; a.spatialBlend = 0.7f; a.dopplerLevel = 0f; a.rolloffMode = AudioRolloffMode.Logarithmic; a.minDistance = 0.6f; a.maxDistance = 12f; a.priority = 90;
            foreach (TurbineEngine t in craft.GetComponentsInChildren<TurbineEngine>(true)) if (t.startupAudio != null && t.startupAudio.outputAudioMixerGroup != null) a.outputAudioMixerGroup = t.startupAudio.outputAudioMixerGroup;
            return c;
        }

        internal void Play(int kind, Vector3 at)
        {
            if (Click.Loud <= 0f || From == null) return; int take = last[kind] = (last[kind] + UnityEngine.Random.Range(1, Takes)) % Takes; transform.position = at;      // never the same take twice running
            From.pitch = UnityEngine.Random.Range(0.97f, 1.03f); From.PlayOneShot(Clips[kind * Takes + take], Mathf.Clamp01(Click.Loud * UnityEngine.Random.Range(0.85f, 1f)));
        }
    }
}
