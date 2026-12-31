using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Cysharp.Threading.Tasks;
using HarmonyLib;
using Mirage;
using Mirage.Serialization;
using NuclearOption.Networking;
using NuclearOption.Networking.Authentication;
using UnityEngine;

namespace HeliKit
{
    /// <summary>
    /// The helicopter in multiplayer, when the host wants it. The host greets everybody who joins, before he sends the map: which mod, which version, and the names of all the game's numbered things in his order. A game without the mod passes over that without an error.
    /// One with the same version puts its own list into the host's order, for aircraft and weapons travel as numbers, and answers. Who has not answered well by the time he is ready to come in is told why and shown out: his game could not make the helicopter.
    /// Nothing is sent to a host who did not greet: his game would count that as an error. Everything else of the helicopter travels as the game sends any aircraft; only hits go in our own bundles (Claim).
    /// </summary>
    internal static class Online
    {
        /// <summary>The host's wish; counts from the next game he opens.</summary>
        internal static bool Wanted;
        internal static string Version = "";
        /// <summary>This game, as host or guest, is one with the helicopter.</summary>
        internal static bool On { get; private set; }
        /// <summary>It may be used in the game that runs now: always alone, together only where the host has it.</summary>
        internal static bool Allowed => GameManager.gameState != GameState.Multiplayer || On;
        /// <summary>Ropes, soldiers and the men in the doors send nothing to others: only for playing alone.</summary>
        internal static bool Alone => GameManager.gameState != GameState.Multiplayer;

        internal struct Hello { public string Mod, Version; public int Hash; public byte[] Names; }
        internal struct Answer { public string Mod, Version, Problem; }
        internal struct Hit { public uint Unit; public Vector3 At, Speed; public byte Station; }
        internal struct Hits { public string Mod; public uint By; public Hit[] All; }

        private static readonly Dictionary<INetworkPlayer, string> guests = new Dictionary<INetworkPlayer, string>();      // his problem, "" for none
        private static readonly List<(INetworkPlayer who, float when)> leaving = new List<(INetworkPlayer, float)>();
        private static List<INetworkDefinition> before; private static List<INetworkDefinition> ordered;

        /// <summary>Once, before any of it is used. The game's own messages are written by code made when it was built; ours has to say itself how.</summary>
        internal static void Begin()
        {
            Writer<Hello>.Write = (w, m) => { w.WriteString(m.Mod); w.WriteString(m.Version); w.WriteInt32(m.Hash); w.WriteBytesAndSize(m.Names); };
            Reader<Hello>.Read = r => new Hello { Mod = r.ReadString(), Version = r.ReadString(), Hash = r.ReadInt32(), Names = r.ReadBytesAndSize() };
            Writer<Answer>.Write = (w, m) => { w.WriteString(m.Mod); w.WriteString(m.Version); w.WriteString(m.Problem); };
            Reader<Answer>.Read = r => new Answer { Mod = r.ReadString(), Version = r.ReadString(), Problem = r.ReadString() };
            Writer<Hits>.Write = (w, m) => { w.WriteString(m.Mod); w.WriteUInt32(m.By); w.WriteByte((byte)m.All.Length); foreach (Hit h in m.All) { w.WriteUInt32(h.Unit); w.WriteVector3(h.At); w.WriteVector3(h.Speed); w.WriteByte(h.Station); } };
            Reader<Hits>.Read = r => { var m = new Hits { Mod = r.ReadString(), By = r.ReadUInt32() }; m.All = new Hit[Mathf.Min(r.ReadByte(), Most)]; for (int i = 0; i < m.All.Length; i++) m.All[i] = new Hit { Unit = r.ReadUInt32(), At = r.ReadVector3(), Speed = r.ReadVector3(), Station = r.ReadByte() }; return m; };
        }

        // --- the host

        internal static void HostStarts(NetworkManagerNuclearOption net)
        {
            serving = true; guests.Clear(); leaving.Clear(); purses.Clear(); On = Wanted && Registry.Registered; fired.Clear(); Registry.Last(); if (!On) return;
            IMessageReceiver to = net.Server.MessageHandler; to.RegisterHandler<Answer>(Answered, false); to.RegisterHandler<Hits>(Claimed, false);
        }

