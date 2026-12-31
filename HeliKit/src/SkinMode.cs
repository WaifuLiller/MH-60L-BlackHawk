using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;

namespace HeliKit
{
    /// <summary>
    /// The mouse on the helicopter in the game's selection screen: the part it is on gets a thin line and a few words, a click takes the next version. The game leaves the left button alone there; the view turns with Free Look, the right one.
    /// Only on the helicopter in the menu (SkinPatch). After CameraStateManager (2), which places the camera.
    /// </summary>
    [DefaultExecutionOrder(5)]
    internal sealed class SkinMode : MonoBehaviour
    {
        internal SkinLook Look; internal AircraftSelectionMenu Menu;

        internal static bool On = true; internal static Action Save;      // Save: writes SkinTable.Write() to the settings
        private static SkinMode now;

        private readonly SkinPress press = new SkinPress(); private SkinPick pick; private int held = -1, stamp = -1, turns = -1; private bool stale, failed, paused, padded; private Vector2 dot, mouseWas; private ClickLook look;
        private Transform[] rides, footOn; private Vector3[] restAt; private Quaternion[] restTurn; private Renderer[] by; private int[] slot; private bool[] real;

        private void OnEnable() { now = this; }
        private void Start() { Look.Craft.weaponManager.OnWeaponsLoaded += Stale; }
        private void OnDestroy() { if (Look != null && Look.Craft != null && Look.Craft.weaponManager != null) Look.Craft.weaponManager.OnWeaponsLoaded -= Stale; Rest(); if (look != null) Destroy(look.transform.root.gameObject); look = null; if (now == this) now = null; }
        private void Stale() => stale = true;
        /// <summary>The mod is unloading.</summary>
        internal static void Abandon() { if (now != null) DestroyImmediate(now); now = null; }

        /// <summary>After a hot reload the helicopter in an open menu is still the previous build's, with its weapons: the menu makes a new one.</summary>
        internal static void Adopt(AircraftDefinition def)
        {
            try { if (CameraStateManager.cameraMode != CameraMode.selection) return; var m = FindFirstObjectByType<AircraftSelectionMenu>(); if (m != null && m.previewAircraft != null && m.previewAircraft.definition == def) m.SetSelectedType(def); }
            catch (Exception e) { Heli.Log.LogWarning($"{Heli.Key}: the open aircraft menu still shows the previous build: {e.Message}"); }
        }

        /// <summary>Nothing pointed at: the line goes, the view turns by itself again.</summary>
        private void Rest() { held = -1; press.Forget(); if (look != null) look.Off(); if (now == this || now == null) ClickPad.Unmute(); Turn(false, false); }

        private void LateUpdate()
        {
            if (failed) return;
            try { if (!On || CameraStateManager.cameraMode != CameraMode.selection || Menu == null || Menu.previewAircraft != Look.Craft || SceneSingleton<CameraStateManager>.i.selectionState.overrideView != null) { if (held >= 0 || paused) Rest(); if (look != null) look.Off(); return; } Step(); }
            catch (Exception e) { failed = true; Rest(); Heli.Log.LogError($"{Heli.Key}: the helicopter in the menu cannot be clicked: {e}"); }
        }

        private void Step()
        {
            if (!Ready()) return; Camera eye = SceneSingleton<CameraStateManager>.i.mainCamera; Rect screen = eye.pixelRect; float scale = screen.height / 1080f; bool turning = GameManager.playerInput.GetButton("Free Look"); Vector2 at = Pointer(screen, scale);
            bool inside = Application.isFocused && screen.Contains(at), over = inside && OverMenu(at); Place(); Transform t = eye.transform; float pixel = 2f * Mathf.Tan(eye.fieldOfView * 0.5f * Mathf.Deg2Rad) / screen.height; Vector2 off = at - screen.center;
            held = over || turning || !inside ? -1 : pick.Under(t.position, t.forward + (t.right * off.x + t.up * off.y) * pixel, t.right * pixel, t.up * pixel, scale, held); SkinTable.Choice c = held < 0 ? null : SkinTable.Choices[held]; bool fixedNow = c != null && !c.Loadout && ways[held] < 2;
            Turn(held >= 0, turning); bool pad = ClickPad.Button != null && ClickPad.Button.Held(ClickPad.Pads); ClickPad.Mute(held >= 0, pad);
            int clicked = press.Step(pad || Input.GetMouseButton(0), at, fixedNow ? -1 : held, over || !inside, turning, scale); if (clicked >= 0) Change(clicked);
            Draw(eye, at, scale, fixedNow);
        }

