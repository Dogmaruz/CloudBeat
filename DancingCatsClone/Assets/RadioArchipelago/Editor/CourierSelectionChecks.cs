using System;
using System.Collections.Generic;
using RhythmGame.Services;
using UnityEngine;

namespace RadioArchipelago.Editor
{
    public static class CourierSelectionChecks
    {
        public static void Run()
        {
            var catalog = ScriptableObject.CreateInstance<CourierCatalog>();
            catalog.entries = new[]
            {
                new CourierDefinition { id = "signal", displayName = "Тико" },
                new CourierDefinition { id = "sail", displayName = "Люмен" },
                new CourierDefinition { id = "orbit", displayName = "Нори" }
            };
            try
            {
                var firstStore = new MemoryPreferences();
                var secondStore = new MemoryPreferences();
                var first = new CourierSelection(catalog, firstStore);
                var second = new CourierSelection(catalog, secondStore);
                int changes = 0;
                first.Changed += () => changes++;
                first.Select(2);
                Require(first.SelectedId == "orbit" && second.SelectedId == "signal", "Avatar choice must belong to its own profile");
                Require(firstStore.GetInt(CourierSelection.PreferenceKey) == CourierSelection.HeroToken("orbit") &&
                    changes == 1, "A changed choice must save and notify once");
                first.Select(2);
                Require(changes == 1, "Reselecting the current courier must not rebuild its model");
                var restored = new CourierSelection(catalog, firstStore);
                Require(restored.SelectedId == "orbit", "Avatar choice must survive service recreation");
                firstStore.SetInt(CourierSelection.PreferenceKey, 999);
                Require(new CourierSelection(catalog, firstStore).SelectedId == "signal", "Invalid saved avatar indices must fall back safely");
                bool refused = false;
                try { first.Select(-1); } catch (ArgumentOutOfRangeException) { refused = true; }
                Require(refused && first.SelectedId == "orbit", "An invalid UI request must not corrupt the current choice");
                CheckCatalogUpdate(catalog);
                Debug.Log("RADIO_SELECTION PASS: independent profiles, legacy heroes, reordered catalogs, missing entries and explicit outfits");
            }
            finally { UnityEngine.Object.DestroyImmediate(catalog); }
        }

        private static void CheckCatalogUpdate(CourierCatalog catalog)
        {
            string[] old = { "signal", "sail", "orbit", "fira", "miro", "rumi", "boro", "soli", "vela", "piko" };
            var store = new MemoryPreferences();
            catalog.entries = new CourierDefinition[old.Length + 1];
            catalog.entries[0] = new CourierDefinition { id = "future" };
            for (int i = 0; i < old.Length; i++)
                catalog.entries[old.Length - i] = new CourierDefinition { id = old[i] };
            var reordered = catalog.entries;
            Require(new CourierSelection(catalog, store).SelectedId == "signal" && store.Count == 0,
                "A fresh selection must not write preferences.");
            for (int i = 0; i < old.Length; i++)
            {
                store.SetInt(CourierSelection.PreferenceKey, i);
                Require(new CourierSelection(catalog, store).SelectedId == old[i] && store.Count == 1 &&
                    store.GetInt(CourierSelection.PreferenceKey) == i, "Old index must still mean " + old[i]);
            }

            var selection = new CourierSelection(catalog, store);
            selection.Select(0);
            var hero = selection.SelectedDefinition;
            var pack = new CourierEquipmentDefinition { id = "pack", kind = CourierEquipmentKind.Backpack };
            var hat = new CourierEquipmentDefinition { id = "hat_CloudStar", kind = CourierEquipmentKind.Hat };
            var scarf = new CourierEquipmentDefinition { id = "scarf", kind = CourierEquipmentKind.Scarf };
            catalog.equipment = new[] { pack, hat, scarf };
            hero.defaultBackpackId = pack.id;
            string slot = "RadioArchipelago.v1.outfit.future.Backpack";
            store.SetInt(slot, 0);
            Require(selection.SelectedEquipment(pack.kind) == pack && store.GetInt(slot) == 0,
                "A previously empty backpack slot must display the hero's own classic pack.");
            int absent = CourierSelection.StableToken("temporarily-hidden");
            store.SetInt(slot, absent);
            Require(selection.SelectedEquipment(pack.kind) == pack && store.GetInt(slot) == absent,
                "A hidden backpack must use a fallback without replacing its saved ID.");
            selection.Equip(pack.kind, pack.id);
            selection.Equip(hat.kind, hat.id);
            selection.Equip(scarf.kind, null);
            int saved = store.GetInt(CourierSelection.PreferenceKey);
            Require(saved < 0 && store.Count == 4, "One hero and three existing outfit preferences expected.");

            catalog.entries = new[] { reordered[1] };
            Require(new CourierSelection(catalog, store).SelectedId == "piko" &&
                store.GetInt(CourierSelection.PreferenceKey) == saved, "A missing hero must not overwrite the selection.");
            Array.Reverse(reordered);
            catalog.entries = reordered;
            hero.defaultBackpackId = null;
            hero.defaultScarfId = scarf.id;
            catalog.equipment = new[] { scarf, pack };
            selection = new CourierSelection(catalog, store);
            Require(selection.SelectedId == hero.id && selection.SelectedEquipment(pack.kind) == pack &&
                selection.SelectedEquipment(scarf.kind) == null && selection.SelectedEquipment(hat.kind) == null,
                "Saved outfits must survive new defaults and a temporarily unavailable hat.");
            catalog.equipment = new[] { scarf, hat, pack };
            Require(new CourierSelection(catalog, store).SelectedEquipment(hat.kind) == hat && store.Count == 4,
                "Returning equipment must be restored by ID without additional preference keys.");
        }

        private static void Require(bool value, string message)
        {
            if (!value) throw new InvalidOperationException(message);
        }

        private sealed class MemoryPreferences : IPlayerPreferences
        {
            private readonly Dictionary<string, int> values = new Dictionary<string, int>();
            public int Count => values.Count;
            public int GetInt(string key, int defaultValue = 0) => values.TryGetValue(key, out int value) ? value : defaultValue;
            public void SetInt(string key, int value) => values[key] = value;
        }
    }
}
