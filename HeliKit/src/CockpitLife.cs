using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HeliKit
{
    /// <summary>
    /// On every one of our helicopters: moves the controls. On the player's own it also draws the displays and lights the lamps.
    /// Whatever fails is switched off by itself, with one line in the log.
    /// </summary>
    internal sealed class CockpitLife : MonoBehaviour
    {
        public Aircraft Craft; public Transform[] Moves; public int[] Drives; public float[] A, B; public Vector3[] RestAt; public Quaternion[] RestTurn;
        public Renderer[] Faces; public int[] FaceOf; public Renderer GameScreen; public Material Paint; public Transform[] LampSpots;

        private const float Near = 60f, Close = 12f;      // m: controls are moved, displays are drawn when seen from outside
        private bool movesFailed, screensFailed, lightFailed, warnerFailed, own; private CmwsFeed feed; private CmwsSpeaker speaker; private AutoFlares flares; private bool mute, held; private float[] now, now2; private float nextLook; private CockpitDisplays displays; private Light[] lamps; private float dark = -1f;

        private void LateUpdate()
        {
            if (Craft == null) return; if (Time.unscaledTime >= nextLook) { nextLook = Time.unscaledTime + 1f; own = GameManager.IsLocalAircraft(Craft); }
            bool mine = own && !Craft.disabled; Warn(mine);
            CameraStateManager eye = SceneSingleton<CameraStateManager>.i; if (eye == null || eye.mainCamera == null || Craft.cockpit == null) return;
            float far = (eye.mainCamera.transform.position - Craft.cockpit.transform.position).sqrMagnitude; if (far > Near * Near) { Lamps(0f); return; }
            if (!movesFailed) try { Move(Mathf.Min(Time.deltaTime, 0.1f)); } catch (Exception e) { movesFailed = true; Heli.Log.LogWarning($"{Heli.Key}: the controls stand still: {e}"); }
            if (!mine) { Drop(); Deaf(); }
            else if (!screensFailed) try { Show(eye, far); } catch (Exception e) { screensFailed = true; Drop(); Deaf(); ClickMoves.Caution.Press(); Heli.Log.LogError($"{Heli.Key}: the displays are off, the game's own target screen is back: {e}"); }
            if (!lightFailed) try { Light(mine && far < Close * Close); }      // for the others too: the writing's light is one for all, and would stay as the player's last helicopter left it
                catch (Exception e) { lightFailed = true; Lamps(0f); Heli.Log.LogWarning($"{Heli.Key}: no light in the cockpit: {e}"); }
        }

        // --- missile warning

        /// <summary>The missile warning of the player's own helicopter, for the display and for whatever else wants to know; null when there is none. Goes on with the camera far away and with "Live displays" off.</summary>
        internal Cmws Warner => feed?.Now;
        /// <summary>Is the player's own helicopter in the air? The game's IsLanded() alone says no in a low slow hover too.</summary>
        internal bool Flies => feed != null ? feed.Flies : !Craft.IsLanded();
        /// <summary>The player's own helicopter is in the air with power and has flares left.</summary>
        internal static bool Rippable { get; private set; }
        private void Warn(bool mine)
        {
            if (!mine) { feed = null; flares?.Close(); flares = null; Hush(); return; } if (warnerFailed || Craft.cockpit == null) { Rippable = false; if (WarnerPanel.Ripple) flares?.Close(); return; }
            try { (feed ??= new CmwsFeed(Craft)).Step(); } catch (Exception e) { warnerFailed = true; feed = null; Hush(); Heli.Log.LogWarning($"{Heli.Key}: the missile warning's display stays dark: {e}"); return; }
            Rippable = feed.Powered && feed.Flies && feed.Left > 0 && !Craft.disabled;
            if (!held) try { (flares ??= new AutoFlares(Craft)).Step(feed.Now.Ready, feed.Powered && feed.Flies); } catch (Exception e) { held = true; try { flares?.Close(); } catch { } Heli.Log.LogWarning($"{Heli.Key}: no automatic flares: {e}"); }
            if (mute) return; try { if (speaker == null) { if (!CmwsSpeaker.Can()) { mute = true; Heli.Log.LogInfo($"{Heli.Key}: the warning voice's files are not there, it stays silent."); return; } speaker = new CmwsSpeaker(Craft); } speaker.Step(feed.Now.Lit); }
            catch (Exception e) { mute = true; Hush(); Heli.Log.LogWarning($"{Heli.Key}: the warning voice stays silent: {e}"); }
        }

        private void Hush() { CmwsSpeaker s = speaker; speaker = null; s?.Close(); }

        // --- controls

        private void Move(float dt)
        {
            if (Moves == null || Moves.Length == 0) return; ControlInputs i = Craft.GetInputs(); if (i == null) return; if (now == null) { now = new float[Moves.Length]; now2 = new float[Moves.Length]; }
            float soft = 1f - Mathf.Exp(-14f * dt);      // a key pressed is a jump; a hand is not
            for (int k = 0; k < Moves.Length; k++)
            {
                Transform t = Moves[k]; if (t == null) continue; if (Drives[k] == CockpitFit.Card) { Float(t, k, dt); continue; } float to, to2 = 0f, speed = 0f;
                switch (Drives[k])
                {
                    case CockpitFit.Stick: Vector2 hand = Vector2.ClampMagnitude(new Vector2(i.pitch, i.roll), 1f); to = hand.x * A[k]; to2 = -hand.y * B[k]; break;      // signs as in Cockpit.Joystick.Animate; an ellipse, as full forward and sideways together would hit the glareshield
                    case CockpitFit.Lever: to = -Mathf.Clamp01(i.throttle) * A[k]; break;
                    case CockpitFit.Pedal: to = Mathf.Clamp(i.yaw, -1f, 1f) * A[k]; break;
                    case CockpitFit.Fuel: to = Craft.Ignition ? 0f : A[k]; speed = 90f; break;
                    default: to = Engine(Drives[k] - CockpitFit.Engine1, A[k], B[k]); speed = 60f; break;
                }
                float was = now[k], was2 = now2[k]; now[k] = speed > 0f ? Mathf.MoveTowards(was, to, speed * dt) : Mathf.Lerp(was, to, soft); now2[k] = Mathf.Lerp(was2, to2, soft);
                if (Mathf.Abs(now[k] - was) < 1e-5f && Mathf.Abs(now2[k] - was2) < 1e-5f) continue;
                if (Drives[k] == CockpitFit.Pedal) t.localPosition = RestAt[k] + RestTurn[k] * new Vector3(0f, 0f, now[k]); else t.localRotation = RestTurn[k] * Quaternion.Euler(now[k], 0f, now2[k]);
            }
        }

        private CompassCard card;
        private void Float(Transform t, int k, float dt)
        {
            Transform body = Craft.transform; Vector3 ahead = body.forward; card ??= new CompassCard(); Transform holder = t.parent; if (holder == null) return;
            t.localRotation = RestTurn[k] * card.Step(Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg, Quaternion.Inverse(holder.rotation * RestTurn[k]) * Vector3.up, A[k], dt);
        }

        private readonly TurbineEngine[] turbines = new TurbineEngine[2]; private bool searched;
        /// <summary>Off with the ignition off, idle while it starts, then forward to fly.</summary>
        private float Engine(int which, float off, float idle)
        {
            if (!searched) { searched = true; foreach (IEngine e in Craft.engineStates) if (e is TurbineEngine t) turbines[Craft.cockpit.transform.InverseTransformPoint(t.transform.position).x < 0f ? 0 : 1] = t; }
            TurbineEngine mine = turbines[which]; return mine == null || !Craft.Ignition || !mine.operable ? off : mine.startedAmount < 1f ? idle : 0f;
        }

        // --- displays

        private void Show(CameraStateManager eye, float far)
        {
            if (!CockpitFit.Live || Faces == null || Faces.Length == 0) { Drop(); Listen(eye.currentState == eye.cockpitState); return; }
            Deaf();
            bool inside = eye.currentState == eye.cockpitState; if (!inside && far > Close * Close) return;
            if (displays == null) displays = new CockpitDisplays(Craft, Faces, FaceOf, Paint);
            displays.Warner = Warner; displays.Flies = Flies; displays.Step(inside); if (GameScreen != null && !GameScreen.forceRenderingOff) GameScreen.forceRenderingOff = true;
        }
        private CockpitReader alone;
        /// <summary>Without displays the master caution light still has to hear what is wrong.</summary>
        private void Listen(bool inside) { if (!inside) return; alone ??= new CockpitReader(Craft); alone.Flies = Flies; alone.Read(); ClickMoves.Hear(Craft, alone.Now); }
        private void Deaf() { alone?.Close(); alone = null; }
        private void Drop() { if (displays == null) return; displays.Dispose(); displays = null; if (GameScreen != null) GameScreen.forceRenderingOff = Craft != null && Craft.disabled; }

        // --- light

        private float nextLight;
        private void Light(bool lit)
        {
            if (Time.unscaledTime >= nextLight) { nextLight = Time.unscaledTime + 0.5f; LevelInfo level = NetworkSceneSingleton<LevelInfo>.i; float want = level != null ? CockpitNight.Dark(level.GetAmbientLight()) : 0f; dark = dark < 0f ? want : Mathf.MoveTowards(dark, want, 0.1f); CockpitNight.Set(dark); Lamps(lit ? dark * CockpitFit.NightLight * CockpitFit.LampLight : 0f); }
        }
        private void Lamps(float level)
        {
            if (lamps == null)
            {
                if (level <= 0.01f || LampSpots == null) return; lamps = new Light[LampSpots.Length];
                for (int i = 0; i < lamps.Length && i < CockpitFit.Lamps.Count; i++) if (LampSpots[i] != null) { CockpitFit.Lamp k = CockpitFit.Lamps[i]; Light l = lamps[i] = LampSpots[i].gameObject.AddComponent<Light>(); l.type = k.Spot ? LightType.Spot : LightType.Point; if (k.Spot) { l.spotAngle = k.Outer; l.innerSpotAngle = k.Inner; } l.shadows = LightShadows.None; l.range = k.Range; l.color = k.Colour; l.GetUniversalAdditionalLightData().renderingLayers = CockpitFit.OwnLight; l.renderMode = LightRenderMode.ForcePixel; }
            }
            for (int i = 0; i < lamps.Length && i < CockpitFit.Lamps.Count; i++) if (lamps[i] != null) { bool on = level > 0.01f; if (lamps[i].enabled != on) lamps[i].enabled = on; if (on) lamps[i].intensity = level * CockpitFit.Lamps[i].Strength; }
        }

        private void OnDestroy() { try { flares?.Close(); Hush(); Deaf(); Drop(); } catch (Exception e) { Heli.Log.LogWarning($"{Heli.Key}: displays: {e.Message}"); } }
    }

    /// <summary>The displays of one cockpit: a picture for each page on show (both pilots share one for the same page), drawn in turn, at most two a frame.</summary>
    internal sealed class CockpitDisplays
    {
        private sealed class Sheet { internal int Page, W, H; internal float Every, Next; internal RenderTexture Picture; internal Material Paint; internal readonly Material[] Own = new Material[CockpitFit.Bright.Length]; internal bool Used; internal int Key; }      // Key: Cmws.Key of the picture drawn last
        private const float Day = 2f, Night = 0.27f;      // light of a white pixel; Day is the game's own screen's, Night stays under its bloom
        private static readonly int emission = Shader.PropertyToID("_EmissionColor");
        private readonly Aircraft craft; private readonly Renderer[] faces; private readonly int[] of; private readonly Material[] before; private readonly int[] hung; private readonly System.Collections.Generic.List<Sheet> sheets = new System.Collections.Generic.List<Sheet>();
        private readonly Material paint; private Ink ink; private CockpitReader reader; private TerrainScan scan; private float light = -1f, warner = CockpitFit.WarnerLight; private readonly float[] level = (float[])CockpitFit.Bright.Clone(); private bool fail;

        internal Cmws Warner { set => reader.Now.Warner = value; }
        internal bool Flies { set => reader.Flies = value; }

        internal CockpitDisplays(Aircraft craft, Renderer[] faces, int[] of, Material paint)
        {
            this.craft = craft; this.faces = faces; this.of = of; this.paint = paint; before = new Material[faces.Length]; hung = new int[faces.Length]; for (int i = 0; i < faces.Length; i++) { before[i] = faces[i] != null ? faces[i].sharedMaterial : null; hung[i] = -1; }
            ink = new Ink(Canvas.GetDefaultCanvasMaterial()); reader = new CockpitReader(craft);
        }

        internal void Dispose()
        {
            for (int i = 0; i < faces.Length; i++) if (faces[i] != null && before[i] != null) faces[i].sharedMaterial = before[i];
            foreach (Sheet s in sheets) { if (s.Picture != null) { s.Picture.Release(); UnityEngine.Object.Destroy(s.Picture); } if (s.Paint != null) UnityEngine.Object.Destroy(s.Paint); foreach (Material m in s.Own) if (m != null) UnityEngine.Object.Destroy(m); }
            sheets.Clear(); reader?.Close(); ink?.Dispose(); ink = null; reader = null;
        }

        /// <summary>Which of the big ones it is, from the left.</summary>
        private static int Big(int screen) { int big = 0; for (int i = 0; i < screen; i++) if (CockpitFit.Screens[i].page < 0) big++; return big; }
        private static bool Blank(int screen) { if (CockpitFit.Screens[screen].page >= 0) return false; int big = Big(screen); return big < CockpitFit.Dark.Length && Time.unscaledTime < CockpitFit.Dark[big]; }
        private static int PageOf(int screen)
        {
            int page = CockpitFit.Screens[screen].page; if (page >= 0) return page; int big = Big(screen); return big < CockpitFit.Shown.Length ? CockpitFit.Shown[big] : 0;
        }

        /// <summary>Seconds between two pictures. What moves with the helicopter is quick, figures are slow.</summary>
        private static float Pace(int page) => page == 0 || page == 3 || page == CockpitFit.Cmws ? 1f / 30f : page == CockpitFit.Standby || page == CockpitFit.Compass || page == 1 || page == Pages.Terrain ? 1f / 15f : page == 2 || page == 4 || page >= CockpitFit.Flares ? 1f / 8f : page >= CockpitFit.Radio ? 60f : 1f / 3f;

        internal void Step(bool inside)
        {
            bool seen = false; foreach (Sheet s in sheets) s.Used = false;
            for (int i = 0; i < faces.Length; i++)
            {
                Renderer r = faces[i]; if (r == null || of[i] < 0 || of[i] >= CockpitFit.Screens.Count) continue; int page = PageOf(of[i]); Sheet s = Find(page, of[i]); if (r.isVisible) { s.Used = true; seen = true; } if (Blank(of[i])) { if (hung[i] != -1) { r.sharedMaterial = before[i]; hung[i] = -1; } continue; } if (hung[i] != page) { r.sharedMaterial = PaintOf(s, of[i]); hung[i] = page; }
            }
            if (scan == null) scan = new TerrainScan(craft); scan.Step(reader.Now, reader.Flies);      // also while nobody looks, or the picture would be old
            if (!seen) return; reader.Read(); Flight f = reader.Now; ClickMoves.Hear(craft, f); Sight(f); float dark = CockpitNight.Dark(reader.Ambient), want = Mathf.Lerp(Day, Night, dark) * CockpitFit.DisplayLight;
            bool turned = false; for (int i = 0; i < level.Length; i++) if (level[i] != CockpitFit.Bright[i]) { level[i] = Mathf.MoveTowards(level[i], CockpitFit.Bright[i], Time.deltaTime * 3f); turned = true; }
            if (warner != CockpitFit.WarnerLight) { warner = Mathf.MoveTowards(warner, CockpitFit.WarnerLight, Time.deltaTime * 3f); turned = true; }
            if (turned) foreach (Sheet s in sheets) Bright(s);
            if (Mathf.Abs(want - light) > 0.005f) { light = light < 0f ? want : Mathf.MoveTowards(light, want, Time.deltaTime * 1.5f); foreach (Sheet s in sheets) Bright(s); }
            float time = Time.unscaledTime, slow = inside ? 1f : 4f;
            for (int n = 0; n < 2; n++)
            {
                Sheet late = null; float most = 0f; foreach (Sheet s in sheets) if (s.Used && !Same(s, f)) { float over = (time - s.Next) / s.Every; if (over >= 0f && (late == null || over > most)) { late = s; most = over; } }
                if (late == null) return; late.Next = Mathf.Max(late.Next + late.Every * slow, time); Draw(late, f);
            }
        }

        /// <summary>The missile warning's picture is drawn only when it is another one: with 60 pictures a second the two pages a frame are about used up already.</summary>
        private static bool Same(Sheet s, Flight f) => (s.Page == CockpitFit.Cmws || s.Page >= CockpitFit.Flares) && s.Key == KeyOf(s.Page, f) && s.Picture.IsCreated();
        private static int KeyOf(int page, Flight f) => page == CockpitFit.Flares ? f.Flares : f.Warner != null ? f.Warner.Key : -1;

        private void Bright(Sheet s)
        {
            float plain = s.Page == CockpitFit.Cmws ? light * warner : light; s.Paint.SetColor(emission, new Color(plain, plain, plain, 1f)); for (int i = 0; i < s.Own.Length; i++) if (s.Own[i] != null) { float l = light * level[i]; s.Own[i].SetColor(emission, new Color(l, l, l, 1f)); }
        }
        /// <summary>The big displays may show the same picture, each as bright as it is set: a paint of its own for each.</summary>
        private Material PaintOf(Sheet s, int screen)
        {
            if (CockpitFit.Screens[screen].page >= 0) return s.Paint; int big = Big(screen); if (big >= s.Own.Length) return s.Paint;
            if (s.Own[big] == null) { s.Own[big] = new Material(s.Paint) { name = s.Paint.name + " on " + (big + 1), hideFlags = HideFlags.HideAndDontSave }; Bright(s); } return s.Own[big];
        }

        private Sheet Find(int page, int screen)
        {
            for (int i = 0; i < sheets.Count; i++) if (sheets[i].Page == page) return sheets[i]; var at = CockpitFit.Screens[screen];
            var t = new RenderTexture(at.wide, at.high, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = $"{Heli.Key} display {page}", hideFlags = HideFlags.HideAndDontSave, useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear, anisoLevel = 8, wrapMode = TextureWrapMode.Clamp };
            // The game's own screen material can glow for certain; without it the plain version of the paint, which GunGlow found in the build.
            Material m = paint != null && paint.HasProperty("_EmissionMap") ? new Material(paint) : GunGlow.Make(Dress.Paint("screen")); m.name = $"{Heli.Key} display {page}"; m.hideFlags = HideFlags.HideAndDontSave; m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", t); m.SetTextureScale("_EmissionMap", Vector2.one); m.SetTextureOffset("_EmissionMap", Vector2.zero); m.SetTexture("_BaseMap", null); m.SetColor("_BaseColor", new Color(0.01f, 0.011f, 0.013f, 1f));
            var s = new Sheet { Page = page, W = at.wide, H = at.high, Every = Pace(page), Picture = t, Paint = m }; sheets.Add(s); if (light < 0f) light = Day * CockpitFit.DisplayLight; Bright(s); Draw(s, reader.Now); return s;
        }

        private void Draw(Sheet s, Flight f)
        {
            if (!s.Picture.IsCreated()) s.Picture.Create(); s.Key = KeyOf(s.Page, f);
            ink.Begin(s.W, s.H);
            switch (s.Page)
            {
                case CockpitFit.Cdu1: Pages.Console(ink, f, false, s.W, s.H); break; case CockpitFit.Cdu2: Pages.Console(ink, f, true, s.W, s.H); break; case CockpitFit.Standby: Pages.Standby(ink, f, s.W, s.H); break; case CockpitFit.Compass: Pages.SmallCompass(ink, f, s.W, s.H); break;
                case CockpitFit.Cmws: Pages.Warner(ink, f.Warner, s.W, s.H); break; case CockpitFit.FuelWindow: Pages.SmallFuel(ink, f, s.W, s.H); break; case CockpitFit.Clock: Pages.Time(ink, f, s.W, s.H); break; case CockpitFit.Flares: Pages.Left(ink, f.Flares, s.W, s.H); break; default: if (s.Page >= CockpitFit.Radio) Pages.Radio(ink, s.Page - CockpitFit.Radio + 1, s.W, s.H); else Pages.Draw(ink, f, s.Page); break;
            }
            ink.End(s.Picture, Pages.Ground);
        }

        /// <summary>
        /// The left pane of the game's own screen: target camera, landing camera or radar, as the game switches them. It is the part of the picture that the base's middle screen shows (read from its mesh and from
        /// the prefab tacScreen_AttackHelo1: pane 500 x 381 at 3.5, 130 of 1024 x 512).
        /// </summary>
        private void Sight(Flight f)
        {
            f.SightPart = new Rect(0.0044f, 0.2559f, 0.4868f, 0.7402f); TacScreen tac = game; if (tac == null) { if (Time.unscaledTime < nextTac) return; nextTac = Time.unscaledTime + 1f; Cockpit c = craft.GetComponentInChildren<Cockpit>(true) ?? craft.cockpit.GetComponentInChildren<Cockpit>(true); game = tac = c != null ? c.tacScreen : null; }
            bool lost = craft.targetCam == null; f.Sight = !lost && tac != null && tac.cam != null ? (Texture)tac.cam.targetTexture ?? tac.renderTexture : null; if (f.Sight == null && tac != null && !lost && !fail) { fail = true; Heli.WarnOnce($"{Heli.Key}: the game's target screen has no picture."); }
        }
        // lost: the game takes its target camera out when the nose is shot off.
        private TacScreen game; private float nextTac;
    }
}
