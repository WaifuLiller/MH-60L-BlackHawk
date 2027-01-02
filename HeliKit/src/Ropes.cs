using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace HeliKit
{
    /// <summary>The fast ropes as an extra in the loadout menu; set before Registry.Register. The rope's own numbers are in RopeSettings.</summary>
    internal static class RopeStore
    {
        internal static string Place, Name, Short, Text, Bar = "rope_ends", Pushed = "rope_stowed", Shut = "rope_gate", Open = "rope_gate_open";      // no Place: the helicopter has none. The files with the bar's tubes slid out, with them pushed in for flights without ropes, and with the gates the ropes hang on, shut and open; each in halves _R and _L (tools\rope_halves.py), pushed in also whole
        internal static string Bag = "rope_bag", BagEmpty = "rope_bag_empty";      // the bags they can hang in (RopeSettings.Bag): files with _L and _R, each also _lod1
        internal static string Hung = "rope_loops", Choice = "stowage";        // hung up in loops beside the door (RopeSettings.Hang): the files of the rope, of the strap round it (_tie), of the open strap (_empty) and of the tapes that fly along (_tape_top, _tape); and the clicked choice between loops, bags and floor (SkinTable), without which they are in the bags with a full cabin and on the floor else
        internal static float Mass;                                          // kg, all of it
        internal static float Again = 10f;                                   // s after dropping until new ropes lie ready, for trying them out; 0: only from the base
        internal static float DropAfter = 2.5f;                              // s after the throw before the same button lets them go
        internal static float HoverBelow = 15f, HoverSlower = 10f;           // m over the ground and m/s: from there on the rope hover may be asked for
        internal static float Stay = 180f;                                   // s a dropped rope stays
    }

    /// <summary>
    /// Two ropes ready in the cabin's doors. For the game it is a weapon with one round, so it is picked like one and the trigger works it: the first press brakes into a hover and throws both ropes, the next drops them,
    /// with men in the doors or one squad aboard the men go down by themselves, and the next press stops them (RopeOrder.cs, RopeTeam.cs).
    /// It has no value against anything, so the computer's pilots never choose it. Only ropes of the player's own helicopter are ever worked out.
    /// </summary>
    internal static class Ropes
    {
        internal static HardpointSet Place;
        internal static string Key => Heli.Key + "_ROPES";
        private static string HolderName => Heli.Key + " ropes";
        internal static RopeHeap Heap, First;      // First: the one drawn on the prefab
        private static Task<RopeHeap> coiling; private static WeaponInfo info; private static Sprite icon;

        private static Task<RopeHeap> early;
        /// <summary>The first heap takes a third of a second to coil: begun beside the game before anything else is loaded, and waited for by Fit.</summary>
        internal static void Early() { if (early == null && !string.IsNullOrEmpty(RopeStore.Place)) early = Task.Run(RopeLine.Coil); }

        internal static void Fit(Aircraft craft, AircraftDefinition basis, AircraftDefinition def, Encyclopedia e)
        {
            Place = null; if (string.IsNullOrEmpty(RopeStore.Place)) return;
            RopeSkin.Make = Read; DropHolders(); var clock = System.Diagnostics.Stopwatch.StartNew(); Early(); First = Heap = early.GetAwaiter().GetResult(); early = null; if (!Heap.Fits) First = Heap = RopeLine.Coil(); long ms = clock.ElapsedMilliseconds;
            var holder = new GameObject(HolderName); holder.SetActive(false); UnityEngine.Object.DontDestroyOnLoad(holder);
            var prefab = new GameObject(Key); prefab.transform.SetParent(holder.transform, false);

            if (info == null) info = ScriptableObject.CreateInstance<WeaponInfo>();
            // No interval: the game then hands every press straight to the weapon. All else stays at nothing, so it counts for no target.
            info.name = Key; info.hideFlags = HideFlags.HideAndDontSave; info.weaponName = RopeStore.Name; info.shortName = RopeStore.Short; info.description = RopeStore.Text; info.fireInterval = 0f; info.muzzleVelocity = 1f; info.useWeaponDoors = false; info.weaponIcon = Icon();
            WeaponMount blank = ScriptableObject.CreateInstance<WeaponMount>(), m = Stores.Entry(e, Key, blank); UnityEngine.Object.Destroy(blank);
            // Without weapon data the menu shows the text alone and not the range and warhead of a gun; the station in flight takes them from the weapon itself.
            m.prefab = prefab; m.info = null; m.mountName = RopeStore.Name; m.description = RopeStore.Text; m.sortWeapons = false; m.GearSafety = m.GroundSafety = false; m.emptyMass = m.mass = RopeStore.Mass; m.emptyCost = 0f; m.ammo = 1; m.drag = m.emptyDrag = 0f; m.RCS = m.emptyRCS = 0f;

            Renderer cabin = Dress.Drawn("cabin") ?? throw new Exception("the cabin is not drawn"); int layer = cabin.gameObject.layer; uint mask = cabin.renderingLayerMask;
            Renderer Show(string name, Mesh mesh, Material[] paint)
            {
                var g = new GameObject(name) { layer = layer }; g.transform.SetParent(prefab.transform, false); g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = paint; r.renderingLayerMask = mask; return r;
            }
            Renderer Piece(string file) { Model.Raw r = Model.Read(Files.Read(file + ".x40m"), file); return Show(file, Dress.Keep(Model.Build(r, file)), r.Names.Select(n => Dress.Paint(n)).ToArray()); }
            Renderer[] Halves(string file) => new[] { Piece(file + "_R"), Piece(file + "_L") };
            Renderer[] bar = Halves(RopeStore.Bar), shut = Halves(RopeStore.Shut), open = Halves(RopeStore.Open), home = Halves(RopeStore.Pushed); foreach (Renderer r in open.Concat(home)) r.enabled = false;
            var w = prefab.AddComponent<RopeWeapon>(); w.info = info; w.ammo = 1; w.Rearmable = false; w.Key = Heli.Key; w.Bar = bar; w.Shut = shut; w.Open = open; w.In = home; w.Lying = new Renderer[2 * RopeSkin.Parts];
            for (int i = 0; i < 2; i++) { Mesh[] lying = Lying(Heap, i == 0 ? 1 : -1); for (int k = 0; k < lying.Length; k++) w.Lying[i * RopeSkin.Parts + k] = Show("rope lying " + (i == 0 ? "right " : "left ") + k, Dress.Keep(lying[k]), Paints[k].Select(n => Dress.Paint(n)).ToArray()); }
            // Not drawn from afar.
            Renderer[] always = w.Lying.Concat(bar).Concat(shut).Concat(open).Concat(home).ToArray(), near = new Renderer[0], far = near; hangs = bagged = false;
            if (RopeSettings.Bag != null)
            {
                string[] sides = { "_L", "_R" }, files = sides.Select(s => RopeStore.Bag + s).Concat(sides.Select(s => RopeStore.BagEmpty + s)).ToArray(), missing = files.Where(n => !Files.Has(n + ".x40m")).ToArray();
                if (missing.Length > 0) Heli.Log.LogWarning($"{Heli.Key}: no {string.Join(", ", missing)}; no bags for the ropes.");
                else { Model.Raw cloth = Model.Read(Files.Read(files[1] + ".x40m"), files[1]); RopeSettings.Bag.Fit(cloth.Points.SelectMany(p => new double[] { p.x, p.y, p.z }).ToArray(), cloth.Triangles.SelectMany(t => t).ToArray()); near = files.Select(Piece).ToArray(); far = files.Select((n, i) => Files.Has(n + "_lod1.x40m") ? Piece(n + "_lod1") : near[i]).ToArray(); foreach (Renderer r in near.Concat(far)) r.enabled = false; w.Bags = near.Take(2).Concat(far.Take(2)).ToArray(); w.Bare = near.Skip(2).Concat(far.Skip(2)).ToArray(); bagged = true; }
            }
            // The loops in three steps, for the near one has 12,000 triangles a side.
            Renderer[][] step = { near, near, far };
            if (RopeSettings.Hang != null)
            {
                string[] side = { "_R", "_L" }, lods = { "", "_lod1", "_lod2" }, rope = side.SelectMany(s => lods.Select(l => RopeStore.Hung + s + l)).ToArray(), tie = side.SelectMany(s => lods.Select(l => RopeStore.Hung + "_tie" + s + l)).ToArray(), strap = side.Select(s => RopeStore.Hung + "_empty" + s).ToArray(), missing = rope.Concat(tie).Concat(strap).Concat(side.SelectMany(TapeFiles)).Where(n => !Files.Has(n + ".x40m")).ToArray();
                if (missing.Length > 0) Heli.Log.LogWarning($"{Heli.Key}: no {string.Join(", ", missing)}; the ropes cannot hang in loops.");
                else { w.Loops = rope.Select(Piece).ToArray(); w.Ties = tie.Select(Piece).ToArray(); w.Strap = strap.Select(Piece).ToArray(); foreach (Renderer r in w.Loops.Concat(w.Ties).Concat(w.Strap)) r.enabled = false; for (int l = 0; l < 3; l++) step[l] = step[l].Concat(w.Strap).Append(w.Loops[l]).Append(w.Loops[l + 3]).Append(w.Ties[l]).Append(w.Ties[l + 3]).ToArray(); hangs = true; }
            }
            var lod = prefab.AddComponent<LODGroup>(); lod.SetLODs(near.Length == 0 && !hangs ? new[] { new LOD(0.012f, always) } : hangs ? new[] { new LOD(0.10f, always.Concat(step[0]).ToArray()), new LOD(0.04f, always.Concat(step[1]).ToArray()), new LOD(0.012f, always.Concat(step[2]).ToArray()) } : new[] { new LOD(0.04f, always.Concat(near).ToArray()), new LOD(0.012f, always.Concat(far).ToArray()) }); lod.RecalculateBounds();

            AeroPart body = Dress.Get(Dress.RootName) ?? throw new Exception("no root part");
            // At the model's origin, so that the ropes' places are the model's.
            Place = Stores.Set(RopeStore.Place, null, false, new List<WeaponMount> { null, m }, body, Stores.Place(body, HolderName, Vector3.zero, Quaternion.identity), -1);
            // Without ropes the bar's tubes are pushed in. On the helicopter itself, for then there is no mount; the ropes put it away (RopeWeapon).
            var pushed = new GameObject(PushedName); pushed.transform.SetParent(Place.hardpoints[0].transform, false); Renderer inside = Piece(RopeStore.Pushed); inside.transform.SetParent(pushed.transform, false); Dress.ByChoice(RopeStore.Pushed, inside.transform);
            var lod2 = pushed.AddComponent<LODGroup>(); lod2.SetLODs(new[] { new LOD(0.012f, new[] { inside }) }); lod2.RecalculateBounds();
            Heli.Log.LogInfo($"{Heli.Key}: fast ropes of {Heap.Length:0.0} m coiled in {ms} ms.");
        }

        internal static string PushedName => Heli.Key + " rope bar pushed in";
        /// <summary>The materials of RopeSkin's three parts, as they are in the files.</summary>
        internal static readonly string[][] Paints = { new[] { "rope" }, new[] { "rope", "rope_metal" }, new[] { "rope_metal" } };
        private static readonly Dictionary<string, Model.Raw> read = new Dictionary<string, Model.Raw>();
        private static RopePiece Read(string file, bool end)
        {
            if (!read.TryGetValue(file, out Model.Raw r)) { read[file] = r = Model.Read(Files.Read(file + ".x40m"), file); if (!r.Names.SequenceEqual(Paints[end ? 2 : 1])) throw new Exception(file + " has other materials: " + string.Join(", ", r.Names)); }
            return new RopePiece(r.Points, r.Normals, r.Tangents, r.Uvs, r.Triangles, end);
        }

        internal static Mesh[] Lying(RopeHeap h, int side)
        {
            int n = h.Nx.Length; var t = new RopeSkin(n, h.Length); for (int i = 0; i < n; i++) t.At[i] = new Vector3((float)h.Nx[i] * side, (float)h.Ny[i], (float)(h.Nz[i] + RopeSettings.Apart * side)); t.Build(Vector3.forward, null); t.Free(false); return Enumerable.Range(0, RopeSkin.Parts).Select(k => t[k]).ToArray();
        }

        /// <summary>After a change of the rope's numbers the heap has to be coiled anew; beside the game, for it takes a moment. True once a new one is there.</summary>
        internal static bool Coiled()
        {
            if (coiling == null) { if (Heap.Fits) return false; coiling = Task.Run(RopeLine.Coil); return false; }
            if (!coiling.IsCompleted) return false; Task<RopeHeap> t = coiling; coiling = null;
            if (t.IsFaulted) { Heli.Log.LogError($"{Heli.Key}: the ropes could not be coiled with these numbers, the old ones stay: {t.Exception.GetBaseException()}"); return false; }
            Heap = t.Result; return true;
        }

        private static readonly RopeHeap[] packed = new RopeHeap[2];
        /// <summary>The rope as it lies in the bag on that side, laid when it is first asked for: a few milliseconds.</summary>
        internal static RopeHeap Packed(int side) { int i = side > 0 ? 0 : 1; if (packed[i] == null || !packed[i].Fits || packed[i].Bag != RopeSettings.Bag) packed[i] = RopeLine.Pack(side); return packed[i]; }

        private static readonly RopeHeap[] hung = new RopeHeap[2];
        /// <summary>The rope as it hangs in loops on that side; its shape is ready made (RopeHang).</summary>
        internal static RopeHeap Hung(int side) { int i = side > 0 ? 0 : 1; if (hung[i] == null || !hung[i].Fits || hung[i].Hang != RopeSettings.Hang) hung[i] = RopeLine.Hung(side); return hung[i]; }
        private static bool hangs, bagged;
        /// <summary>There are loops to hang up: their files, and a rope of the length they were made for.</summary>
        internal static bool Hangs => hangs && RopeSettings.Hang != null && RopeSettings.Hang.Length == RopeSettings.Length;

        /// <summary>Can the ropes of this helicopter be put away like that now: "loops", "bags" or "floor". Never without ropes; on the floor only where the cabin leaves room for them.</summary>
        internal static bool Can(Component craft, string way)
        {
            if (craft == null || !craft.TryGetComponent(out HeliBody b) || b.Roped == null) return false; return RopeWays.Can(way, craft.TryGetComponent(out ChoiceLook l) && l.Full, Hangs, bagged);
        }

        private static string[] TapeFiles(string side) => new[] { RopeStore.Hung + "_tape_top" + side, RopeStore.Hung + "_tape" + side };
        /// <summary>What is taped to a rope out of the loops and flies along with it.</summary>
        internal static RopePiece[] Tapes(int side) => TapeFiles(side > 0 ? "_R" : "_L").Select(f => { if (!read.TryGetValue(f, out Model.Raw r)) read[f] = r = Model.Read(Files.Read(f + ".x40m"), f); return new RopePiece(r.Points, r.Normals, r.Tangents, r.Uvs, r.Triangles, false); }).ToArray();

        /// <summary>A bar with two ropes hanging from it.</summary>
        private static Sprite Icon()
        {
            if (icon != null) return icon; const int w = 128, h = 64; var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = Key + " icon", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp }; var c = new Color32[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                float a = Mathf.Clamp01(3.5f - Mathf.Abs(y - 56f)) * Mathf.Clamp01(57f - Mathf.Abs(x - 63.5f)); if (y < 57 && y > 3) foreach (int s in new[] { -1, 1 }) a = Mathf.Max(a, Mathf.Clamp01(3.2f - Mathf.Abs(x - 63.5f - s * (40f + 5f * Mathf.Sin((56 - y) * 0.13f) * (56 - y) / 53f))));
                c[y * w + x] = new Color32(255, 255, 255, (byte)(255 * a));
            }
            t.SetPixels32(c); t.Apply(false, true); icon = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f)); icon.name = t.name; icon.hideFlags = HideFlags.HideAndDontSave; return icon;
        }

        internal static WeaponMount[] Remove(Encyclopedia e)
        {
            DropHolders();
            if (!Encyclopedia.WeaponLookup.TryGetValue(Key, out WeaponMount m) || m == null) return Array.Empty<WeaponMount>();
            e.weaponMounts.Remove(m); Encyclopedia.WeaponLookup.Remove(Key);
            return new[] { m };
        }

        private static void DropHolders()
        {
            foreach (GameObject g in Resources.FindObjectsOfTypeAll<GameObject>()) if (g != null && g.name == HolderName && g.transform.parent == null) UnityEngine.Object.Destroy(g);
        }
    }

    /// <summary>Hangs in the cabin with the ropes: keeps the doors open, takes the trigger, throws and drops.</summary>
    internal sealed class RopeWeapon : Weapon, IRopes
    {
        public string Key; public Renderer[] Lying; public Renderer[] Bar = new Renderer[0], Shut = new Renderer[0], Open = new Renderer[0], In = new Renderer[0]; private bool swung; public Renderer[] Bags = new Renderer[0], Bare = new Renderer[0], Loops = new Renderer[0], Ties = new Renderer[0], Strap = new Renderer[0]; private GameObject pushed; private bool emptied;      // Loops, Ties: right in three steps, then left; Strap: right, left
        private enum Way { Floor, Bags, Loops }      // how they are put away
        private Way how; private SkinLook skin; private bool mine, hung; private int stamp = -1, turns = -1; private readonly bool[] open = new bool[2];      // open: the strap on that side
        private enum Now { Ready, Braking, Out, Gone }
        private int one;      // 0: a rope in each door; 1 only in the right one, -1 only in the left: before the other hangs a weapon (StubWings.Before)
        private bool Has(int i) => one == 0 || one > 0 == (i == 0);      // 0: right, 1: left
        // --- for the way out on foot (GetOut.cs)
        internal bool Lies => now == Now.Ready; internal bool Flying => now == Now.Out; internal bool Hanging { get { foreach (RopeFlight f in flying) if (f != null && f.Held) return true; return false; } }
        private bool aside;      // the heaps no longer lie in the doorway
        /// <summary>Men go out through the doors: ropes that are out go, those lying in the doorways are hung up beside them for good.</summary>
        internal void Aside() { if (now == Now.Out) Drop("Ropes dropped"); if (aside) return; aside = true; if (now == Now.Ready) { Choose(); Relay(); Show(); } }
        private ChoiceLook look; private bool outR, outL;      // as last told to it
        public bool Out(int side) { int i = side > 0 ? 0 : 1; return now == Now.Out && i < flying.Count && flying[i] != null; }
        /// <summary>Belts across the door make way for a rope that is out (Dress.Choice.Yields).</summary>
        private void Tell() { bool r = Out(1), l = Out(-1); if (r == outR && l == outL) return; outR = r; outL = l; if (look != null) look.Show(); }
        private Now now; private float since; private Trigger trigger; private HeliBody doors; private Aircraft craft; private readonly List<RopeFlight> flying = new List<RopeFlight>(); private readonly Mesh[] own = new Mesh[2 * RopeSkin.Parts]; private bool shown = true;

        public override int GetAmmoLoaded() => ammo;
        public override int GetAmmoTotal() => ammo;
        public override int GetFullAmmo() => 1;
        public override void SetAmmoLevel(float ratio) { if (ratio > 0.5f) Refill(); else if (now == Now.Ready || now == Now.Braking) { if (now == Now.Braking && RopeHover.For(craft)) RopeHover.Now.Leave(); now = Now.Gone; ammo = 0; since = 0f; Gate(false); Emptied(); } }
        public override void Rearm(int ammoToRearm, WeaponStation weaponStation) { if (ammoToRearm > 0) Refill(); }

        public override void AttachToHardpoint(Aircraft aircraft, Hardpoint hardpoint, WeaponMount weaponMount)
        {
            base.AttachToHardpoint(aircraft, hardpoint, weaponMount); craft = aircraft; look = craft.GetComponent<ChoiceLook>(); skin = craft.GetComponent<SkinLook>();
            // A rope hangs from outside its door, so that one cannot be shut with it.
            doors = aircraft.GetComponent<HeliBody>(); Sides(); if (doors != null) { doors.OpenAtOnce(this, one == 0 ? CabinDoors.Both : one > 0 ? CabinDoors.Right : CabinDoors.Left); doors.Roped = this; }
            Transform t = hardpoint.transform != null ? hardpoint.transform.Find(Ropes.PushedName) : null; if (t != null) { pushed = t.gameObject; pushed.SetActive(false); }
            craft.weaponManager.OnWeaponsLoaded += Loaded;
        }

        /// <summary>Which doors have a rope: StubWings has looked at the whole loadout before anything of it was hung up.</summary>
        private void Sides() { if (craft.TryGetComponent(out StubWings w)) one = w.Before(1) ? -1 : w.Before(-1) ? 1 : 0; }

        /// <summary>The whole loadout hangs now, so it is known how much room the cabin leaves. ChoiceLook, on the helicopter itself, has heard it before this.</summary>
        private void Loaded() { Sides(); if (now != Now.Ready) { Show(); return; } Choose(); Relay(); Show(); }

        /// <summary>How they are put away: as clicked, and as it is possible here. Only for ropes that lie ready; those that are out keep it until there are new ones.</summary>
        private void Choose()
        {
            stamp = SkinTable.Stamp; turns = skin != null ? skin.Turns : 0; hung = Ropes.Hangs; if (skin != null) { if (mine && !skin.Mine) return; mine = skin.Mine; }      // one the player has left stays as it was
            SkinTable.Choice c = skin != null ? SkinTable.Find(RopeStore.Choice) : null; int v = c != null ? skin.Version(c) : SkinTable.None; string way = RopeWays.Of(v >= 0 ? c.Versions[v].Id : null, aside || look != null && look.Full, hung, Bags.Length > 0);
            how = way == "loops" ? Way.Loops : way == "bags" ? Way.Bags : Way.Floor;
        }
        private bool Stale => stamp != SkinTable.Stamp || hung != Ropes.Hangs || skin != null && turns != skin.Turns;

        private void Emptied() { emptied = open[0] = open[1] = true; Show(); }
        /// <summary>What is seen of them. The loops are a shape of their own, with the eye and the splice of the lying rope above them; they give way to the ropes in the air like the heap on the floor, and the strap stays closed until its loops fall.</summary>
        private void Show()
        {
            Ends(); bool loops = how == Way.Loops, bags = how == Way.Bags; for (int i = 0; i < Lying.Length; i++) On(Lying[i], shown && Has(i / RopeSkin.Parts) && (!loops || i % RopeSkin.Parts == 1)); for (int i = 0; i < Loops.Length; i++) { On(Loops[i], loops && shown && Has(i / 3)); On(Ties[i], loops && !open[i / 3] && Has(i / 3)); } for (int i = 0; i < Strap.Length; i++) On(Strap[i], loops && open[i] && Has(i));
            for (int i = 0; i < Bags.Length; i++) { On(Bags[i], bags && !emptied && Has(1 - i % 2)); On(Bare[i], bags && emptied && Has(1 - i % 2)); }      // left, right, and the same from afar
        }
        private static void On(Renderer r, bool on) { if (r != null) r.enabled = on; }
        private RopeHeap From(int i) => how == Way.Loops ? !Ropes.Hangs ? lies[i] : Ropes.Hung(i == 0 ? 1 : -1) : how == Way.Bags ? Ropes.Packed(i == 0 ? 1 : -1) : Ropes.Heap;      // 0: right

        /// <summary>The gates the eyes hang on: letting go is letting them swing down.</summary>
        private void Gate(bool shut) { swung = !shut; Ends(); }
        /// <summary>The bar's tubes stand out over the doors that have a rope; over the other one the tube is pushed in, as it is without ropes.</summary>
        private void Ends() { for (int i = 0; i < Bar.Length; i++) { bool has = Has(i); On(Bar[i], has); On(In[i], !has); On(Shut[i], has && !swung); On(Open[i], has && swung); } }

        private bool Mine => craft != null && !craft.disabled && craft.LocalSim && GameManager.IsLocalAircraft(craft) && GameManager.gameState != GameState.Multiplayer;

        /// <summary>The game calls this in every frame the trigger is held: only a new press counts.</summary>
        public override void Fire(Unit owner, Unit target, Vector3 inheritedVelocity, WeaponStation station, GlobalPosition aimpoint)
        {
            bool held = trigger.Held; trigger.Down(); if (held || !Mine) return; weaponStation = station;
            if (now == Now.Ready)
            {
                // On the ground they just fall out of the door.
                if (!HoverSettings.On || !HoverSettings.Works || craft.radarAlt < 1f) { Throw(); return; }
                string no = RopeHover.Against(craft); if (no != null) { Say(no); return; }
                if (RopeHover.Start(craft)) { now = Now.Braking; since = 0f; Say("Rope hover: ropes when steady"); } else Throw();
            }
            else if (now == Now.Braking) { now = Now.Ready; since = 0f; if (RopeHover.For(craft)) RopeHover.Now.Leave(); Say("Rope hover off"); }
            else if (now == Now.Out && order != null) { if (since > 0.5f) order.Press(team.Aboard); if (order.Now == RopeOrder.Stage.Stopped) team.Halt(); }
            else if (now == Now.Out && since > RopeStore.DropAfter) Drop("Ropes dropped");
        }

        // --- the men
        private RopeTeam team; private RopeOrder order; private float stuck, told; private float asks;      // order: only while ropes are out that were thrown with men aboard

        private const float Lowest = 2.5f;      // m over the ground: below that there is nothing to slide, and the ropes work as without men
        private RopeOrder.Door Door(int side)
        {
            RopeFlight f = flying[side > 0 ? 0 : 1]; return new RopeOrder.Door { There = team.There(side), Sill = team.Sill(side), Waiting = f != null ? team.Waiting(side) : 0, Taken = team.Taken(side), Hangs = team.Hangs(side), Follow = team.Follow(side), Near = f != null && team.Near(f), Ready = f != null && f.Settled && !f.Wet && team.Steady && craft.radarAlt > Lowest };
        }

        /// <summary>While the ropes are out. Every way to let them go with men about leads through RopeOrder, which does so only with nobody on them; what is left is the loss of the helicopter.</summary>
        private void Send()
        {
            team.Ways(one); RopeOrder.Door r = Door(1), l = Door(-1); bool wetR = Wet(0), wetL = Wet(1); bool gone = order.Step(Time.deltaTime, trigger.Held, team.Steady && !((wetR || flying[0] == null) && (wetL || flying[1] == null)), r, l, out bool goR, out bool goL); string say = order.Said(); if (say != null) { Say(say); Note(say); }
            if (gone) { Drop((team.Aboard == 0 ? "All men down, ropes dropped" : "Ropes dropped") + (RopeHover.For(craft) && !RopeHover.Now.Leaving && !GunSeat.In(craft) ? ", hover off" : "")); return; }
            // The heaps on the floor are gone and the ropes out of the way before anybody in the cabin gets up; each side for itself.
            if (!order.Up) team.Sit(); else for (int i = 0; i < 2; i++) if (flying[i] != null && flying[i].Out) team.Up(i == 0 ? 1 : -1);
            team.Hold(order.Up && order.Now == RopeOrder.Stage.Stopped); if (order.Now == RopeOrder.Stage.Ending) team.Halt(); if (goR) { team.Go(1, flying[0]); Note("right man goes"); } if (goL) { team.Go(-1, flying[1]); Note("left man goes"); } if (RopeHover.For(craft)) RopeHover.Now.Men = team.Hanging;
            // It stays on the screen until he decides: the game takes a text away after 3 s, and without a press nobody goes on.
            if (order.Now == RopeOrder.Stage.Stopped && Time.time > asks) { asks = Time.time + 2f; Say(RopeOrder.Stop); }
            // Why nobody moves.
            bool hangs = team.Hanging, waits = order.Now == RopeOrder.Stage.Going && r.Waiting + l.Waiting > 0 && !r.Taken && !l.Taken && !r.Ready && !l.Ready, still = team.Steady, sea = !hangs && order.Now == RopeOrder.Stage.Going && (wetR && r.Waiting > 0 || wetL && l.Waiting > 0), wet = false, high = false; foreach (RopeFlight f in flying) if (f != null && f.Held && f.Wet) wet = true; foreach (RopeFlight f in flying) if (f != null && f.Held && f.Lies <= 0.3f) high = true; stuck = hangs && (!still || high || wet) || waits || sea ? stuck + Time.deltaTime : 0f;
            if (stuck > 1f && Time.time > told) { if (!still) { told = Time.time + 6f; Say(hangs ? "Men on the ropes: hold still" : "Men wait: hold still"); } else if (hangs) { told = Time.time + 6f; Say(wet ? "Men on the ropes: water below" : "Men on the ropes: go lower"); } else if (sea) { told = Time.time + 10f; Say(ExitOrder.Water); } else if (since > 5f) { told = Time.time + 6f; Say(craft.radarAlt > Lowest ? "Men wait: too high for the ropes" : craft.TryGetComponent(out GetOut g) && g.Stands ? "Fire: men get out on foot" : "Men wait: go higher"); } }
        }

        /// <summary>That rope hangs over water: nobody goes down there.</summary>
        private bool Wet(int i) => flying[i] != null && flying[i].Settled && flying[i].Wet;

        /// <summary>New men when it has stood on the ground for a while.</summary>
        private void Board()
        {
            if (team.Boards(now != Now.Out && Mine)) Say("New men aboard");
        }

        private void Note(string text) => Heli.Log.LogInfo($"{Key} ropes, {since:0.0} s after the throw: {text}; {team.Aboard} aboard, {craft.radarAlt:0.0} m up.");
        private void Say(string text) { if (SceneSingleton<AircraftActionsReport>.i != null) SceneSingleton<AircraftActionsReport>.i.ReportText(text, 3f); }

        private void Count(int n) { ammo = n; if (weaponStation != null) { weaponStation.AccountAmmo(); weaponStation.Updated(); } }

        private void Throw()
        {
            if (OtherSquads.OnRope(craft)) { Say("Another squad is on its ropes"); return; }
            now = Now.Out; since = 0f; Transform space = hardpoint.transform;      // not this object, which stands at the same place: with another loadout it goes, and somebody may still hang on the rope
            Rigidbody body = hardpoint.part.rb != null ? hardpoint.part.rb : craft.rb;
            RotorShaft rotor = FindObjectsByType<RotorShaft>(FindObjectsSortMode.None).FirstOrDefault(r => r.aircraft == craft && r.TryGetComponent(out RotorTune _));
            double[][] men = look != null && look.Room.Length > 0 ? look.Room : look == null || look.Full ? RopeSettings.Full : Array.Empty<double[]>();      // nobody is in an empty cabin's way
            if (team == null) team = RopeTeam.Roped(craft, look, space); if (team != null) { team.Ways(one); men = team.Room(men); } order = team != null && team.Aboard > 0 && craft.radarAlt > Lowest ? new RopeOrder() : null; stuck = told = asks = 0f;
            RopeHands[] by = RopeHands.Two(new System.Random());
            for (int i = 0; i < 2; i++)
            {
                if (!Has(i)) { flying.Add(null); continue; }
                // A root object of the scene: the game takes those along when it moves its world.
                var g = new GameObject(Key + " fast rope") { layer = Lying[0].gameObject.layer }; var f = g.AddComponent<RopeFlight>(); flying.Add(f); f.Begin(craft, body, space, rotor, From(i), i == 0 ? 1 : -1, Lying.Skip(i * RopeSkin.Parts).Take(RopeSkin.Parts).ToArray(), men, by[i]);
            }
            string what = one == 0 ? "Ropes out" : one > 0 ? "Right rope out" : "Left rope out"; Tell(); Say(RopeHover.For(craft) ? what + ": stick moves the spot" : what);
        }

        private void Drop(string text)
        {
            now = Now.Gone; since = 0f; order = null; if (team != null) { team.Hold(false); team.Sit(); } foreach (RopeFlight f in flying) if (f != null) f.Drop(); flying.Clear(); Tell(); Count(0); Gate(false); if (!emptied) Emptied(); if (text != null) Say(text);
            if (RopeHover.For(craft)) { if (craft.disabled) RopeHover.Now.Stop(); else RopeHover.Now.Leave(); }
        }

        private void Refill()
        {
            if (now != Now.Gone) return; now = Now.Ready; since = 0f; Count(1); Gate(true); shown = true; emptied = open[0] = open[1] = false; Choose(); Relay(); Show();
        }

        private void Update()
        {
            since += Time.deltaTime; if (craft == null) return; Tell(); if (team != null && team.Closed) { team = null; order = null; } if (team != null) Board();
            if (now != Now.Out) { if (how == Way.Floor) Ropes.Coiled(); if ((now == Now.Ready || now == Now.Braking) && Stale) { Choose(); Relay(); Show(); } else if (now == Now.Ready && (lies[0] != From(0) || lies[1] != From(1))) Relay(); }      // none lie there once they are dropped: new ones are chosen anew (Refill)
            switch (now)
            {
                case Now.Braking:
                    if (craft.disabled || !IsAttached() || !RopeHover.For(craft) || RopeHover.Now.Leaving) { now = Now.Ready; if (RopeHover.For(craft) && !RopeHover.Now.Leaving) RopeHover.Now.Stop(); break; }
                    if (RopeHover.Now.Ready) Throw(); break;
                case Now.Out:
                    // The heap goes as soon as the ropes in the air are drawn in its place.
                    if (shown && flying.All(f => f == null || f.Drawn)) { shown = false; Show(); }
                    if (how == Way.Loops && !emptied) for (int i = 0; i < 2; i++) if (!open[i] && (flying[i] == null || flying[i].Empty)) { open[i] = true; Show(); }      // each strap by itself: one man is quicker
                    if (!emptied && flying.All(f => f == null || f.Empty)) Emptied();
                    if (craft.disabled || !IsAttached()) Drop(null); else if (order != null) Send(); break;
                case Now.Gone: if (shown) { shown = false; Show(); } if (RopeStore.Again > 0f && since > RopeStore.Again && Mine) { Refill(); Say("New ropes ready"); } break;
            }
        }

        private readonly RopeHeap[] lies = { Ropes.First, Ropes.First };
        /// <summary>The heap drawn anew after its numbers changed.</summary>
        private void Relay()
        {
            for (int i = 0; i < 2; i++) { RopeHeap h = From(i); if (h == lies[i]) continue; lies[i] = h; Mesh[] fresh = Ropes.Lying(h, i == 0 ? 1 : -1); for (int k = 0; k < fresh.Length; k++) { int j = i * RopeSkin.Parts + k; Mesh old = own[j]; own[j] = fresh[k]; Lying[j].GetComponent<MeshFilter>().sharedMesh = own[j]; if (old != null) Destroy(old); } }
        }

        /// <summary>With another loadout the game hangs up the new ropes before the old ones are gone (Destroy waits for the end of the frame): the doors and the bar are then the new ones' already.</summary>
        private void OnDestroy() { if (RopeHover.For(craft)) RopeHover.Now.Stop(); if (craft != null && craft.weaponManager != null) craft.weaponManager.OnWeaponsLoaded -= Loaded; team?.Close(); foreach (RopeFlight f in flying) if (f != null) f.Leave(); foreach (Mesh m in own) if (m != null) Destroy(m); if (doors == null) return; doors.LetGo(this); if (doors.Roped == this) { doors.Roped = null; if (look != null) look.Show(); if (pushed != null) pushed.SetActive(true); } if (skin != null) skin.Look(); }      // last: only now may doors clicked shut be shut again
    }

    /// <summary>
    /// One rope outside. After each of the game's physics steps the rope takes one too, from where the helicopter was to where it is now; that runs beside the game and is ready when the picture is drawn.
    /// The game draws the helicopter between its last two steps, so the rope is drawn there as well.
    /// </summary>
    internal sealed class RopeFlight : MonoBehaviour
    {
        private RopeLine line; private Rope rope; private Aircraft craft; private Rigidbody body; private Transform space; private RotorShaft rotor; private Vector3 at; private Quaternion turn; private Vector3 origin, eye;
        private RopePiece[] tapes = Array.Empty<RopePiece>(); private MeshRenderer[] taped = Array.Empty<MeshRenderer>(); private bool tapesOn;      // only out of the loops
        private RopeSkin tube; private readonly MeshRenderer[] look = new MeshRenderer[RopeSkin.Parts]; private readonly MeshFilter[] shape = new MeshFilter[RopeSkin.Parts]; private Vector3[] neat; private Task work; private float still, dropped, begun; private bool asleep, sails, stepped, broken, packed; private readonly Dictionary<Collider, bool> own = new Dictionary<Collider, bool>();
        internal bool Drawn { get; private set; }
        internal bool Empty { get; private set; }      // nothing of it is left in the bag; a rope off the floor never was in one
        private static readonly WaitForFixedUpdate after = new WaitForFixedUpdate();

        internal void Begin(Aircraft craft, Rigidbody body, Transform space, RotorShaft rotor, RopeHeap heap, int side, Renderer[] like, double[][] men, RopeHands by)
        {
            this.craft = craft; this.body = body; this.space = space; this.rotor = rotor; origin = Datum.originPosition; eye = new Vector3((float)RopeSettings.EyeX * side, (float)RopeSettings.EyeY, (float)(RopeSettings.EyeZ + RopeSettings.Apart * side));
            // The body is where physics has it, the shapes are drawn a little behind: the way from one to the other must not go through the world.
            Transform b = body.transform; at = b.InverseTransformPoint(space.position); turn = Quaternion.Inverse(b.rotation) * space.rotation;
            StubWings wings = craft.GetComponent<StubWings>();
            line = new RopeLine(heap, side) { Men = men, Wings = wings != null ? wings.Boxes() : Array.Empty<double[]>() }; rope = line.Rope; line.Time = Time.time; RopePose p = Pose(); Vector3 v = Speed(p); line.Start(heap, p, v.x, v.y, v.z, by); walls = new bool[rope.N / Every + 1]; wallN = new Vector3[walls.Length]; wallAt = new RaycastHit[walls.Length];
            tube = new RopeSkin(rope.N + 1, heap.Length); begun = Time.time + (float)by.Wait; packed = heap.Bag != null || heap.Hang != null; neat = Enumerable.Range(0, rope.N + 1).Select(i => new Vector3((float)(heap.Nx[i] - heap.X[i]) * side, (float)(heap.Ny[i] - heap.Y[i]), (float)(heap.Nz[i] - heap.Z[i]))).ToArray();
            for (int i = 0; i < RopeSkin.Parts; i++)
            {
                GameObject g = gameObject; if (i > 0) { g = new GameObject("part " + i) { layer = gameObject.layer }; g.transform.SetParent(transform, false); }
                shape[i] = g.AddComponent<MeshFilter>(); MeshRenderer r = look[i] = g.AddComponent<MeshRenderer>(); r.sharedMaterials = like[i].sharedMaterials; r.renderingLayerMask = like[i].renderingLayerMask; r.enabled = false;
            }
            if (heap.Hang != null)
            {
                tapes = Ropes.Tapes(side); Material paint = Dress.Paint(RopeStore.Hung);
                taped = tapes.Select(t => { var g = new GameObject("tape") { layer = gameObject.layer }; g.transform.SetParent(transform, false); g.AddComponent<MeshFilter>().sharedMesh = t.Mesh; MeshRenderer r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = paint; r.renderingLayerMask = like[0].renderingLayerMask; r.enabled = false; return r; }).ToArray();
            }
            StartCoroutine(Loop());
        }

        /// <summary>Lets it go. Whoever hangs on it falls: only for a lost helicopter, else see that nobody does.</summary>
        internal void Drop() { leaves = false; if (line == null || line.Dropped) return; Join(); line.Drop(); dropped = Time.time; foreach (RopeMan m in riders) m.Fall(); riders.Clear(); }
        /// <summary>Lets it go as soon as nobody is on it; at once with a lost helicopter.</summary>
        internal void Leave() { if (riders.Count == 0 || craft == null || craft.disabled) Drop(); else leaves = true; }

        // --- the men on it
        private readonly List<RopeMan> riders = new List<RopeMan>(); private bool leaves; private Vector3 middle; private float lying; private readonly double[] manAt = new double[4], manKg = new double[4], manShare = new double[4];
        /// <summary>It hangs from the helicopter and is worked out and drawn, so it moves the men on it (RopeMen moves the others).</summary>
        internal bool Carries => line != null && !line.Dropped && stepped && !broken;
        internal float Free { get; private set; }      // m from the eye to where it first lies on the ground
        internal bool Held { get { foreach (RopeMan m in riders) if (m.Roper.OnRope) return true; return false; } }
        internal float Lies => (float)rope.Length - Free;
        internal bool Wet { get; private set; }      // no ground or deck where it comes down
        /// <summary>Off the floor and out of the door: no bag tells when the last of a heap has gone, but three seconds are enough for it.</summary>
        internal bool Out => Drawn && Empty && Carries && (packed || Time.time - begun > 3f);
        /// <summary>Out of the bag, and its end has been on the ground for a second.</summary>
        internal bool Settled => Drawn && Empty && Carries && lying > 1f;
        internal Vector3 Foot => Point(Free);
        /// <summary>As it is drawn, but for the men's boots.</summary>
        internal Vector3 Point(float s) => middle + RopeBend.At(tube.At, (float)rope.Link, s);
        internal void Board(RopeMan m) => riders.Add(m);
        internal void Room(double[][] men) { Join(); line.Men = men; }

        /// <summary>For the next step. Roper gives his pull in men's weights, the rope wants it for each kilogram that hangs on it.</summary>
        private void Bear() { int n = 0; if (!line.Dropped) foreach (RopeMan m in riders) if (n < manAt.Length && m.Roper.Load > 0f) { manAt[n] = m.Roper.Hands; manKg[n] = m.Roper.Load; manShare[n++] = m.Roper.Weight * Roper.Man / m.Roper.Load; } rope.Bear(n, manAt, manKg, manShare); }

        /// <summary>All men first, by the rope as it hangs; then their boots bend it.</summary>
        private void Carry(Vector3 mid)
        {
            float dt = Time.deltaTime, link = (float)rope.Link; middle = mid; if (line.Dropped) return; Free = RopeBend.Free(tube.At, mid, rope.Floor, link); lying = Lies > 1.2f ? lying + dt : 0f; Wet = RopeTeam.Water(craft, Foot + Vector3.up);
            // The first is the lowest: each bends the rope as those under him have left it, so the line between two men is straight.
            for (int i = 0; i < riders.Count; i++) riders[i].Step(dt);
            for (int i = 0; i < riders.Count; i++) { RopeMan m = riders[i]; float next = 99f; foreach (RopeMan o in riders) if (o != m && o.Roper.Hands > m.Roper.Hands) next = Mathf.Min(next, o.Roper.Hands); m.Push(tube.At, mid, rope.Floor, link, Free, next, dt); if (m.Off()) riders.RemoveAt(i--); }
        }

        private RopePose Pose()
        {
            Quaternion q = body.rotation; Vector3 p = body.position + q * at; q *= turn; Vector3 x = q * Vector3.right, y = q * Vector3.up, z = q * Vector3.forward;
            return new RopePose { Px = p.x, Py = p.y, Pz = p.z, Xx = x.x, Xy = x.y, Xz = x.z, Yx = y.x, Yy = y.y, Yz = y.z, Zx = z.x, Zy = z.y, Zz = z.z };
        }
        private Vector3 Speed(in RopePose p) => body.GetPointVelocity(new Vector3((float)p.Px, (float)p.Py, (float)p.Pz));

        private void Join()
        {
            if (work == null) return; Task w = work; work = null;
            try { w.Wait(); } catch (Exception e) { if (!broken) Heli.Log.LogError($"{Heli.Key}: a fast rope stopped: {e.GetBaseException()}"); broken = true; }
        }

        /// <summary>The game moves its whole world now and then so that the camera stays near its middle.</summary>
        private void Follow()
        {
            Vector3 now = Datum.originPosition, s = now - origin; origin = now; if (s == Vector3.zero) return;
            rope.Shift(s.x, s.y, s.z); line.Old.Px += s.x; line.Old.Py += s.y; line.Old.Pz += s.z; line.New.Px += s.x; line.New.Py += s.y; line.New.Pz += s.z;
        }

        private IEnumerator Loop() { while (true) { yield return after; if (broken) { Destroy(gameObject); yield break; } if (!asleep) Step(Time.fixedDeltaTime); } }

        private void Step(float dt)
        {
            if (dt <= 0f || Datum.origin == null) return; Join(); if (broken) return; Follow(); LevelInfo level = NetworkSceneSingleton<LevelInfo>.i;
            bool there = craft != null && body != null && !craft.disabled; if (!there) Drop();
            line.Old = line.New;
            if (there)
            {
                line.New = Pose(); Vector3 v = Speed(line.New); line.Sx = v.x; line.Sy = v.y; line.Sz = v.z; double x = line.New.Px - line.Old.Px, y = line.New.Py - line.Old.Py, z = line.New.Pz - line.Old.Pz;
                if (x * x + y * y + z * z > 25) { line.Old = line.New; if (!line.Dropped) { rope.Shift(x, y, z); } }      // put somewhere else by the game: the rope goes along
                line.GroundY = craft.transform.position.y - craft.radarAlt - craft.definition.spawnOffset.y;
            }
            else { line.New.Py += 1e5; line.Old = line.New; }
            // The still air wash of a lifting disc at this thrust.
            float thrust = there && rotor != null ? Mathf.Max(rotor.GetThrust(), 0f) : 0f; double want = Math.Sqrt(thrust / (2 * Math.Max(there ? craft.airDensity : 1f, 0.1f) * Math.PI * RopeSettings.Radius * RopeSettings.Radius)); line.Induced += (want - line.Induced) * (stepped ? Math.Min(1, dt / 0.4) : 1);
            line.Time += dt; line.OffX = origin.x; line.OffY = origin.y; line.OffZ = origin.z; Wind(level); Look(dt);
            Empty = line.Empty; if (!there) line.Let(); if (line.Dropped && stepped) Rest(dt); stepped = true; Bear(); double d = dt; work = Task.Run(() => line.Step(d));
        }

        /// <summary>The game's wind and gusts at four places along the rope, evenly in between.</summary>
        private void Wind(LevelInfo level)
        {
            Vector3 mean = level != null ? level.GetWind() : Vector3.zero; line.Wx = mean.x; line.Wy = mean.y; line.Wz = mean.z; int n = rope.N; Vector3 a = At(0, level);
            for (int k = 0; k < 3; k++) { int i0 = n * k / 3, i1 = n * (k + 1) / 3; Vector3 b = At(i1, level); for (int i = i0; i <= i1; i++) { Vector3 w = Vector3.Lerp(a, b, (i - i0) / (float)(i1 - i0)); line.Ax[i] = w.x; line.Ay[i] = w.y; line.Az[i] = w.z; } a = b; }
        }
        private Vector3 At(int i, LevelInfo level) => level != null ? level.GetWind(P(i).ToGlobalPosition()) : Vector3.zero;
        private Vector3 P(int i) => new Vector3((float)rope.X[i], (float)rope.Y[i], (float)rope.Z[i]);

        // --- the ground

        private const int Every = 4; private const float Above = 0.6f, Below = 2.4f; internal static readonly int Hard = ~((int)PhysicsLayers.ExclusionZonesMask | (int)PhysicsLayers.IgnoreCollisionsMask | (int)PhysicsLayers.MusicAreaMask);
        private bool[] walls; private Vector3[] wallN; private RaycastHit[] wallAt;

        /// <summary>A ray down for every fourth point, and for each one where something is near; and one ahead of what moves, for walls. The helicopter's own hull is the boxes in RopeSettings.</summary>
        private void Look(float dt)
        {
            Rope.Face floor = rope.Floor, wall = rope.Wall; Array.Clear(floor.Has, 0, floor.Has.Length); Array.Clear(wall.Has, 0, wall.Has.Length); float sea = Datum.LocalSeaY;
            for (int g = 0; g < walls.Length; g++)
            {
                int i = g * Every, last = Mathf.Min(i + Every - 1, rope.N); Vector3 p = P(i);
                bool any = Cast(p + Vector3.up * Above, Vector3.down, Above + Below, out RaycastHit h); if (!any && p.y - sea < Below) any = true;
                if (any) for (int k = i; k <= last; k++)
                {
                    Vector3 q = P(k); bool hit = k == i ? h.collider != null : Cast(q + Vector3.up * Above, Vector3.down, Above + Below, out h);
                    if (hit && h.point.y > sea) Put(floor, k, h.normal, h.point, h.rigidbody); else if (q.y - sea < Below) Put(floor, k, Vector3.up, new Vector3(q.x, sea, q.z), null);      // it floats: 1.2 kg to the metre in 1.5 litres
                }
                var v = new Vector3((float)rope.Vx[i], (float)rope.Vy[i], (float)rope.Vz[i]); float speed = v.magnitude; bool beside;
                if (walls[g]) beside = Cast(p + wallN[g] * Above, -wallN[g], 2f * Above, out h); else { v /= Mathf.Max(speed, 1e-3f); beside = speed > 0.3f && Cast(p - v * 0.1f, v, 0.25f + speed * dt * 1.5f, out h); }
                // Slowly over an edge: from the next place looked at on either side towards this one, along the rope.
                for (int o = Every; !beside && o >= -Every; o -= 2 * Every) { int c = i + o; if (c < 0 || c > rope.N) continue; Vector3 e = P(c), to = p - e; float far = to.magnitude; beside = far > 0.05f && Cast(e, to / far, far, out h) && h.normal.y < 0.6f && h.normal.y > -0.9f; }
                walls[g] = beside && h.normal.y < 0.6f && h.normal.y > -0.9f; if (walls[g]) { wallN[g] = h.normal; wallAt[g] = h; }
            }
            // Over the edge of a roof some points are behind both the roof and the wall: the way out is through the nearer face. Rope lying on the roof is behind the wall below as well, but not under the roof.
            for (int g = 0; g < walls.Length; g++) for (int o = -1; o <= 1; o++)
            {
                int from = g + o; if (from < 0 || from >= walls.Length || !walls[from]) continue; Vector3 n = wallAt[from].normal, at = wallAt[from].point;
                for (int k = g * Every, last = Mathf.Min(k + Every - 1, rope.N); k <= last; k++)
                {
                    Vector3 q = P(k); float behind = Vector3.Dot(at - q, n) + Half, under = floor.Has[k] ? (float)(floor.At[k] - floor.Nx[k] * q.x - floor.Ny[k] * q.y - floor.Nz[k] * q.z) + Half : float.MaxValue; bool nearer = behind < under;
                    if (behind > 0f ? !nearer || behind > (o == 0 ? 0.6f : 0.3f) : o != 0) continue; if (behind > 0f && under > 0f) floor.Has[k] = false; Put(wall, k, n, at, wallAt[from].rigidbody);
                }
            }
        }
        private const float Half = (float)Rope.Thick / 2;

        private static void Put(Rope.Face f, int i, Vector3 n, Vector3 at, Rigidbody on)
        {
            Vector3 v = on != null ? on.GetPointVelocity(at) : Vector3.zero; f.Has[i] = true; f.Nx[i] = n.x; f.Ny[i] = n.y; f.Nz[i] = n.z; f.At[i] = (double)n.x * at.x + (double)n.y * at.y + (double)n.z * at.z; f.Mx[i] = v.x; f.My[i] = v.y; f.Mz[i] = v.z;
        }

        private bool Cast(Vector3 from, Vector3 way, float length, out RaycastHit hit)
        {
            for (int k = 0; k < 6; k++)
            {
                if (!Physics.Raycast(from, way, out hit, length, Hard, QueryTriggerInteraction.Ignore)) return false; if (!Own(hit.collider)) return true;
                float gone = hit.distance + 0.02f; from += way * gone; length -= gone; if (length <= 0f) break;      // through the own helicopter
            }
            hit = default; return false;
        }
        private bool Own(Collider c)
        {
            if (own.TryGetValue(c, out bool o)) return o; if (craft == null) return false; UnitPart p = c.GetComponentInParent<UnitPart>(); return own[c] = p != null ? p.parentUnit == craft : c.transform.IsChildOf(craft.transform);
        }

        /// <summary>A dropped rope that has come to rest is only a shape on the ground; after a while it goes.</summary>
        private void Rest(float dt)
        {
            double most = 0; bool moves = false; for (int i = 0; i <= rope.N; i++) { double v = Math.Abs(rope.X[i] - rope.Ox[i]) + Math.Abs(rope.Y[i] - rope.Oy[i]) + Math.Abs(rope.Z[i] - rope.Oz[i]); if (v > most) most = v; moves |= rope.Floor.Has[i] && Math.Abs(rope.Floor.Mx[i]) + Math.Abs(rope.Floor.Mz[i]) > 0.05; }
            sails = moves; still = most < 0.05 * dt && !moves ? still + dt : 0f;
        }

        // --- the look

        private void LateUpdate()
        {
            if (line == null) return; if (line.Dropped && Time.time - dropped > RopeStore.Stay) { Destroy(gameObject); return; }
            if (asleep || !stepped) return; Join(); if (broken || Datum.origin == null) return; Follow();
            float a = Mathf.Clamp01((Time.time - Time.fixedTime) / Mathf.Max(Time.fixedDeltaTime, 1e-4f)); var first = new Vector3((float)(rope.Ox[0] + (rope.X[0] - rope.Ox[0]) * a), (float)(rope.Oy[0] + (rope.Y[0] - rope.Oy[0]) * a), (float)(rope.Oz[0] + (rope.Z[0] - rope.Oz[0]) * a));
            // The last hair between the rope's top and the eye as it is drawn is taken up over the first 3 m.
            Vector3 off = !line.Dropped && space != null ? space.TransformPoint(eye) - first : Vector3.zero; if (off.sqrMagnitude > 1f) off = Vector3.zero; Vector3 mid = P(rope.N / 2);
            for (int i = 0; i <= rope.N; i++)
            {
                double x = rope.Ox[i] + (rope.X[i] - rope.Ox[i]) * a - mid.x, y = rope.Oy[i] + (rope.Y[i] - rope.Oy[i]) * a - mid.y, z = rope.Oz[i] + (rope.Z[i] - rope.Oz[i]) * a - mid.z; float w = Mathf.Max(0f, 1f - i * (float)rope.Link / 3f);
                tube.At[i] = new Vector3((float)x + off.x * w, (float)y + off.y * w, (float)z + off.z * w);
            }
            // Out of the neat stack into the rope the hands have hold of, over the first moment of the throw.
            float stack = 1f - Mathf.SmoothStep(0f, 1f, (Time.time - begun) / 0.30f); if (stack > 0f && space != null) for (int i = 0; i <= rope.N; i++) tube.At[i] += space.TransformVector(neat[i]) * stack;
            Round(mid); Carry(mid); transform.position = mid; CameraStateManager cam = SceneSingleton<CameraStateManager>.i;
            // The skin takes most of the work: out of sight it is bent only now and then, so that a cut to another camera finds it nearly right; and once more before it goes to sleep, as it stays like that.
            if (Drawn && unseen < 8 && !Tired && !Visible(cam, mid)) { unseen++; Bounds room = tube.Unseen(); foreach (RopePiece t in tapes) t.Within(room); After(); return; }
            unseen = 0; tube.Build(line.Dropped || space == null ? new Vector3((float)line.New.Zx, (float)line.New.Zy, (float)line.New.Zz) : space.forward, cam != null ? cam.transform.position - mid : (Vector3?)null);
            for (int i = 0; i < RopeSkin.Parts; i++) { Mesh now = tube[i]; if (shape[i].sharedMesh != now) shape[i].sharedMesh = now; if (!Drawn) look[i].enabled = true; }
            if (tapes.Length > 0) { bool see = cam == null || (cam.transform.position - mid).sqrMagnitude < 60f * 60f; if (see) foreach (RopePiece t in tapes) t.Build(tube.Tube, (float)rope.Length); if (see != tapesOn) { tapesOn = see; foreach (MeshRenderer r in taped) r.enabled = see; } }
            Drawn = true; After();
        }

        private bool Tired => still > 1f || line.Dropped && Time.time - dropped > 0.5f * RopeStore.Stay;
        private int unseen; private static readonly Plane[] planes = new Plane[6]; private static Camera planesOf; private static int planesAt = -1;
        /// <summary>By any camera or as a shadow in the last picture, or by the main one now, with a wide margin for its own movement.</summary>
        private bool Visible(CameraStateManager cam, Vector3 mid)
        {
            foreach (MeshRenderer r in look) if (r.isVisible) return true; if (tapesOn) foreach (MeshRenderer r in taped) if (r.isVisible) return true;
            Camera eye = cam != null ? cam.mainCamera : null; if (eye == null) return true; if (planesAt != Time.frameCount || planesOf != eye) { planesAt = Time.frameCount; planesOf = eye; GeometryUtility.CalculateFrustumPlanes(eye, planes); }
            Bounds b = tube.Tube.Room(); b.center += mid; b.Expand(4f); return GeometryUtility.TestPlanesAABB(planes, b);
        }

        private void After()
        {
            if (leaves && riders.Count == 0) Drop();
            if (sails && line.Dropped && Time.time - dropped > 0.5f * RopeStore.Stay) { Destroy(gameObject); return; }      // on a ship under way: asleep it would stay in the air behind it
            if (Tired) asleep = true;
        }

        private Vector3[] eased = Array.Empty<Vector3>();
        /// <summary>A real rope never bends tighter than about four of its thicknesses, but the points of one on the ground come to lie in corners. Only the drawn shape is eased there, by a few centimetres.</summary>
        private void Round(Vector3 mid)
        {
            Vector3[] p = tube.At; int n = rope.N; if (eased.Length != n + 1) eased = new Vector3[n + 1];
            for (int k = 0; k < 6; k++)
            {
                bool any = false; Array.Copy(p, eased, n + 1);
                for (int i = 7; i < n; i++)
                {
                    if (!rope.Floor.Has[i]) continue; Vector3 q = p[i], a = q - p[i - 1], b = p[i + 1] - q; double h = rope.Floor.Nx[i] * (q.x + mid.x) + rope.Floor.Ny[i] * (q.y + mid.y) + rope.Floor.Nz[i] * (q.z + mid.z) - rope.Floor.At[i]; float low = Mathf.Clamp01((0.45f - (float)h) / 0.3f); if (low <= 0f) continue;
                    float turn = 1f - Vector3.Dot(a, b) / Mathf.Max(a.magnitude * b.magnitude, 1e-6f), w = Mathf.Clamp01((turn - 0.18f) / 0.25f) * low * 0.7f; if (w <= 0f) continue; any = true; eased[i] = Vector3.Lerp(q, (p[i - 1] + p[i + 1]) * 0.5f, w * 0.5f);
                }
                if (!any) break; Array.Copy(eased, p, n + 1);
            }
        }

        private void OnDestroy() { Join(); foreach (RopeMan m in riders) m.Fall(); riders.Clear(); if (tube != null) tube.Free(); foreach (RopePiece t in tapes) Destroy(t.Mesh); }
    }
}