        internal static void Greet(INetworkPlayer p)
        {
            if (!On || p.IsHost) return;
            try { p.Send(new Hello { Mod = Heli.Key, Version = Version, Hash = Registry.Hash, Names = Pack(Names(Encyclopedia.i.IndexLookup)) }); }
            catch (Exception e) { guests[p] = $"The host could not tell you about its {Heli.Name}: {e.Message}"; Heli.Log.LogError($"{Heli.Key}: {e}"); }
        }

        private static void Answered(INetworkPlayer p, Answer a)
        {
            if (a.Mod != Heli.Key || guests.ContainsKey(p)) return;      // one answer each
            string wrong = Short(a.Problem); if (wrong == "" && a.Version != Version) wrong = $"This host has {Heli.Name} {Version}, you have {Short(a.Version)}. Both need the same version."; guests[p] = wrong;
            Heli.Log.LogInfo($"{Heli.Key}: {p} has {Heli.Name} {Short(a.Version)}{(wrong == "" ? "" : ", but: " + wrong)}.");
        }

        private static string Short(string s) => s == null ? "" : s.Length > 300 ? s.Substring(0, 300) : s;

        /// <summary>He has loaded the map. His answer came before that, or it never will: messages keep their order, and he was greeted before the map was sent.</summary>
        internal static bool Welcome(INetworkPlayer p)
        {
            if (!On || p.IsHost) return true; if (guests.TryGetValue(p, out string problem) && problem == "") return true;
            if (leaving.Any(l => l.who == p)) return false;
            string why = problem ?? $"This host plays with the mod {Heli.Name} {Version}. You need the same version to join.";
            Heli.Log.LogInfo($"{Heli.Key}: {p} cannot join: {(problem ?? "no answer, so without the mod")}"); p.Send(new NetworkAuthenticatorNuclearOption.AuthFailReason { Reason = why }); leaving.Add((p, Time.unscaledTime + 3f)); return false;
        }

        // --- the guest

        internal static void GuestStarts(NetworkManagerNuclearOption net) { if (!net.Server.Active) { On = false; Registry.Last(); ((IMessageReceiver)net.Client.MessageHandler).RegisterHandler<Hello>(Greeted, true); } }

        private static void Greeted(INetworkPlayer host, Hello h)
        {
            if (h.Mod != Heli.Key) return; string wrong;
            try { wrong = Join(h); } catch (Exception e) { Heli.Log.LogError($"{Heli.Key}: {e}"); wrong = $"{Heli.Name} could not be set up for this host: {e.Message}"; }
            On = wrong == null; Heli.Log.LogInfo($"{Heli.Key}: the host plays with {Heli.Name} {h.Version}. {(On ? "Here too." : wrong)}"); host.Send(new Answer { Mod = Heli.Key, Version = Version, Problem = wrong ?? "" });
        }

        private static string Join(Hello h)
        {
            if (h.Version != Version) return $"This host has {Heli.Name} {h.Version}, you have {Version}. Both need the same version.";
            if (!Registry.Registered) return $"{Heli.Name} did not load in your game.";
            if (h.Hash != Registry.Hash) return $"{Heli.Name} has another network number here than at the host. Other mods are in the way.";
            Encyclopedia e = Encyclopedia.i; string[] theirs = Unpack(h.Names); List<INetworkDefinition> now = Order(e.IndexLookup, Names(e.IndexLookup), theirs, out List<string> missing, out bool same);
            string own = missing.FirstOrDefault(n => n.Contains(":" + Heli.Key)); if (own != null) return $"Your {Heli.Name} lacks {own}.";
            if (missing.Count > 0) Heli.Log.LogWarning($"{Heli.Key}: the host has {missing.Count} things this game does not: {string.Join(", ", missing.Take(12))}");
            if (same) return null;
            before ??= e.IndexLookup.ToList(); Put(e, now); ordered = now; Heli.Log.LogInfo($"{Heli.Key}: aircraft and weapons are numbered as at the host, {now.Count} of them."); return null;
        }

        internal static void Put(Encyclopedia e, List<INetworkDefinition> list) { e.IndexLookup.Clear(); e.IndexLookup.AddRange(list); for (int i = 0; i < list.Count; i++) if (list[i] != null) list[i].LookupIndex = i; }

        internal static void Over()
        {
            On = serving = false; guests.Clear(); leaving.Clear(); purses.Clear(); claims.Clear(); fired.Clear();
            Encyclopedia e = Encyclopedia.i; if (before != null && e != null && e.IndexLookup.Count >= ordered.Count && ordered.SequenceEqual(e.IndexLookup.Take(ordered.Count))) Put(e, before.Concat(e.IndexLookup.Skip(ordered.Count)).ToList());      // unless the game made its list anew
            before = ordered = null;
        }

