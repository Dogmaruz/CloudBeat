using System;
using System.Collections.Generic;
using CloudBeat.Game;
using RhythmGame.Services;

namespace RadioArchipelago
{
    public sealed class CourierSelection
    {
        public const string PreferenceKey = "RadioArchipelago.v1.courier";
        // Frozen order of the v1 builds. New entries must never be appended here.
        // Negative values in the same preference store the selected hero's ID token.
        private static readonly string[] LegacyIds =
            { "signal", "sail", "orbit", "fira", "miro", "rumi", "boro", "soli", "vela", "piko" };
        private readonly CourierCatalog catalog;
        private PlayerJourney wardrobe;
        private readonly IPlayerPreferences preferences;
        public int SelectedIndex { get; private set; }
        public string SelectedId => SelectedDefinition.id;
        public CourierDefinition SelectedDefinition => catalog.entries[SelectedIndex];
        public CourierLightingProfile Lighting => catalog.lighting;
        public CourierCatalog Catalog => catalog;
        public event Action Changed;

        public CourierSelection(CourierCatalog catalog, IPlayerPreferences preferences)
        {
            this.catalog = catalog != null ? catalog : throw new ArgumentNullException(nameof(catalog));
            this.preferences = preferences ?? throw new ArgumentNullException(nameof(preferences));
            if (catalog.entries == null || catalog.entries.Length == 0)
                throw new ArgumentException("The courier catalog is empty.", nameof(catalog));
            // Read old indices without rewriting the store on startup. A temporarily
            // unavailable hero keeps its saved identity until another hero is chosen.
            int restored = IndexForSavedHero(catalog, preferences.GetInt(PreferenceKey, 0));
            SelectedIndex = restored < 0 ? 0 : restored;
        }

        // The game binds its profile before the first model is spawned.
        // Asset previews can still examine the full catalog without a live save.
        internal void BindWardrobe(PlayerJourney profile)
        {
            if (wardrobe != null) throw new InvalidOperationException("Wardrobe already bound.");
            if (profile.State.importPreviousOutfit)
            {
                // Before the shop, equipment slots were stored per hero. Retain
                // explicit old choices plus what the active courier was wearing.
                var kept = new List<string> {SelectedId};
                foreach (var item in catalog.equipment)
                {
                    if (item==null) continue;
                    foreach (var hero in catalog.entries)
                    {
                        int saved=preferences.GetInt(OutfitKey(hero.id,item.kind),int.MinValue);
                        if (saved==StableToken(item.id) ||
                            hero.id==SelectedId && SelectedEquipment(item.kind)==item)
                        {
                            kept.Add(item.id);
                            break;
                        }
                    }
                }
                profile.ImportPreviousOutfit(kept);
            }
            wardrobe=profile;
            if (!wardrobe.HasItem(SelectedId))
            {
                int starter=Array.FindIndex(catalog.entries, hero=>hero.id==CourierPrices.Starter);
                if (starter<0) throw new InvalidOperationException("Missing starter courier.");
                SelectedIndex=starter;
            }
        }

        private bool Available(string id) => wardrobe==null || wardrobe.HasItem(id);
        internal bool CanEquip(CourierDefinition hero) => Available(hero.id);
        public static int HeroToken(string id) => -StableToken(id);

        public static int IndexForSavedHero(CourierCatalog catalog, int value)
        {
            if (value >= LegacyIds.Length) return -1;
            for (int i = 0; i < catalog.entries.Length; i++)
            {
                string id = catalog.entries[i]?.id;
                if (string.IsNullOrEmpty(id)) continue;
                if (value < 0 ? HeroToken(id) == value : LegacyIds[value] == id) return i;
            }
            return -1;
        }

        public void Select(int index)
        {
            if (index < 0 || index >= catalog.entries.Length) throw new ArgumentOutOfRangeException(nameof(index));
            if (index == SelectedIndex || !Available(catalog.entries[index].id)) return;
            preferences.SetInt(PreferenceKey, HeroToken(catalog.entries[index].id));
            SelectedIndex = index;
            Changed?.Invoke();
        }