        /// <summary>The mouse, or the dot moved with the cockpit's own stick (setting Controller dot stick) until the mouse moves again.</summary>
        private Vector2 Pointer(Rect screen, float scale)
        {
            Vector2 mouse = Input.mousePosition, push = ClickPad.Stick == null ? Vector2.zero : ClickPad.Stick.Push(ClickPad.Pads); if (padded && (mouse - mouseWas).sqrMagnitude > 9f) padded = false;
            if (push == Vector2.zero) return padded ? dot : mouse; if (!padded) { padded = true; dot = screen.Contains(mouse) ? mouse : screen.center; mouseWas = mouse; }
            dot += push * (900f * Click.Speed * scale * Mathf.Min(Time.unscaledDeltaTime, 0.05f)); dot.x = Mathf.Clamp(dot.x, screen.xMin, screen.xMax - 1f); dot.y = Mathf.Clamp(dot.y, screen.yMin, screen.yMax - 1f); return dot;
        }

        /// <summary>Until the player turns it, the view goes round by itself and would carry the part away from under the mouse: it waits while one is pointed at.</summary>
        private void Turn(bool wait, bool byHand)
        {
            CameraStateManager cam = SceneSingleton<CameraStateManager>.i; CameraSelectionState s = cam == null ? null : cam.selectionState; if (s == null) return;
            if (byHand) paused = false; else if (wait && !s.manualViewMode) s.manualViewMode = paused = true; else if (!wait && paused) s.manualViewMode = paused = false;
        }

        // --- what stands where

        private static readonly Dictionary<Mesh, SkinShape> shapes = new Dictionary<Mesh, SkinShape>(); private static List<(Mesh of, Mesh use, bool pane)> todo; private static readonly List<(Mesh of, Vector3[] p, int[] t, bool pane)> read = new List<(Mesh, Vector3[], int[], bool)>(); private static Task<List<(Mesh, SkinShape)>> sorting; private static bool sorted;
        /// <summary>With Model.Unload: the shapes are the old model's.</summary>
        internal static void Forget() { shapes.Clear(); todo = null; read.Clear(); sorting = null; sorted = false; }

        /// <summary>The first time only: the shapes are read a few in each frame and sorted beside the game, half a second or so. The coarser ones where a piece has many corners.</summary>
        private bool Ready()
        {
            if (!sorted)
            {
                if (todo == null) { todo = new List<(Mesh, Mesh, bool)>(); foreach (var g in Model.Pieces.Where(p => p.Kind == "body" || p.Kind == "glass" || p.Kind == "interior" || p.Kind == "gun").GroupBy(p => Dress.Plain(p.Name))) if (g.FirstOrDefault(p => p.Lod == 0) is Model.Piece near) todo.Add((near.Mesh, (near.Mesh.vertexCount > 1500 && g.FirstOrDefault(p => p.Lod == 1) is Model.Piece far ? far : near).Mesh, near.Kind == "glass")); }
                for (int n = 0; n < 6 && todo.Count > 0; n++) { var x = todo[todo.Count - 1]; todo.RemoveAt(todo.Count - 1); read.Add((x.of, x.use.vertices, x.use.triangles, x.pane)); } if (todo.Count > 0) return false;
                if (sorting == null) { var mine = read.ToArray(); read.Clear(); sorting = Task.Run(() => mine.Select(x => (x.of, new SkinShape(x.p, new[] { x.t }, x.pane))).ToList()); }
                if (sorting.IsFaulted) throw sorting.Exception; if (!sorting.IsCompleted) return false; foreach (var (of, shape) in sorting.Result) shapes[of] = shape; sorting = null; sorted = true;
            }
            if (pick == null || stale || stamp != SkinTable.Stamp || turns != Look.Turns) Gather(); return true;
        }

