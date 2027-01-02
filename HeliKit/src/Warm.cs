using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace HeliKit
{
    /// <summary>
    /// Mono turns a method into machine code when it is called for the first time, on the spot: the first man on a rope cost one picture 10 to 16 ms, the first shot of a door gun 20. Here that is done while the mod loads.
    /// What needs no engine is done beside the game; the rest on the game's own thread, a little in each picture, for a class may ask the engine for something when it is set up.
    /// </summary>
    internal static class Warm
    {
        // All of them run without the engine in MH60\tools\ropertest: only such a class may stand here.
        private static readonly Type[] beside = { typeof(Pose), typeof(Turn), typeof(Figure), typeof(Stance), typeof(Roper), typeof(Cabin), typeof(Run), typeof(Kneel), typeof(March), typeof(Trail), typeof(Squad), typeof(DoorGap), typeof(Rope), typeof(RopeLine), typeof(RopeBend) };
        private static readonly Type[] here =
        {
            typeof(RopeFlight), typeof(RopeTube), typeof(RopePiece), typeof(RopeSkin), typeof(RopeTeam), typeof(RopeMan), typeof(RopeMen), typeof(RopeOrder), typeof(RopeWeapon), typeof(GroundMen),
            typeof(GunFire), typeof(FxGun), typeof(ShellGun), typeof(ShellLook), typeof(GunMotion), typeof(TracerHost), typeof(Tracers), typeof(FarSpeaker), typeof(CabinSound),
            typeof(CockpitLife), typeof(CockpitDisplays), typeof(CockpitReader), typeof(Ink), typeof(Pages)
        };
        private const double Budget = 2;      // ms in one picture; a single long method may take more
        private static Task work; private static Queue<MethodBase> left; private static int refused; private static string why;

        /// <summary>When everything is loaded: what the classes set up for themselves may use the soldiers' files and the mod's numbers.</summary>
        internal static void Begin() { if (work != null) return; work = Task.Run(() => { foreach (MethodBase m in beside.SelectMany(All)) One(m); }); left = new Queue<MethodBase>(here.SelectMany(All)); }

        /// <summary>Once a picture.</summary>
        internal static void Step()
        {
            if (left == null) return; var w = Stopwatch.StartNew(); while (left.Count > 0 && w.Elapsed.TotalMilliseconds < Budget) One(left.Dequeue());
            if (left.Count > 0 || !work.IsCompleted) return; left = null; if (work.IsFaulted) { refused++; why = work.Exception.GetBaseException().ToString(); }
            if (refused > 0) Heli.Log.LogWarning($"{Heli.Key}: {refused} methods could not be made ready, they are at their first use: {why}"); else Heli.Log.LogInfo($"{Heli.Key}: ropes, soldiers, guns and displays made ready.");
        }

        internal static IEnumerable<MethodBase> All(Type t)
        {
            const BindingFlags Own = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly; if (t.ContainsGenericParameters) yield break;
            foreach (MethodBase m in t.GetMethods(Own).Cast<MethodBase>().Concat(t.GetConstructors(Own & ~BindingFlags.Static))) if (!m.IsAbstract && !m.ContainsGenericParameters && (m.GetMethodImplementationFlags() & (MethodImplAttributes.InternalCall | MethodImplAttributes.Runtime)) == 0) yield return m;
            foreach (Type inner in t.GetNestedTypes(Own)) foreach (MethodBase m in All(inner)) yield return m;
        }
        /// <summary>RuntimeHelpers.PrepareMethod does nothing in Mono; asking for the address compiles it.</summary>
        internal static void One(MethodBase m) { try { m.MethodHandle.GetFunctionPointer(); } catch (Exception e) { System.Threading.Interlocked.Increment(ref refused); why = m.DeclaringType + "." + m.Name + ": " + e.GetBaseException().Message; } }
    }
}
