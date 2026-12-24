using System;
using CloudBeat.Game;
using RhythmGame.Composition;
using RhythmGame.Services;
using RhythmGame.Sessions;
using UnityEngine;
using VContainer;

namespace CloudBeat.Game.Editor
{
    /// <summary>Exercises the production registrations with isolated in-memory content and persistence.</summary>
    public static class DependencyInjectionBehaviorChecks
    {
        public static void Run()
        {
            var assets = ScriptableObject.CreateInstance<StageKit>();
            using var firstResources = new FixtureResources();
            using var secondResources = new FixtureResources();
            var firstCatalog = new FixtureCatalog("first-song");
            var secondCatalog = new FixtureCatalog("second-song");
            var firstStore = new MemoryPreferences();
            var secondStore = new MemoryPreferences();
            try
            {
                using var first = CreateRoot(assets, firstResources, firstCatalog, firstStore);
                using var second = CreateRoot(assets, secondResources, secondCatalog, secondStore);

                // Check overrides before resolving the profile: no test may touch the user's preferences.
                Require(ReferenceEquals(first.Resolve<IProfileStore>(), firstStore) &&
                    ReferenceEquals(first.Resolve<IPlayerPreferences>(), firstStore) &&
                    ReferenceEquals(first.Resolve<ISongCatalog>(), firstCatalog) &&
                    ReferenceEquals(first.Resolve<IGameResources>(), firstResources),
                    "last registrations replace persistence, catalog and resource adapters");
                Require(ReferenceEquals(second.Resolve<IProfileStore>(), secondStore) &&
                    ReferenceEquals(second.Resolve<IPlayerPreferences>(), secondStore),
                    "second root uses its own in-memory persistence adapters");

                CheckServiceLifetimes(first, second);
                CheckIndependentProfiles(first, second, firstStore, secondStore);
                CheckMutableMapIsolation();
                CheckRunLifetimes(first);
                CheckMissingDependency();
                Debug.Log("DEPENDENCY_INJECTION_BEHAVIOR PASS: isolated roots, explicit dependencies, scoped runs and island content");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(assets);
            }
        }

        private static IObjectResolver CreateRoot(StageKit assets, FixtureResources resources,
            FixtureCatalog catalog, MemoryPreferences preferences)
        {
            var builder = new ContainerBuilder();
            GameServices.Register(builder, assets);
            builder.RegisterInstance<IGameResources>(resources);
            builder.RegisterInstance<ISongCatalog>(catalog);
            builder.RegisterInstance<IProfileStore>(preferences);
            builder.RegisterInstance<IPlayerPreferences>(preferences);
            builder.RegisterInstance<ICalendar>(new FixtureCalendar());
            return builder.Build();
        }

        private static void CheckServiceLifetimes(IObjectResolver first, IObjectResolver second)
        {
            Require(ReferenceEquals(first.Resolve<ISongCatalog>(), first.Resolve<ISongCatalog>()),
                "one root shares its song catalog");
            Require(ReferenceEquals(first.Resolve<JourneyRules>(), first.Resolve<JourneyRules>()),
                "one root shares its loaded progression rules");
            Require(ReferenceEquals(first.Resolve<ApplicationSession>(), first.Resolve<ApplicationSession>()),
                "one application root retains one session identity");
            Require(!ReferenceEquals(first.Resolve<ApplicationSession>(), second.Resolve<ApplicationSession>()) &&
                first.Resolve<ApplicationSession>().Id != second.Resolve<ApplicationSession>().Id,
                "independent roots own different application sessions");
            Require(!ReferenceEquals(first.Resolve<ISongCatalog>(), second.Resolve<ISongCatalog>()) &&
                !ReferenceEquals(first.Resolve<JourneyRules>(), second.Resolve<JourneyRules>()),
                "independent roots do not share catalogs or progression rules");
        }