        private void Gather()
        {
            stale = false; stamp = SkinTable.Stamp; turns = Look.Turns; said = -2; pick = new SkinPick(); List<SkinTable.Choice> all = SkinTable.Choices; HardpointSet[] sets = Look.Craft.weaponManager.hardpointSets; slot = all.Select(c => c.Loadout ? Array.FindIndex(sets, s => s.name == c.Place) : -1).ToArray(); ways = new int[all.Count]; real = all.Select(c => SkinTable.Real(c, SkinLook.InModel)).ToArray();
            var on = new List<Transform>(); var at = new List<Vector3>(); var turn = new List<Quaternion>(); var who = new List<Renderer>();
            void Put(Model.Piece p, Transform t, Vector3 a, Quaternion q, Renderer r) { if (!shapes.TryGetValue(p.Mesh, out SkinShape s) || t == null) return; string n = Dress.Plain(p.Name); pick.Things.Add(new SkinPick.Thing { Piece = n, Shape = s, Choice = all.FindIndex(c => c.Also.Contains(n) || c.Versions.Any(v => v.Shows.Contains(n))), Clear = p.Kind == "glass" }); on.Add(t); at.Add(a); turn.Add(q); who.Add(r); }
            for (int i = 0; i < Look.Pieces.Length; i++) if (Model.Find(Look.Pieces[i]) is Model.Piece p) Put(p, Look.Hosts[i], Look.At[i], Look.Turn[i], Look.DrawnBy[i]);
            // What hangs in the weapon places and is ours: the door guns.
            var ours = Model.Pieces.Where(p => p.Kind == "gun" && p.Lod == 0).ToDictionary(p => p.Mesh); foreach (HardpointSet s in sets) foreach (Hardpoint h in s.hardpoints) if (h.GetSpawnedPrefab() is GameObject g && g != null) foreach (MeshFilter f in g.GetComponentsInChildren<MeshFilter>()) if (f.sharedMesh != null && ours.TryGetValue(f.sharedMesh, out Model.Piece p)) Put(p, f.transform, Vector3.zero, Quaternion.identity, null);
            rides = on.ToArray(); restAt = at.ToArray(); restTurn = turn.ToArray(); by = who.ToArray(); foreach (SkinPick.Thing t in pick.Things) if (t.Choice >= 0 && !real[t.Choice]) t.Choice = -1; answer = pick.Things.Select(t => t.Choice).ToArray();
            footOn = Look.FootOn.Select((t, i) => { if (Look.FootGun[i].Length == 0) return t; int k = pick.Things.FindIndex(x => x.Piece == Look.FootGun[i]); return k < 0 ? null : rides[k]; }).ToArray();      // no such gun there: no foot
            for (int i = 0; i < Look.FootOf.Length; i++) pick.Feet.Add(new SkinPick.Foot { Choice = Look.FootOf[i], Radius = Look.FootSize[i] });
        }
        private int[] answer, ways;

