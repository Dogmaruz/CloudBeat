using System;
using System.IO;
using UnityEngine;

namespace CloudBeat.Game.Editor
{
    // Analysis and stem export must decode the very same imported audio.
    internal static class ChartPcmReader
    {
        public static float[] Read(AudioClip clip)
        {
            if (clip==null) throw new ArgumentNullException(nameof(clip));
            if (clip.loadType!=AudioClipLoadType.DecompressOnLoad)
                throw new InvalidDataException("Select the source song with Decompress On Load, not the compressed preview.");
            if (clip.loadState!=AudioDataLoadState.Loaded) clip.LoadAudioData();
            var samples=new float[checked(clip.samples*clip.channels)];
            if (clip.loadState!=AudioDataLoadState.Loaded || !clip.GetData(samples,0))
                throw new InvalidDataException("Cannot decode the source clip. Disable Load In Background for chart analysis.");
            return samples;
        }
    }
}
