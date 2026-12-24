using System;
using UnityEngine;

namespace CloudBeat.Game
{
    public sealed partial class IslandRun
    {
        public const float VoiceGain = .86f;
        public const float MinimumVoiceInterval = 15f;
        readonly AudioClip[] _lines=new AudioClip[3];
        readonly System.Random _voiceVariation=new System.Random();
        AudioSource _voiceSource;
        float _voiceTime, _nextVoice;
        int _voiceStep, _firstCheer;
        string _voiceOwner;

#if UNITY_EDITOR
        public AudioSource ReviewVoiceSource => _voiceSource;
        public int VoicePlayCount => _voiceStep;
        public float VoiceClock => _voiceTime;
#endif

        void CreateVoiceSource()
        {
            var channel=new GameObject("Courier voice");
            channel.transform.SetParent(transform,false);
            _voiceSource=channel.AddComponent<AudioSource>();
            _voiceSource.playOnAwake=false;
            _voiceSource.loop=false;
            _voiceSource.spatialBlend=0;
        }

        void PrepareVoice()
        {
            SilenceVoice();
            _voiceTime=0;
            _voiceStep=0;
            _firstCheer=_voiceVariation.Next(2);
            _nextVoice=4.5f+(float)_voiceVariation.NextDouble()*2f;
            if (_voiceOwner==_courierId) return;
            _voiceOwner=_courierId;
            for(int i=0;i<_lines.Length;i++)
            {
                string suffix=i==0?"Name":i==1?"Joy":"Cheer";
                var clip=_resources.Load<AudioClip>("CloudBeat/Voices/"+_voiceOwner+"_"+suffix);
                _lines[i]=clip;
                if (clip && clip.loadState==AudioDataLoadState.Unloaded) clip.LoadAudioData();
            }
        }

        void SilenceVoice()
        {
            if (_voiceSource) _voiceSource.Stop();
        }

        // Real play time excludes pauses and ads. It does not accelerate with
        // the song or jump backwards on revive or at a lap boundary.
        void AdvanceVoiceClock() => _voiceTime+=Time.unscaledDeltaTime;

        void TryJumpVoice()
        {
            if (!_voiceSource || _voiceTime<_nextVoice || _voiceSource.isPlaying ||
                Phase!=RunPhase.Playing || _onMeadow || _victory || AdInputBlocked ||
                _voiceOwner!=_courierId || !Progression.State.settings.sound ||
                Progression.State.settings.effectsVolume<=0 || _volume<=0) return;
            if ((_finishLineZ-Actor.position.z)<Map.forwardSpeed*_rate*2f) return;
            // Each group starts with the name, then both reactions in a
            // different order between runs. Never repeat a clip back to back.
            int slot=_voiceStep%3;
            int index=slot==0 ? 0 : 1+((_firstCheer+slot-1)%2);
            var clip=_lines[index];
            if (!clip || clip.loadState!=AudioDataLoadState.Loaded) return;
            _voiceSource.clip=clip;
            _voiceSource.Play();
            _voiceStep++;
            _nextVoice=_voiceTime+MinimumVoiceInterval+6f*(float)_voiceVariation.NextDouble();
        }
    }
}