        // --- the numbered list

        /// <summary>A name for each, the same in every game: kind and key, and a count where two are called the same.</summary>
        internal static string[] Names(IReadOnlyList<INetworkDefinition> list)
        {
            var seen = new Dictionary<string, int>(); var names = new string[list.Count];
            for (int i = 0; i < names.Length; i++)
            {
                INetworkDefinition d = list[i]; string n = d == null ? "" : d.GetType().Name + ":" + (d is IHasJsonKey k && !string.IsNullOrEmpty(k.JsonKey) ? k.JsonKey : ((UnityEngine.Object)d).name); if (n == "") { names[i] = n; continue; }
                seen.TryGetValue(n, out int c); seen[n] = c + 1; names[i] = c == 0 ? n : n + "#" + c;
            }
            return names;
        }

        /// <summary>What we have in his order; a gap for what we lack, and at the end what he lacks.</summary>
        internal static List<T> Order<T>(IReadOnlyList<T> have, string[] names, string[] theirs, out List<string> missing, out bool same) where T : class
        {
            var at = new Dictionary<string, int>(); for (int i = 0; i < names.Length; i++) if (names[i] != "") at[names[i]] = i;
            var now = new List<T>(theirs.Length); var used = new bool[names.Length]; missing = new List<string>();
            foreach (string n in theirs) if (n != "" && at.TryGetValue(n, out int i)) { now.Add(have[i]); used[i] = true; } else { now.Add(null); if (n != "") missing.Add(n); }
            for (int i = 0; i < names.Length; i++) if (!used[i] && have[i] != null) now.Add(have[i]);
            same = now.Count == have.Count; for (int i = 0; same && i < now.Count; i++) same = ReferenceEquals(now[i], have[i]); return now;
        }

        internal static byte[] Pack(string[] names)
        {
            var to = new MemoryStream(); using (var z = new GZipStream(to, System.IO.Compression.CompressionLevel.Optimal, true)) { byte[] b = Encoding.UTF8.GetBytes(string.Join("\n", names)); z.Write(b, 0, b.Length); } return to.ToArray();
        }
        internal static string[] Unpack(byte[] b)
        {
            using var z = new GZipStream(new MemoryStream(b), CompressionMode.Decompress); var to = new MemoryStream(); var part = new byte[8192];
            for (int n; (n = z.Read(part, 0, part.Length)) > 0;) { to.Write(part, 0, n); if (to.Length > 4 << 20) throw new InvalidDataException("the host's list is too long"); }
            return Encoding.UTF8.GetString(to.ToArray()).Split('\n');
        }

        // --- hits
        // A guest's game tells the host of every bullet that hit, each as a call of its own, and lets 20 a second through; the rest is lost. One of our miniguns hits a hundred times a second. So ours go bundled, with a purse of their own.

        private const int Most = 60; private const float PerSecond = 260f, Purse = 1000f;
        private static readonly Dictionary<Unit, List<Hit>> claims = new Dictionary<Unit, List<Hit>>(); private static readonly Dictionary<INetworkPlayer, (float left, float at)> purses = new Dictionary<INetworkPlayer, (float, float)>();

        /// <summary>True when the hit is taken care of here.</summary>
        internal static bool Claim(Unit by, Unit hit, Vector3 at, Vector3 speed, WeaponInfo with)
        {
            if (!On || by.IsServer || !by.HasAuthority || hit == null || !Heli.Is(by)) return false;
            int s = by.weaponStations.FindIndex(w => w.WeaponInfo == with); if (s < 0 || s > 255) return false;
            if (!claims.TryGetValue(by, out List<Hit> list)) claims[by] = list = new List<Hit>(); list.Add(new Hit { Unit = hit.persistentID.Id, At = at, Speed = speed, Station = (byte)s }); return true;
        }

