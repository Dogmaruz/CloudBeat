using System;
using System.Collections.Generic;
using CloudBeat.Game;

namespace RadioArchipelago.UI
{
    /// <summary>The current public archipelago. Historical catalog entries stay available to saves and authoring.</summary>
    public static class RadioIslandMenuPolicy
    {
        public const int IslandCount = 11;
        public static string SongId(int index)
        {
            switch (index)
            {
                case 0: return "LumiLai";
                case 1: return "TikoTa";
                case 2: return "NoriNo";
                case 3: return "RadioTrio";
                case 4: return "FiraRa";
                case 5: return "MiroRaka";
                case 6: return "BoroToke";
                case 7: return "PikoSela";
                case 8: return "RumiNeli";
                case 9: return "SoliSuni";
                case 10: return "VelaPela";
                default: throw new ArgumentOutOfRangeException(nameof(index));
            }
        }

        public static int IndexOf(string id)
        {
            for (int i = 0; i < IslandCount; i++) if (string.Equals(SongId(i), id, StringComparison.Ordinal)) return i;
            return -1;
        }

        public static string IslandName(int index) => IslandName(index, "ru");

        public static string IslandName(int index, string language)
        {
            bool english = string.Equals(language, "en", StringComparison.OrdinalIgnoreCase);
            switch (index)
            {
                case 0: return english ? "Emerald Abyss" : "Изумрудная бездна";
                case 1: return english ? "Coral Oasis" : "Коралловый оазис";
                case 2: return english ? "Moon Resonance" : "Лунный резонанс";
                case 3: return english ? "Amber Winds" : "Янтарные ветра";
                case 4: return english ? "Firebloom Gardens" : "Сады Жар-цвета";
                case 5: return english ? "Singing Cliffs" : "Поющие утёсы";
                case 6: return english ? "Drum Valley" : "Долина барабанов";
                case 7: return english ? "Star Grove" : "Звёздная роща";
                case 8: return english ? "Snow Chimes" : "Снежный перезвон";
                case 9: return english ? "Sun Harbor" : "Солнечная гавань";
                case 10: return english ? "Cloud Regatta" : "Облачная регата";
                default: throw new ArgumentOutOfRangeException(nameof(index));
            }
        }

        public static SongRecord[] VisibleSongs(SongRecord[] catalog)
        {
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            var result = new SongRecord[IslandCount];
            for (int i = 0; i < catalog.Length; i++)
            {
                SongRecord song = catalog[i];
                int index = song == null ? -1 : IndexOf(song.id);
                if (index < 0) continue;
                if (result[index] != null) throw new InvalidOperationException("Duplicate public island song: " + song.id);
                result[index] = song;
            }
            for (int i = 0; i < result.Length; i++)
                if (result[i] == null) throw new InvalidOperationException("Missing public island song: " + SongId(i));
            return result;
        }

        // The completion counters are keyed by song ID. A save from before the
        // gates can have gaps, so a later clear must not skip an earlier island.
        public static int FirstUnfinished(PlayerJourney profile)
        {
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            for (int i = 0; i < IslandCount; ++i)
                if (!(profile.SongProgress(SongId(i))?.completions > 0)) return i;
            return IslandCount;
        }

        public static SongRecord ResolveSelection(SongRecord[] visible, string selectedId, PlayerJourney profile = null)
        {
            if (visible == null || visible.Length != IslandCount) throw new ArgumentException("The ordered public island songs are required.", nameof(visible));
            int index = IndexOf(selectedId);
            if (profile != null && index > 0) index = Math.Min(index, FirstUnfinished(profile));
            return visible[index < 0 ? 0 : index];
        }

        // Unlike the carousel, the result screen must not skip a locked
        // successor and unexpectedly send the player back to the first island.
        public static SongRecord AfterRun(SongRecord[] visible, string currentId, PlayerJourney profile)
        {
            int current = IndexOf(currentId);
            if (current < 0 || current+1 >= visible.Length) return null;
            var next = visible[current + 1];
            return profile.CanPlaySong(next.id) ? next : null;
        }

        public static SongRecord Next(SongRecord[] visible, string selectedId, int direction, Func<string, bool> unlocked)
        {
            if (visible == null || visible.Length != IslandCount) throw new ArgumentException("The ordered public island songs are required.", nameof(visible));
            if (unlocked == null) throw new ArgumentNullException(nameof(unlocked));
            int index = IndexOf(selectedId);
            if (index < 0) return unlocked(visible[0].id) ? visible[0] : null;
            int stepDirection = direction < 0 ? -1 : 1;
            for (int step = 1; step < visible.Length; step++)
            {
                var next = visible[(index + stepDirection * step + visible.Length) % visible.Length];
                if (unlocked(next.id)) return next;
            }
            return null;
        }
    }
}
