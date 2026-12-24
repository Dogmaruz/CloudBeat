using System;
using System.IO;
using CloudBeat.Game;
using UnityEngine;

namespace RhythmGame.Services
{
    public interface IProfileStore
    {
        string Read();
        void Write(string json);
    }

    public interface IProfileMirror
    {
        string ReadMirror();
    }

    public interface IProfileRescue
    {
        bool ArchiveUnreadable(string primary, string mirror);
        void ProtectPreferences();
    }

    public interface IPlayerPreferences
    {
        int GetInt(string key, int defaultValue = 0);
        void SetInt(string key, int value);
    }

    /// <summary>Retains the existing save key and JSON while isolating Unity persistence from progression rules.</summary>
    public sealed class PlayerPrefsProfileStore : IProfileStore, IPlayerPreferences, IProfileMirror, IProfileRescue
    {
        private const string MirrorKey = PlayerJourney.SaveKey + ".mirror";
        private bool protectOriginal;
        public string Read() => PlayerPrefs.GetString(PlayerJourney.SaveKey, string.Empty);
        public string ReadMirror()
        {
#if UNITY_EDITOR
            // Editor reviews snapshot and restore only the original key, including its absence.
            return null;
#else
            return PlayerPrefs.GetString(MirrorKey, string.Empty);
#endif
        }

        public void Write(string json)
        {
            if (protectOriginal) return;
            PlayerPrefs.SetString(PlayerJourney.SaveKey, json);
#if !UNITY_EDITOR
            // Mirror the same committed wallet and receipts, never a pre-purchase balance.
            PlayerPrefs.SetString(MirrorKey, json);
#endif
            PlayerPrefs.Save();
        }

        public bool ArchiveUnreadable(string primary, string mirror)
        {
            // Keep the original bytes until an independent, verified local copy
            // exists. Failure to archive must leave all preferences untouched.
            protectOriginal = true;
            try
            {
                string path = Path.Combine(Application.persistentDataPath, "ProfileRecovery", Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(path);
                bool Copy(string name, string data)
                {
                    if (string.IsNullOrEmpty(data)) return true;
                    string file = Path.Combine(path, name);
                    File.WriteAllText(file,data);
                    return File.ReadAllText(file)==data;
                }
                protectOriginal = !(Copy("profile.json",primary) && Copy("mirror.json",mirror));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException ||
                ex is NotSupportedException || ex is System.Security.SecurityException)
            {
                Debug.LogWarning("Local progress could not be archived. This session cannot save.");
            }
            return !protectOriginal;
        }

        public void ProtectPreferences() => protectOriginal=true;

        public int GetInt(string key, int defaultValue = 0) => PlayerPrefs.GetInt(key, defaultValue);

        public void SetInt(string key, int value)
        {
            if (protectOriginal) return;
            PlayerPrefs.SetInt(key, value);
            PlayerPrefs.Save();
        }
    }

    /// <summary>Owned by the application scope; another scope receives an independent session.</summary>
    public sealed class ApplicationSession
    {
        public string Id { get; }

        public ApplicationSession() : this(Guid.NewGuid().ToString("N")) { }

        public ApplicationSession(string id)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("A session identifier is required.", nameof(id));
            Id = id;
        }
    }

    public interface ICalendar
    {
        DateTime Today { get; }
        DateTime Now { get; }
    }

    public sealed class SystemCalendar : ICalendar
    {
        public DateTime Today => DateTime.Today;
        public DateTime Now => DateTime.Now;
    }

    /// <summary>Creates one profile from explicit scope dependencies without a global service lookup.</summary>
    public sealed class ProfileServiceFactory
    {
        private readonly JourneyRules config;
        private readonly ISongCatalog catalog;
        private readonly IProfileStore store;
        public ProfileServiceFactory(JourneyRules config, ISongCatalog catalog, IProfileStore store)
        {
            this.config = config ?? throw new ArgumentNullException(nameof(config));
            this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            this.store = store ?? throw new ArgumentNullException(nameof(store));
        }

        public PlayerJourney Create()
        {
            string raw = store.Read();
            var profile = PlayerJourney.FromJson(config, raw, catalog, store, true);
            // Persist migrations and mirror repairs once, rather than rewriting the
            // profile every time an application session starts.
            if (!profile.IsTemporarySession && (profile.RecoveredFromCorruptSave ||
                (!string.IsNullOrEmpty(raw) ? profile.ToJson()!=raw :
                    !string.IsNullOrEmpty((store as IProfileMirror)?.ReadMirror())))) profile.Save();
            return profile;
        }
    }
}