        private static void Claimed(INetworkPlayer p, Hits m)
        {
            if (m.Mod != Heli.Key || !UnitRegistry.TryGetUnit(new PersistentID { Id = m.By }, out Unit by) || by == null || by.Owner != p || !Heli.Is(by)) return;
            float now = Time.unscaledTime; if (!purses.TryGetValue(p, out var purse)) purse = (Purse, now); purse.left = Mathf.Min(purse.left + (now - purse.at) * PerSecond, Purse); purse.at = now;
            foreach (Hit h in m.All)
            {
                if (purse.left < 1f) break; purse.left--;
                if (h.Station >= by.weaponStations.Count || DoorGuns.Of(by.weaponStations[h.Station].WeaponInfo) == null || !Real(h.At) || !Real(h.Speed) || !UnitRegistry.TryGetUnit(new PersistentID { Id = h.Unit }, out Unit hit) || hit == null) continue;
                Land(by, hit, h.At, h.Speed, by.weaponStations[h.Station].WeaponInfo).Forget();
            }
            purses[p] = purse;
        }
        // The game checks a hit against the shots of the last 5 s, ten of them a second for the whole aircraft: with both door guns firing one of them always got there first, and every hit of the other was refused. So ours have a list for each gun.
        private static readonly Dictionary<(uint, WeaponInfo), HitValidator.FiringLog> fired = new Dictionary<(uint, WeaponInfo), HitValidator.FiringLog>();
        internal static void Fired(BulletSim b, Transform muzzle, Vector3 speed)
        {
            if (!On || b.owner == null || b.gun == null || muzzle == null || !NetworkManagerNuclearOption.i.Server.Active || !Heli.Is(b.owner) || DoorGuns.Of(b.gun.info) == null) return;
            var k = (b.owner.persistentID.Id, b.gun.info); if (!fired.TryGetValue(k, out HitValidator.FiringLog l)) fired[k] = l = new HitValidator.FiringLog(0f); l.LogFiring(muzzle.position - Datum.origin.position, speed);
        }
        /// <summary>As the game's HitOnPhysicsFrame, with the list of this gun.</summary>
        private static async UniTask Land(Unit by, Unit hit, Vector3 at, Vector3 speed, WeaponInfo with)
        {
            await UniTask.WaitForFixedUpdate(); if (by == null || hit == null) return; Vector3 p = hit.transform.TransformPoint(at);
            if (!fired.TryGetValue((by.persistentID.Id, with), out HitValidator.FiringLog l) || !l.HitValidated(p - Datum.origin.position, speed)) { refused++; return; }
            DamageEffects.ArmorPenetrate(p, Vector3.ClampMagnitude(speed, with.muzzleVelocity * 1.5f), with.muzzleVelocity, with.pierceDamage, with.blastDamage, by.persistentID);
        }
        private static int refused, toldRefused;
        private static bool Real(Vector3 v) => !float.IsNaN(v.x + v.y + v.z) && !float.IsInfinity(v.x + v.y + v.z);

        private static bool serving, marked; private static bool? markedBefore; private static float sent;
        /// <summary>Every frame.</summary>
        internal static void Step()
        {
            // The game's own mark for games with mods, seen by everybody in the list of games.
            Registry.Bar(!Allowed);
            if (refused >= toldRefused + 100) { toldRefused = refused; Heli.Log.LogInfo($"{Heli.Key}: {refused} hits of guests refused so far."); }
            if (Wanted != marked && !serving) { if (Wanted) { markedBefore = NetworkManagerNuclearOption.ModdedServer; NetworkManagerNuclearOption.ModdedServer = true; } else NetworkManagerNuclearOption.ModdedServer = markedBefore; marked = Wanted; }
            for (int i = leaving.Count - 1; i >= 0; i--) if (Time.unscaledTime >= leaving[i].when) { INetworkPlayer p = leaving[i].who; leaving.RemoveAt(i); guests.Remove(p); if (p.IsConnected) p.Disconnect(); }      // three seconds, so that he gets to read why: Steam throws away what waits when a connection closes, and his game may stand still right after loading
            if (claims.Count == 0 || Time.unscaledTime - sent < 0.05f && Time.unscaledTime >= sent) return; sent = Time.unscaledTime;
            var now = new List<KeyValuePair<Unit, List<Hit>>>(claims); claims.Clear();      // first: whatever goes wrong in sending does not come back every frame
            NetworkManagerNuclearOption net = NetworkManagerNuclearOption.i; if (net != null && net.Client != null && net.Client.IsConnected) foreach (var c in now) if (c.Key != null) for (int i = 0; i < c.Value.Count; i += Most) net.Client.Send(new Hits { Mod = Heli.Key, By = c.Key.persistentID.Id, All = c.Value.Skip(i).Take(Most).ToArray() });
        }
        internal static void Left(INetworkPlayer p) { guests.Remove(p); purses.Remove(p); }
        /// <summary>The mod is unloading. A game together cannot go on without it: the numbers would change under it, and the next build was never greeted.</summary>
        internal static void Abandon(bool quitting)
        {
            NetworkManagerNuclearOption net = !quitting && On && !Alone ? NetworkManagerNuclearOption.i : null; bool live = net != null && (net.Server.Active || net.Client.Active);
            Wanted = false; if (marked) { NetworkManagerNuclearOption.ModdedServer = markedBefore; marked = false; }
            if (live) try { GameManager.SetDisconnectReason(new DisconnectInfo($"{Heli.Name} was reloaded. Please start or join the game again.")); net.Stop(false); } catch (Exception e) { Heli.Log.LogError($"{Heli.Key}: {e}"); }
            Over(); Registry.Bar(false);
        }
    }

