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
    [BepInPlugin("hybridanimals.necromancerperks", "Necromancer Perks", "0.5.0")]
    public class Plugin : BasePlugin
    {
        internal static ManualLogSource Logger;

        public override void Load()
        {
            Logger = Log;
            Equip.Slot1 = Config.Bind("Equip", "InvisibilityInSlot1", false);
            Equip.Slot2 = Config.Bind("Equip", "InvisibilityInSlot2", false);
            Equip.MeterX = Config.Bind("Hud", "EnergyButtonX", -170f);
            Equip.MeterY = Config.Bind("Hud", "EnergyButtonY", 136f);
            new Harmony("hybridanimals.necromancerperks").PatchAll();
            Log.LogInfo("Necromancer Perks loaded");
        }
    }

    internal static class Necro
    {
        // Invisibility has no powers yet. It is UI only and is not saved.
        internal static GameObject PerkObj;
        private static Sprite icon, slotIcon;

        // Empty slots as x, y, offset
        private static readonly int[,] Outlines =
        {
            {0,3,0}, {-3,2,1}, {-2,2,1}, {-1,2,1}, {0,2,1}, {-3,2,0}, {-2,2,0}, {-1,2,0},
            {0,2,0}, {-5,1,1}, {-3,1,1}, {-2,1,1}, {-1,1,1}, {-4,1,0}, {-3,1,0}, {-2,1,0}
        };

        internal static Sprite Icon() => icon ??= Load("invisibility.png");

        // Square with the same margins as the game's perk icons, for the perk slots
        internal static Sprite SlotIcon() => slotIcon ??= Load("invisibility_slot.png");

        private static Sprite Load(string name)
        {
            using var stream = typeof(Necro).Assembly.GetManifestResourceStream(name);
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            var tex = new Texture2D(2, 2);
            ImageConversion.LoadImage(tex, buffer.ToArray());
            tex.hideFlags = HideFlags.HideAndDontSave;
            var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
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

    // The game's own save never gets an unknown perk name: its slot is left empty
    // and this plugin remembers where Invisibility is equipped.
    internal static class Equip
    {
        internal static BepInEx.Configuration.ConfigEntry<bool> Slot1, Slot2;
        internal static BepInEx.Configuration.ConfigEntry<float> MeterX, MeterY;

        private static BepInEx.Configuration.ConfigEntry<bool> Entry(int i) => i == 0 ? Slot1 : Slot2;

        // True if Invisibility is in this slot. A real perk taking the slot removes it.
        internal static bool Holds(int i)
        {
            if (!Entry(i).Value) return false;
            var real = i == 0 ? PerkControl.Instance.perk_slot_A : PerkControl.Instance.perk_slot_B;
            if (string.IsNullOrEmpty(real)) return true;
            Entry(i).Value = false;
            return false;
        }

        internal static bool Press(PerkScreen s, int i)
        {
            if (s.prev_clicked_perk_nib == null || s.prev_clicked_perk_nib != Necro.PerkObj) return true;
            Entry(i).Value = true;
            PerkControl.Instance.EquipPerk(i, "");
            (i == 0 ? s.equip_button_A : s.equip_button_B).GetComponent<Animation>().Play();
            var sound = typeof(PerkScreen).GetProperty("sfx_equip_perk")?.GetValue(s)
                ?? throw new MissingMemberException(typeof(PerkScreen).FullName, "sfx_equip_perk");
            var audio = typeof(AudioControl).GetProperty("Instance")?.GetValue(null)
                ?? throw new MissingMemberException(typeof(AudioControl).FullName, "Instance");
            var play = typeof(AudioControl).GetMethod("Play")
                ?? throw new MissingMethodException(typeof(AudioControl).FullName, "Play");
            play.Invoke(audio, new[] { sound });
            s.RedrawEquipSlots();
            (i == 0 ? s.img_equipped_perk_A : s.img_equipped_perk_B).GetComponent<Animation>().Play();
            return false;
        }

        internal static void ShowOnScreen(Image equipped, Image none)
        {
            equipped.gameObject.SetActive(true);
            none.gameObject.SetActive(false);
            equipped.sprite = Necro.SlotIcon();
            equipped.transform.Find("lvl-circle").gameObject.SetActive(false);
        }

        internal static void ShowOnHud(GameObject slot)
        {
            slot.SetActive(true);
            slot.GetComponent<Image>().sprite = Necro.SlotIcon();
            slot.transform.Find("Image").gameObject.SetActive(false);
        }
    }

    [HarmonyPatch(typeof(PerkScreen), nameof(PerkScreen.PressEquipSlotA))]
    internal static class EquipAPatch
    {
        private static bool Prefix(PerkScreen __instance) => Equip.Press(__instance, 0);
    }

    [HarmonyPatch(typeof(PerkScreen), nameof(PerkScreen.PressEquipSlotB))]
    internal static class EquipBPatch
    {
        private static bool Prefix(PerkScreen __instance) => Equip.Press(__instance, 1);
    }

    [HarmonyPatch(typeof(PerkScreen), nameof(PerkScreen.RedrawEquipSlots))]
    internal static class ScreenSlotsPatch
    {
        private static void Postfix(PerkScreen __instance)
        {
            if (Equip.Holds(0)) Equip.ShowOnScreen(__instance.img_equipped_perk_A, __instance.img_none_perk_A);
            if (Equip.Holds(1)) Equip.ShowOnScreen(__instance.img_equipped_perk_B, __instance.img_none_perk_B);
        }
    }

    [HarmonyPatch(typeof(PerkControl), nameof(PerkControl.RedrawEquippedPerkSlots))]
    internal static class HudSlotsPatch
    {
        // Runs after other mods, so the energy button position is the final one
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(PerkControl __instance)
        {
            var meter = __instance.mana_meter.transform;
            // With a normal perk in slot 2, remember where the energy button sits
            if (!string.IsNullOrEmpty(PerkControl.Instance.perk_slot_B) && __instance.slotB_main.activeSelf)
            {
                Equip.MeterX.Value = meter.localPosition.x;
                Equip.MeterY.Value = meter.localPosition.y;
            }
            if (Equip.Holds(0)) Equip.ShowOnHud(__instance.slotA_main);
            if (Equip.Holds(1))
            {
                Equip.ShowOnHud(__instance.slotB_main);
                meter.localPosition = new Vector3(Equip.MeterX.Value, Equip.MeterY.Value, 0f);
            }
        }
    }

    // No powers yet, so tapping the slot in game does nothing
    [HarmonyPatch(typeof(PerkControl), nameof(PerkControl.PressPerkCastButton))]
    internal static class CastPatch
    {
        private static bool Prefix(int index) => !Equip.Holds(index);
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
                "<color=#ffe53d>Turn invisible for 5 seconds</color>";

            s.infobox_level.gameObject.SetActive(false);
            s.infobox_three_question_marks.SetActive(false);
            s.infobox_glow.enabled = true;
            s.more_into_button.SetActive(false);
            s.infobox_equip_buttons.SetActive(true);
            s.infobox_unlock_button.SetActive(false);
            return false;
        }
    }
}
