using System;
using CloudBeat.Game;
using UnityEngine;

namespace RhythmGame.Services
{
    public interface IGameResources
    {
        T Load<T>(string path) where T : UnityEngine.Object;
    }

    public sealed class UnityGameResources : IGameResources
    {
        public T Load<T>(string path) where T : UnityEngine.Object => Resources.Load<T>(path);
    }

    public interface IAudioClock
    {
        double DspTime { get; }
    }

    public sealed class UnityAudioClock : IAudioClock
    {
        public double DspTime => AudioSettings.dspTime;
    }

    public interface ISongCatalog
    {
        SongRecord[] Songs { get; }
        Beatmap LoadMap(string id);
        AudioClip LoadAudio(SongRecord song, bool preview = false);
    }

    public sealed class ResourceSongCatalog : ISongCatalog
    {
        private readonly IGameResources resources;
        public SongRecord[] Songs { get; }

        public ResourceSongCatalog(IGameResources resources)
        {
            this.resources = resources ?? throw new ArgumentNullException(nameof(resources));
            Songs = MusicLibrary.LoadFrom(resources);
        }

        // A run offsets its timeline in place; sharing deserialized maps would corrupt later runs.
        public Beatmap LoadMap(string id) => MusicLibrary.LoadMapFrom(id, resources);

        public AudioClip LoadAudio(SongRecord song, bool preview = false)
        {
            if (song == null) throw new ArgumentNullException(nameof(song));
            // Full-length, compressed menu copies avoid decoding an entire level on each
            // first tap. The sample-accurate master stays available to gameplay and authoring.
            if (preview && song.audioResource == "CustomAudio/Music/" + song.id &&
                (string.IsNullOrEmpty(song.previewAudioResource) || song.previewAudioResource == song.audioResource))
            {
                var menuClip = resources.Load<AudioClip>("CustomAudio/Previews/" + song.id);
                if (menuClip != null) return menuClip;
            }
            string path = preview && !string.IsNullOrEmpty(song.previewAudioResource)
                ? song.previewAudioResource : song.audioResource;
            return resources.Load<AudioClip>(path);
        }

    }
}