    /// <summary>Pass this class to Harmony.PatchAll.</summary>
    internal static class OnlinePatch
    {
        [HarmonyPatch(typeof(NetworkManagerNuclearOption), "OnServerStarted"), HarmonyPostfix]
        private static void Opens(NetworkManagerNuclearOption __instance) => Online.HostStarts(__instance);
        [HarmonyPatch(typeof(NetworkManagerNuclearOption), "OnServerAuthenticated"), HarmonyPrefix]
        private static void Comes(INetworkPlayer player) { try { Online.Greet(player); } catch (Exception e) { Heli.Log.LogError($"{Heli.Key}: {e}"); } }
        [HarmonyPatch(typeof(NetworkManagerNuclearOption), "HandleSceneReadyMessage"), HarmonyPrefix]
        private static bool ComesIn(INetworkPlayer player) => Online.Welcome(player);
        [HarmonyPatch(typeof(NetworkManagerNuclearOption), "OnServerDisconnect"), HarmonyPostfix]
        private static void Goes(INetworkPlayer networkPlayer) => Online.Left(networkPlayer);
        [HarmonyPatch(typeof(NetworkManagerNuclearOption), "ServerStopped"), HarmonyPostfix]
        private static void Closes() => Online.Over();
        [HarmonyPatch(typeof(NetworkManagerNuclearOption), "ClientStarted"), HarmonyPostfix]
        private static void Joins(NetworkManagerNuclearOption __instance) => Online.GuestStarts(__instance);
        [HarmonyPatch(typeof(NetworkManagerNuclearOption), "ClientDisconnected"), HarmonyPostfix]
        private static void Leaves(NetworkManagerNuclearOption __instance) { if (!__instance.Server.Active) Online.Over(); }
        [HarmonyPatch(typeof(BulletSim), nameof(BulletSim.AddBullet)), HarmonyPostfix]
        private static void Shot(BulletSim __instance, Transform muzzle, Vector3 inheritedVelocity) => Online.Fired(__instance, muzzle, inheritedVelocity);
        /// <summary>A mission can give a side aircraft; ours would be a number the others do not know.</summary>
        [HarmonyPatch(typeof(FactionHQ), nameof(FactionHQ.ModifyUnitSupply)), HarmonyPrefix]
        private static bool Supply(UnitDefinition unitDefinition) => Online.Allowed || !Registry.Mine(unitDefinition);
        /// <summary>From the gunner's seat the others are told where the gun points, not where he looks: it swings after his eyes, and their copy has to have fired that way for a hit to count.</summary>
        [HarmonyPatch(typeof(Aircraft), nameof(Aircraft.SetTurretVector)), HarmonyPrefix]
        private static void Points(Aircraft __instance, byte weaponStationIndex, ref Vector3 direction) => GunSeat.Points(__instance, weaponStationIndex, ref direction);
        [HarmonyPatch(typeof(Aircraft), nameof(Aircraft.Countermeasures)), HarmonyPrefix]
        private static bool LetGo(Aircraft __instance, bool active) => active || !AutoFlares.Holds(__instance);
        [HarmonyPatch(typeof(Unit), nameof(Unit.RegisterHit)), HarmonyPrefix]
        private static bool Hits(Unit __instance, Unit hitUnit, Vector3 relativePos, Vector3 bulletVelocity, WeaponInfo weaponInfo) => !Online.Claim(__instance, hitUnit, relativePos, bulletVelocity, weaponInfo);
    }
}
