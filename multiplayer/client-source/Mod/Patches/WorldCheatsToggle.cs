using System;
using HarmonyLib;
using SFS.Parts.Modules;
using SFS.Translations;
using SFS.UI;
using SFS.WorldBase;
using UnityEngine;

namespace MultiplayerSFS.Mod.Patches
{
    // In this game build the create-world Cheats row is an indicator, not a toggle.
    // Attach only to the known 1.6 create-world hierarchy; do not alter other menus.
    internal static class WorldCheatsToggle
    {
        internal static bool selected;
        internal static bool creatingFromMenu;
        internal static bool available;
        internal static bool presetForCreation;

        [HarmonyPatch(typeof(CreateWorldMenu), nameof(CreateWorldMenu.Open))]
        private static class OpenPatch
        {
            private static void Postfix(CreateWorldMenu __instance)
            {
                selected = false;
                available = false;
                Transform row = __instance.transform.Find("Holder/Rows/Toggles/Cheats Toggle");
                if (row == null) { Debug.LogWarning("Multiplayer: world Cheats row not found."); return; }
                Transform visual = row.Find("Toggle Button");
                Transform buttonRoot = row.Find("Toggle Button/Block/ButtonPrefabs");
                MoveModule move = visual == null ? null : visual.GetComponent<MoveModule>();
                ButtonPC button = buttonRoot == null ? null : buttonRoot.GetComponent<ButtonPC>();
                if (move == null || button == null) { Debug.LogWarning("Multiplayer: world Cheats toggle components not found."); return; }

                available = true;
                // Replace a disabled prefab's unused ToggleThrottle event, not an active game action.
                button.clickEvent = new ClickUnityEvent();
                Transform name = row.Find("Name");
                TextAdapter text = name == null ? null : name.GetComponent<TextAdapter>();
                Action updateLabel = () => { if (text != null) text.Text = selected ? "MP Cheats: ON" : "MP Cheats: OFF"; };
                button.clickEvent.AddListener(delegate { selected = !selected; move.SetTargetTime(selected ? 1f : 0f); updateLabel(); });
                button.enabled = true;
                button.SetEnabled(true);
                move.SetTime(0f);
                move.SetTargetTime(0f);

                if (name != null)
                {
                    TranslationSelector translation = name.GetComponent<TranslationSelector>();
                    if (translation != null) UnityEngine.Object.Destroy(translation);
                    updateLabel();
                }
            }
        }

        [HarmonyPatch(typeof(CreateWorldMenu), nameof(CreateWorldMenu.CreateWorld), new Type[] { })]
        private static class CreatePatch
        {
            private static void Prefix(CreateWorldMenu __instance)
            {
                Transform row = __instance.transform.Find("Holder/Rows/Toggles/Cheats Toggle");
                presetForCreation = available && row != null && row.gameObject.activeInHierarchy;
                creatingFromMenu = true;
            }
            private static Exception Finalizer(Exception __exception) { creatingFromMenu = false; return __exception; }
        }

        [HarmonyPatch(typeof(WorldReference), nameof(WorldReference.SaveWorldSettings))]
        private static class SaveSettingsPatch
        {
            private static void Postfix(WorldReference __instance)
            {
                if (!creatingFromMenu || !presetForCreation) return;
                try { HostCheatPreset.Write(__instance.path.Path, selected); }
                catch (Exception e) { Debug.LogError("Multiplayer: could not save the world cheats preset: " + e.Message); }
            }
        }
    }
}
