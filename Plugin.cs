using System;
using System.IO;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Dict = Il2CppSystem.Collections.Generic.Dictionary<string, string>;

namespace NecromancerPerks
{
    [BepInPlugin("hybridanimals.necromancerperks", "Necromancer Perks", "0.3.0")]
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

    internal static class Necro
    {
        // Invisibility has no powers yet. It is UI only and is not saved.
        internal static GameObject PerkObj;
        private static Sprite icon;

        // Empty slots as x, y, offset
        private static readonly int[,] Outlines =
        {
            {0,3,0}, {-3,2,1}, {-2,2,1}, {-1,2,1}, {0,2,1}, {-3,2,0}, {-2,2,0}, {-1,2,0},
            {0,2,0}, {-5,1,1}, {-3,1,1}, {-2,1,1}, {-1,1,1}, {-4,1,0}, {-3,1,0}, {-2,1,0}
        };

        internal static Sprite Icon()
        {
            if (icon != null) return icon;
            using var stream = typeof(Necro).Assembly.GetManifestResourceStream("invisibility.png");
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            var tex = new Texture2D(2, 2);
            ImageConversion.LoadImage(tex, buffer.ToArray());
            tex.hideFlags = HideFlags.HideAndDontSave;
            icon = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            icon.hideFlags = HideFlags.HideAndDontSave;
            return icon;
        }

        internal static void Build(PerkScreen screen)
        {
            Add(screen, PerkScreenHex.hex_type.text, -2, 3, 0, "Necromancer");
            for (int i = 0; i < Outlines.GetLength(0); i++)
                Add(screen, PerkScreenHex.hex_type.outline, Outlines[i, 0], Outlines[i, 1], Outlines[i, 2], null);

            // The ticked slot: an outline underneath, the perk on top
            var slot = Add(screen, PerkScreenHex.hex_type.outline, -4, 1, 1, null);
            var perk = new PerkScreenHex(PerkScreenHex.hex_type.perk, new Dict(), -4, 1, 1);
            perk.Redraw(false, false, false, false);
            PerkObj = perk.obj;
            Dress(PerkObj.transform);
        }

        private static PerkScreenHex Add(PerkScreen screen, PerkScreenHex.hex_type type, int x, int y, int offset, string label)
        {
            var values = new Dict();
            if (label != null) values.Add("hex_text_str", label);
            var hex = new PerkScreenHex(type, values, x, y, offset);
            screen.hex_points[x + "," + y + "," + offset] = hex;
            hex.Redraw(false, false, false, false);
            return hex;
        }

        private static void Dress(Transform root)
        {
            foreach (var name in new[] { "Locked", "Upgradable", "Upgrade" })
                root.Find(name).gameObject.SetActive(false);

            var unlocked = root.Find("Unlocked");
            unlocked.gameObject.SetActive(true);
            unlocked.Find("lvl-circle").gameObject.SetActive(false);
            unlocked.Find("glow").gameObject.SetActive(true);

            var image = unlocked.Find("Image").GetComponent<Image>();
            image.sprite = Icon();
            image.color = Color.white;
            image.preserveAspect = true;
            image.rectTransform.sizeDelta = new Vector2(68.6f, 79f);
        }
    }

    [HarmonyPatch(typeof(PerkScreen), nameof(PerkScreen.Init))]
    internal static class InitPatch
    {
        private static void Postfix(PerkScreen __instance)
        {
            try
            {
                Necro.Build(__instance);
                Plugin.Logger.LogInfo("Necromancer group and Invisibility added");
            }
            catch (Exception e)
            {
                Plugin.Logger.LogError("Could not add Necromancer group: " + e);
            }
        }
    }

    // Opens the info panel for Invisibility the same way other perks open
    [HarmonyPatch(typeof(PerkScreen), nameof(PerkScreen.ClickPerkNib))]
    internal static class ClickPatch
    {
        private static bool Prefix(PerkScreen __instance, GameObject caller)
        {
            var s = __instance;
            if (caller == null || caller != Necro.PerkObj) return true;
            if (s.animate_focus || s.unlock_animation_hex != null ||
                Vector3.Distance(s.drag_start, s.scrollwheel_prevMouse) > 50f) return false;

            if (s.prev_clicked_perk_nib != null)
            {
                s.prev_clicked_perk_nib.GetComponent<Animation>().Stop();
                s.prev_clicked_perk_nib.transform.localScale = Vector3.one;
            }
            s.prev_clicked_perk_nib = caller;
            caller.GetComponent<Animation>().Play();

            s.info_bar_showing = true;
            s.info_bar.SetActive(true);
            var bar = s.info_bar.GetComponent<Animation>();
            bar.Stop();
            bar.Play("new-perk-info-bar");
            s.StartFocusAnimation(s.perk_select_central_point.transform, 400);

            s.infobox_title.gameObject.SetActive(true);
            s.infobox_title.text = "Invisibility";
            s.infobox_img.sprite = Necro.Icon();
            s.infobox_desc.resizeTextForBestFit = true;
            s.infobox_desc.resizeTextMaxSize = s.infobox_desc.fontSize;
            s.infobox_desc.resizeTextMinSize = 6;
            s.infobox_desc.text =
                "<color=#4da6ff>Uses 70% of energy</color>\n" +
                "<color=#ffe53d>Turn invisible for 5 seconds, it will increase the more I will upgrade it, " +
                "the max level is 15 with 20 seconds of invisibility</color>";

            s.infobox_level.gameObject.SetActive(false);
            s.infobox_three_question_marks.SetActive(false);
            s.infobox_glow.enabled = true;
            s.more_into_button.SetActive(false);
            s.infobox_equip_buttons.SetActive(false);
            s.infobox_unlock_button.SetActive(false);
            return false;
        }
    }
}
