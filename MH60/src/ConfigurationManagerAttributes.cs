/// <summary>What the settings window (BepInEx ConfigurationManager) looks for by this very name; it copies the fields that are set.</summary>
internal sealed class ConfigurationManagerAttributes { public System.Action<BepInEx.Configuration.ConfigEntryBase> CustomDrawer; public string Category, DispName; public int? Order; public bool? Browsable, HideSettingName, HideDefaultButton; }