        private static void CheckIndependentProfiles(IObjectResolver first, IObjectResolver second,
            MemoryPreferences firstStore, MemoryPreferences secondStore)
        {
            var firstProfile = first.Resolve<PlayerJourney>();
            var secondProfile = second.Resolve<PlayerJourney>();
            Require(ReferenceEquals(firstProfile, first.Resolve<PlayerJourney>()) &&
                !ReferenceEquals(firstProfile, secondProfile), "profiles have application ownership");
            firstProfile.CountAttempt("first-song");
            firstProfile.CountAttempt("second-song");
            Require(firstProfile.SongProgress("first-song")?.starts == 1 &&
                firstProfile.SongProgress("second-song") == null &&
                secondProfile.SongProgress("first-song") == null,
                "injected catalogs constrain progress and profile state cannot leak across roots");
            Require(firstStore.Json.Contains("first-song") && !secondStore.Json.Contains("first-song"),
                "automatic saves write only to the owning profile store");
            first.Resolve<IPlayerPreferences>().SetInt("tutorial-fixture", 1);
            Require(second.Resolve<IPlayerPreferences>().GetInt("tutorial-fixture", 0) == 0,
                "tutorial preferences are isolated from the other application root");
            Require(firstProfile.Config.savedRunLimit==17 && firstProfile.Config.islandTheme==1,
                "profile initialization reads the injected island settings");
        }

        private static void CheckRunLifetimes(IObjectResolver root)
        {
            var factory = root.Resolve<RunSessionFactory>();
            Require(ReferenceEquals(factory, root.Resolve<RunSessionFactory>()), "one game scope owns one run factory");
            var previous = factory.Begin();
            previous.Score.Apply(true);
            previous.Score.Apply(true);
            var current = factory.Begin();
            Require(previous.IsDisposed && current.Id != previous.Id &&
                current.Score.Value == 0 && current.Score.Streak == 0 && ReferenceEquals(factory.Current, current),
                "starting another run disposes its predecessor and starts independent score state");

            RunSession childRun;
            using (var child = root.CreateScope(_ => { }))
            {
                var childFactory = child.Resolve<RunSessionFactory>();
                Require(!ReferenceEquals(factory, childFactory) &&
                    ReferenceEquals(root.Resolve<ISongCatalog>(), child.Resolve<ISongCatalog>()) &&
                    ReferenceEquals(root.Resolve<PlayerJourney>(), child.Resolve<PlayerJourney>()),
                    "a child game scope shares application services but owns its run factory");
                childRun = childFactory.Begin();
            }
            Require(childRun.IsDisposed && !current.IsDisposed,
                "disposing a child scope cleans up its run without ending the parent run");
            factory.Dispose();
            factory.Dispose();
            Require(current.IsDisposed && factory.Current == null,
                "run factory disposal is idempotent and releases its current run");
            RequireThrows<ObjectDisposedException>(() => factory.Begin(),
                "a disposed run factory cannot create another run");
        }

        private static void CheckMutableMapIsolation()
        {
            using var resources = new MapFixtureResources();
            var catalog = new ResourceSongCatalog(resources);
            var first = catalog.LoadMap("fixture-map");
            first.elements[0].pos = new Vector3(50, 60, 70);
            first.elements[0].gameTime = 999;
            var second = catalog.LoadMap("fixture-map");
            Require(!ReferenceEquals(first, second) && !ReferenceEquals(first.elements, second.elements) &&
                !ReferenceEquals(first.elements[0], second.elements[0]) &&
                second.elements[0].pos == new Vector3(1, 2, 3) && second.elements[0].gameTime == 1.5,
                "each map load returns fresh mutable run data and cannot retain a previous attempt's offsets");
        }

        private static void CheckMissingDependency()
        {
            var builder = new ContainerBuilder();
            builder.Register<ISongCatalog, ResourceSongCatalog>(Lifetime.Singleton);
            using var incomplete = builder.Build();
            RequireThrows<VContainerException>(() => incomplete.Resolve<ISongCatalog>(),
                "resolving the song catalog without its resource dependency fails explicitly");
        }