        /// <summary>Parts are bodies of their own here and doors slide: asked every frame. A place the menu has greyed out does not answer, nor a choice with nothing possible now.</summary>
        private void Place()
        {
            for (int k = 0; k < ways.Length; k++) ways[k] = !real[k] ? 0 : slot[k] >= 0 ? (List(k) == null ? 0 : 2) : SkinTable.Ways(SkinTable.Choices[k], Look, SkinLook.InModel);
            for (int i = 0; i < rides.Length; i++) { SkinPick.Thing t = pick.Things[i]; if (!(t.Seen = rides[i] != null && rides[i].gameObject.activeInHierarchy && (by[i] == null || by[i].enabled))) continue; t.At = rides[i].TransformPoint(restAt[i]); t.Turn = rides[i].rotation * restTurn[i]; t.Choice = answer[i] >= 0 && ways[answer[i]] == 0 ? -1 : answer[i]; }
            for (int i = 0; i < pick.Feet.Count; i++) { SkinPick.Foot f = pick.Feet[i]; f.On = footOn[i] != null && footOn[i].gameObject.activeInHierarchy && Bare(f.Choice, i); if (f.On) f.At = footOn[i].TransformPoint(Look.FootAt[i]); }
        }
        /// <summary>Nothing of it is there to point at, so its foot counts.</summary>
        private bool Bare(int k, int foot)
        {
            SkinTable.Choice c = SkinTable.Choices[k]; int n = 0; if (ways[k] == 0) return false; if (c.Loadout) return Look.Craft.weaponManager.hardpointSets[slot[k]].mount.WeaponMount == null; int v = Look.Version(c); if (v >= 0 && c.FootOf != null) { while (foot > 0 && Look.FootOf[foot - 1] == k) { foot--; n++; } if (c.FootOf[n] != v) return false; } return v >= 0 && (c.Thin || c.Versions[v].Shows.Length == 0);
        }

        // --- the menu

        /// <summary>The menu's own list for that choice; null when it is greyed out or has nothing to choose from.</summary>
        private WeaponSelector List(int k)
        {
            List<WeaponSelector> all = Menu.loadoutSelector.weaponSelectors; int i = slot[k]; if (i < 0 || i >= all.Count) return null; if (!all[i].gameObject.activeSelf && i > 0) i--;      // the second of a pair that goes together: the first speaks for both
            WeaponSelector s = all[i]; return s != null && s.dropdown.interactable && s.dropdown.options.Count > 1 ? s : null;
        }

        /// <summary>A loadout choice is made by turning the menu's own list, which then does all it always does: weight, price, saving, hanging it up. So there is only one truth, and it reaches the helicopter that flies by the game's own way.</summary>
        private void Change(int k)
        {
            SkinTable.Choice c = SkinTable.Choices[k]; if (c.Loadout) { WeaponSelector s = List(k); if (s != null) s.dropdown.value = (s.dropdown.value + 1) % s.dropdown.options.Count; return; }
            SkinTable.Take(c, SkinTable.Next(c, Look.Version(c), 1, Look, SkinLook.InModel)); Save?.Invoke();
        }

        private int said = -2, saidAt = -1; private string words;
        private string Words(int k, bool fixedNow)
        {
            SkinTable.Choice c = SkinTable.Choices[k]; WeaponSelector s = c.Loadout ? List(k) : null; int at = fixedNow ? -9 : s != null ? s.dropdown.value : 0; if (said == k && saidAt == at) return words; said = k; saidAt = at;
            if (fixedNow) return words = c.Name + ": " + c.Why; if (s != null) return words = s.hardpointName.text + ": " + s.dropdown.options[at].text + "  >  " + s.dropdown.options[(at + 1) % s.dropdown.options.Count].text;
            int v = Look.Version(c); return words = c.Name + ": " + c.Versions[v].Name + "  >  " + c.Versions[SkinTable.Next(c, v, 1, Look, SkinLook.InModel)].Name;
        }