        public CourierEquipmentDefinition SelectedEquipment(CourierEquipmentKind kind) =>
            EquipmentFor(SelectedDefinition, kind);

        private CourierEquipmentDefinition EquipmentFor(CourierDefinition hero, CourierEquipmentKind kind)
        {
            string key = OutfitKey(hero.id, kind);
            int token = preferences.GetInt(key, int.MinValue);
            if (token != 0 && token != int.MinValue)
            {
                foreach (var entry in catalog.equipment)
                    if (entry != null && entry.kind == kind && StableToken(entry.id) == token && Available(entry.id)) return entry;
            }
            // A missing or explicitly empty pre-bundle slot falls back to this
            // courier's own pack. Never overwrite the saved choice on read.
            string initial = kind == CourierEquipmentKind.Backpack ? hero.defaultBackpackId
                : kind == CourierEquipmentKind.Scarf && token == int.MinValue ? hero.defaultScarfId : null;
            return initial != null && Available(initial) ? catalog.FindEquipment(initial, kind) : null;
        }

        public void Equip(CourierEquipmentKind kind, string id) => Equip(kind,id,false);

        // A newly owned default may already resolve to this item before its
        // slot is written. Refresh both live rigs for the first purchase.
        internal void EquipPurchased(CourierEquipmentKind kind,string id) => Equip(kind,id,true);

        private void Equip(CourierEquipmentKind kind,string id,bool justUnlocked)
        {
            if ((int)kind < 0 || (int)kind > 2) throw new ArgumentOutOfRangeException(nameof(kind));
            if (kind == CourierEquipmentKind.Backpack && string.IsNullOrEmpty(id)) id = SelectedDefinition.defaultBackpackId;
            var definition = string.IsNullOrEmpty(id) ? null : catalog.FindEquipment(id, kind);
            if (!string.IsNullOrEmpty(id) && definition == null) throw new ArgumentException("Unknown equipment: " + id, nameof(id));
            string key = OutfitKey(SelectedId, kind);
            if (definition != null && !Available(definition.id)) return;
            int token = definition == null ? 0 : StableToken(definition.id);
            if (preferences.GetInt(key, int.MinValue) == token)
            {
                if (justUnlocked) Changed?.Invoke();
                return;
            }
            // Tapping the current default (including an empty slot) makes it an
            // explicit choice that survives future changes to the default outfit.
            bool changed = justUnlocked || SelectedEquipment(kind) != definition;
            preferences.SetInt(key, token);
            if (changed) Changed?.Invoke();
        }

        public void ApplyTo(UnityEngine.GameObject actor) => ApplyTo(actor, SelectedDefinition);

        // Reading a carousel preview must never commit a different hero or outfit.
        internal void ApplyTo(UnityEngine.GameObject actor, CourierDefinition hero)
        {
            if (actor != null && actor.TryGetComponent<CourierWardrobeRig>(out var wardrobe))
            {
                if (!Available(hero.id))
                    wardrobe.Apply(catalog.FindEquipment(hero.defaultBackpackId, CourierEquipmentKind.Backpack), null, null);
                else
                    wardrobe.Apply(EquipmentFor(hero, CourierEquipmentKind.Backpack), EquipmentFor(hero, CourierEquipmentKind.Hat),
                        EquipmentFor(hero, CourierEquipmentKind.Scarf));
            }
        }

        private static string OutfitKey(string courierId, CourierEquipmentKind kind) =>
            "RadioArchipelago.v1.outfit." + courierId + "." + kind;

        // Stable across catalog reordering and platform runtimes; never use string.GetHashCode for save data.
        public static int StableToken(string id)
        {
            unchecked
            {
                uint hash = 2166136261;
                foreach (char value in id) { hash ^= value; hash *= 16777619; }
                return (int)(hash % 2147483646) + 1;
            }
        }
    }
}
