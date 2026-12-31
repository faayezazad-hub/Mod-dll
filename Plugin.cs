using System;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Dict = Il2CppSystem.Collections.Generic.Dictionary<string, string>;

namespace NecromancerPerks
{
    [BepInPlugin("hybridanimals.necromancerperks", "Necromancer Perks", "200613")]
    public class Plugin : BasePlugin
    {
        internal static ManualLogSource Logger;

        public override void Load()
        {
            Logger = Log;
            new Harmony("hybridanimals.necromancerperks").PatchAll();
            Log.LogInfo("Necromancer Perks loaded");
        }
    }

    // Runs each time the Manage Powers screen is built
    [HarmonyPatch(typeof(PerkScreen), nameof(PerkScreen.Init))]
    internal static class AddNecromancerGroup
    {
        private static void Postfix(PerkScreen __instance)
        {
            try
            {
                // Free area above the Elemental group
                Add(__instance, PerkScreenHex.hex_type.text, -2, 2, 0, "Necromancer");

                // Three empty slots for the future perks
                Add(__instance, PerkScreenHex.hex_type.outline, -3, 2, 0, null);
                Add(__instance, PerkScreenHex.hex_type.outline, -1, 2, 0, null);
                Add(__instance, PerkScreenHex.hex_type.outline, -2, 2, 1, null);
            }
            catch (Exception e)
            {
                Plugin.Logger.LogError("Could not add Necromancer group: " + e);
            }
        }

        private static void Add(PerkScreen screen, PerkScreenHex.hex_type type, int x, int y, int offset, string label)
        {
            string key = x + "," + y + "," + offset;
            if (screen.hex_points.ContainsKey(key)) return;

            var values = new Dict();
            if (label != null) values.Add("hex_text_str", label);

            var hex = new PerkScreenHex(type, values, x, y, offset);
            screen.hex_points.Add(key, hex);
            hex.Redraw(false, false, false, false);
        }
    }
}
