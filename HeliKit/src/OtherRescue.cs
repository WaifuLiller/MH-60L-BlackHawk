using BepInEx; using BepInEx.Bootstrap; using BepInEx.Configuration;

namespace HeliKit
{
    /// <summary>
    /// Another mod that brings downed pilots home. NOInfantry has its squads fetch them and refuses every other rescue by their own side (its patch on PilotDismounted.Capture) while its setting is on: whoever has it wants that one, so our men leave pilots alone then.
    /// Looked up by name, nothing of it is needed to build or to run. The setting can change during play: ask each time.
    /// </summary>
    internal static class OtherRescue
    {
        private const string Mod = "leo.no.infantry", Section = "CSAR", Setting = "EnablePilotRescue"; private static bool was;
        internal static bool On
        {
            get
            {
                bool on = Chainloader.PluginInfos.TryGetValue(Mod, out PluginInfo mod) && mod.Instance != null && mod.Instance.Config.TryGetEntry(Section, Setting, out ConfigEntry<bool> e) && e.Value;
                if (on != was) { was = on; Heli.Log.LogInfo($"{Heli.Key} men: " + (on ? "NOInfantry rescues pilots, they leave them to it." : "they rescue pilots again.")); } return on;
            }
        }
    }
}