        private static readonly List<RaycastResult> under = new List<RaycastResult>(); private PointerEventData pointer; private readonly Vector3[] four = new Vector3[4];
        /// <summary>Is something of the menu here? Not IsPointerOverGameObject alone: whether the screen has a see-through sheet all over it cannot be read from the code. One with nothing on it that takes clicks does not count.</summary>
        private bool OverMenu(Vector2 at)
        {
            EventSystem e = EventSystem.current; if (e == null) return false; if (pointer == null) pointer = new PointerEventData(e); pointer.position = at; under.Clear(); e.RaycastAll(pointer, under);
            for (int i = 0; i < under.Count; i++)
            {
                GameObject g = under[i].gameObject; if (g == null) continue; if (!(g.transform is RectTransform q)) { if (under[i].module is UnityEngine.UI.GraphicRaycaster) return true; continue; }      // not a graphic: something in the world
                if (ExecuteEvents.GetEventHandler<IPointerClickHandler>(g) != null || ExecuteEvents.GetEventHandler<IPointerDownHandler>(g) != null) return true;
                q.GetWorldCorners(four); Canvas c = g.GetComponentInParent<Canvas>(); Camera cam = c == null || c.renderMode == RenderMode.ScreenSpaceOverlay ? null : c.worldCamera; Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, four[0]), b = RectTransformUtility.WorldToScreenPoint(cam, four[2]);
                if (Mathf.Abs((b.x - a.x) * (b.y - a.y)) < 0.8f * Screen.width * Screen.height) return true;
            }
            return false;
        }

        // --- the line and the words

        private readonly List<Vector3> some = new List<Vector3>(); private readonly List<Vector2> points = new List<Vector2>(), ring = new List<Vector2>();
        private void Draw(Camera eye, Vector2 at, float scale, bool fixedNow)
        {
            if (held < 0 && !padded) { if (look != null) look.Off(); return; } if (look == null) look = ClickLook.Make(-1);      // below the menu's own panels
            look.Begin(1f, 1f, scale); if (padded) look.Dot(at, held >= 0, true); else look.NoDot(); if (held < 0) { look.Say(null, default); look.End(); return; }
            Round(held, eye, at); SkinOutline.Grow(ring, 4f * scale); float low = at.y - 16f * scale, mid = at.x; if (ring.Count > 0) { low = float.MaxValue; mid = 0f; for (int i = 0; i < ring.Count; i++) { low = Mathf.Min(low, ring[i].y); mid += ring[i].x / ring.Count; } }
            if (!fixedNow) look.Outline(ring, press.Down ? 1f : 0f); look.Say(Words(held, fixedNow), new Vector2(mid, low - 6f * scale)); look.End();
        }

        /// <summary>The tightest line round what is there of it; of a pair, round the one on this side.</summary>
        private void Round(int choice, Camera eye, Vector2 at)
        {
            ring.Clear(); points.Clear(); Transform craft = Look.Craft.transform; bool right = craft.InverseTransformPoint(eye.transform.position).x > 0f;
            for (int i = 0; i < pick.Things.Count; i++)
            {
                SkinPick.Thing t = pick.Things[i]; if (t.Choice != choice || !t.Seen) continue; float side = craft.InverseTransformPoint(t.At + t.Turn * ((t.Shape.Low + t.Shape.High) * 0.5f)).x; if (Mathf.Abs(side) > 0.3f && side > 0f != right) continue;
                some.Clear(); t.Shape.Corners(some, 100); for (int k = 0; k < some.Count; k++) points.Add(eye.WorldToScreenPoint(t.At + t.Turn * some[k]));
            }
            if (points.Count == 0) for (int i = 0; i < pick.Feet.Count; i++) { SkinPick.Foot f = pick.Feet[i]; if (f.Choice != choice || !f.On) continue; Vector2 m = eye.WorldToScreenPoint(f.At), edge = eye.WorldToScreenPoint(f.At + eye.transform.right * f.Radius); float r = (edge - m).magnitude; if ((m - at).magnitude > r * 1.6f + 12f) continue; for (int k = 0; k < 20; k++) points.Add(m + new Vector2(Mathf.Cos(k * Mathf.PI / 10f), Mathf.Sin(k * Mathf.PI / 10f)) * r); break; }
            SkinOutline.Ring(points, ring);
        }
    }
}