        private static void RequireThrows<T>(Action action, string message) where T : Exception
        {
            try { action(); }
            catch (T) { return; }
            throw new InvalidOperationException("DEPENDENCY_INJECTION_BEHAVIOR FAIL: " + message);
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("DEPENDENCY_INJECTION_BEHAVIOR FAIL: " + message);
        }

        private sealed class FixtureCatalog : ISongCatalog
        {
            public FixtureCatalog(string id)
            {
                Songs = new[] { new SongRecord { id = id, catalogId = 1,
                    catalog = new SongDetails { id = 1, musicUnlockType = 0 } } };
            }
            public SongRecord[] Songs { get; }
            public Beatmap LoadMap(string id) => throw new NotSupportedException();
            public AudioClip LoadAudio(SongRecord song, bool preview = false) => throw new NotSupportedException();
        }

        private sealed class MemoryPreferences : IProfileStore, IPlayerPreferences
        {
            private readonly System.Collections.Generic.Dictionary<string, int> integers = new System.Collections.Generic.Dictionary<string, int>();
            public string Json { get; private set; } = string.Empty;
            public string Read() => Json;
            public void Write(string json) => Json = json;
            public int GetInt(string key, int defaultValue = 0) => integers.TryGetValue(key, out var value) ? value : defaultValue;
            public void SetInt(string key, int value) => integers[key] = value;
        }

        private sealed class FixtureCalendar : ICalendar
        {
            public DateTime Today => Now.Date;
            public DateTime Now => new DateTime(2026, 10, 20, 12, 0, 0);
        }

        private sealed class FixtureResources : IGameResources, IDisposable
        {
            private readonly TextAsset progressionConfig;
            public FixtureResources()
            {
                progressionConfig = new TextAsset(JsonUtility.ToJson(new JourneyRules
                {
                    schemaVersion = 1,
                    savedRunLimit=17, islandTheme=1
                }));
            }
            public T Load<T>(string path) where T : UnityEngine.Object
            {
                if (typeof(T) != typeof(TextAsset))
                    throw new InvalidOperationException("Unexpected fixture resource request: " + path);
                if (path == "CloudBeat/JourneyRules") return (T)(UnityEngine.Object)progressionConfig;
                throw new InvalidOperationException("Unexpected fixture resource request: " + path);
            }
            public void Dispose()
            {
                UnityEngine.Object.DestroyImmediate(progressionConfig);
            }
        }

        private sealed class MapFixtureResources : IGameResources, IDisposable
        {
            private readonly TextAsset songs;
            private readonly TextAsset map;

            public MapFixtureResources()
            {
                var song = new SongRecord { id = "fixture-map", catalogId = 1,
                    catalog = new SongDetails { id = 1 } };
                songs = new TextAsset("[" + JsonUtility.ToJson(song) + "]");
                map = new TextAsset(JsonUtility.ToJson(new Beatmap
                {
                    schemaVersion = 1,
                    id = song.id,
                    elements = new[] { new PadNote { pos = new Vector3(1, 2, 3), gameTime = 1.5 } },
                    segments = Array.Empty<BeatPhrase>(),
                    events = Array.Empty<ScoreMark>()
                }));
            }

            public T Load<T>(string path) where T : UnityEngine.Object
            {
                if (typeof(T) != typeof(TextAsset)) throw new InvalidOperationException("Unexpected fixture resource type.");
                if (path == "CustomData/songs") return (T)(UnityEngine.Object)songs;
                if (path == "CustomData/Maps/fixture-map.timeline") return (T)(UnityEngine.Object)map;
                throw new InvalidOperationException("Unexpected map fixture resource request: " + path);
            }

            public void Dispose()
            {
                UnityEngine.Object.DestroyImmediate(songs);
                UnityEngine.Object.DestroyImmediate(map);
            }
        }
    }
}
