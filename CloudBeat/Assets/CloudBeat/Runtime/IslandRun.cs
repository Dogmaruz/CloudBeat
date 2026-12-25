using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using RhythmGame.Services;
using RhythmGame.Sessions;
using VContainer;
using RadioArchipelago;

namespace CloudBeat.Game
{
    public sealed partial class IslandRun : MonoBehaviour
    {
        public StageKit Assets;
        public SongRecord[] Songs { get; private set; }
        public SongRecord Selected { get; private set; }
        public Beatmap Map { get; private set; }
        public PlayerJourney Progression { get; private set; }
        public RunPhase Phase { get; private set; }
        public Transform Actor { get; private set; }
        public RhythmPad Support { get; private set; }
        public int Score => _score.Value;
        public int PreviousBestScore { get; private set; }
        public bool IsNewRecord { get; private set; }
        private float _shieldAtPause;
#if UNITY_EDITOR
        public float RemainingProtection => Phase==RunPhase.Paused ? _shieldAtPause :
            Mathf.Max(0,_shieldDeadline-Time.unscaledTime);
#endif
        public int Streak => _score.Streak;
        public int ScoreMultiplier => _score.Multiplier;
        public double GameTime { get; private set; }
        public float Progress => _finishLineZ > 0 ? Mathf.Clamp01(((float)GameTime * Map.forwardSpeed - _chartOriginZ) / _finishLineZ) : 0;
        public int ProgressMarks => (Endless ? Mathf.Min(_circuit, 2) * 3 : 0) + (Progress >= 1 ? 3 : Progress >= .65f ? 2 : Progress >= .3f ? 1 : 0);
        public int RunStarCount { get; private set; }
        public int RideStarCount { get; private set; }
        public RunReceipt CurrentReceipt => Progression?.GetRunReceipt(_attemptKey);
        public bool WinSequence => _victory;
        public SongRecord NextSongRecord => (Presenter as RadioArchipelago.UI.RadioMenuPresenter)?.NextIsland;
        public bool CanNext => NextSongRecord != null && Progression.CanPlaySong(NextSongRecord.id);
        public bool CanSkipIsland => false;
        public string Feedback { get; private set; } = "";
        public event Action Changed;
        public bool Endless { get; set; }
        public int Difficulty { get; set; }
        public bool CanRevive => !Endless && Phase == RunPhase.Dead && !_secondChanceUsed && ReviveSeconds > 0;
        public float ReviveSeconds => Mathf.Max(0, 5 - (ReviveClock - _fallTime));
        public AudioSource Music => _songSource;
        public IGamePresentation Presenter { get; private set; }
        public IReadOnlyList<RhythmPad> Tiles => _pads;
        public float PlaybackRate => _rate;
        public bool Descending => _inFlight && JumpPercent > .5f;
        public float JumpPercent => _flightLength > .0001f ? (Actor.position.z - _takeoff.z) / _flightLength : 0;
        private readonly List<RhythmPad> _pads = new List<RhythmPad>();
        private readonly List<Collider> _starTargets = new List<Collider>();
        private ComboScore _score => _sessionFactory.Current.Score;
        private CourierMotion _motion;
        private Transform _padRoot, _stageRig, _finishRig;
        private AudioSource _songSource, _cueSource;
        private Camera _camera;
        private Vector3 _takeoff;
        private float _flightLength, _height, _finishLineZ, _chartOriginZ, _steeringX, _gestureX, _gestureLane, _fallTime, _shieldDeadline, _victoryTime;
        private float _rate = 1, _volume = 1;
        private double _musicEpoch, _timeAtStart;
        // Public islands use the offset authored in their own chart. Keep legacy
        // calibration data intact for the original catalog and editor fixtures.
        private float UserDelay => IslandActive ? 0f : Progression.State.settings.rhythmLineHeight;
        private double EffectiveDelay => Endless ? Map.delayTime : _rate * (Map.delayTime * (2 - _rate) + Mathf.Max(UserDelay, 0));
        private bool _dragging, _inFlight, _secondChanceUsed, _onFinalJump, _resultStored, _onMeadow, _victory, _shieldLanding;
        private int _circuit, _theme;
        private RhythmPad _previousPad;
        private Collider _finishCollider;
        private string _attemptKey;
        private string _courierId;
        private bool _courierPending;
        private ISongCatalog _catalog;
        private IGameResources _resources;
        private IAudioClock _songClock;
        private CourierSelection _couriers;
        private SceneRenderSettings _renderSettings;
        private bool _initialized;
        private RunSessionFactory _sessionFactory;
        private readonly Dictionary<string,AudioClip> _cueClips = new(StringComparer.Ordinal);
        private readonly List<RhythmPad> _animatedPads=new();
        private readonly List<RhythmPad> _steeringNotes=new();
        private readonly List<RhythmPad> _holdPads=new();

        [Inject]
        public void Construct(StageKit assets, ISongCatalog catalog, PlayerJourney progression,
            IGameResources resources, IAudioClock audioClock,
            SceneRenderSettings renderSettings, RunSessionFactory runSessions,
            CourierSelection couriers)
        {
            Assets = assets ?? throw new ArgumentNullException(nameof(assets));
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            Progression = progression ?? throw new ArgumentNullException(nameof(progression));
            _resources = resources ?? throw new ArgumentNullException(nameof(resources));
            _songClock = audioClock ?? throw new ArgumentNullException(nameof(audioClock));
            _couriers = couriers ?? throw new ArgumentNullException(nameof(couriers));
            _renderSettings = renderSettings ?? throw new ArgumentNullException(nameof(renderSettings));
            _sessionFactory = runSessions ?? throw new ArgumentNullException(nameof(runSessions));
        }

        public void Initialize()
        {
            if (_initialized) throw new InvalidOperationException("The game has already started.");
            if (_catalog == null) throw new InvalidOperationException("The game must be composed before startup.");
            _initialized = true;
            Application.runInBackground = Application.platform != RuntimePlatform.Android;
            _mobileRendering = Application.isMobilePlatform;
            Application.targetFrameRate = _mobileRendering ? 30 : 60;
            Screen.orientation = ScreenOrientation.Portrait;
            Songs = _catalog.Songs;
            if (Presenter is RadioArchipelago.UI.RadioMenuPresenter) _couriers.BindWardrobe(Progression);
            Progression.Changed += NotifyChanged;
            _couriers.Changed += OnCourierChanged;
            _songSource = gameObject.AddComponent<AudioSource>(); _songSource.playOnAwake = false;
            _cueSource = gameObject.AddComponent<AudioSource>(); _cueSource.playOnAwake = false;
            CreateVoiceSource();
            _padRoot = new GameObject("Beatmap pads").transform;
            _padRoot.SetParent(transform, false);
            Actor = new GameObject("Radio courier actor").transform;
            Actor.SetParent(transform, false);
            var body = Actor.gameObject.AddComponent<Rigidbody>();
            body.useGravity = false; body.isKinematic = true;
            var sphere = Actor.gameObject.AddComponent<SphereCollider>();
            sphere.radius = .25f; sphere.isTrigger = true;
            Actor.gameObject.AddComponent<LandingSensor>().owner = this;
            RebuildCourier();
            // Resolve archived IDs before loading a map, a track or a preview clip.
            var selected = Presenter is RadioArchipelago.UI.RadioMenuPresenter
                ? RadioArchipelago.UI.RadioIslandMenuPolicy.ResolveSelection(
                    RadioArchipelago.UI.RadioIslandMenuPolicy.VisibleSongs(Songs), Progression.State.selectedSong, Progression)
                : Songs.FirstOrDefault(s => s.id == Progression.State.selectedSong) ?? Songs[0];
            // In the mobile build the bootstrap scene has no full-size island
            // dependency. Start the UI and preview audio before preparing a run.
            if (islandStage && !islandStage.Definition && Presenter is RadioArchipelago.UI.RadioMenuPresenter)
            {
                OpeningOnMenu=true;
                // Keep the Android presentation path for deferred-start reviews
                // even after BindPendingIsland clears OpeningOnMenu.
                _mobileRendering = true;
                Selected=selected;
                Phase=RunPhase.Menu;
                _sessionFactory.Begin();
                Actor.gameObject.SetActive(false);
                _stageRig=Instantiate(Assets.Prefab("Environment1"),transform).transform;
                _camera=_stageRig.GetComponentInChildren<Camera>(true);
                _camera.backgroundColor=new Color(.27f,.76f,1f);
                ApplyPhaseRendering(Progression.State.settings.postProcessing);
                StartMenuAudio();
            }
            else Prepare(selected, RunPhase.Menu);
            Debug.Log("CLOUD_BEAT_PLAYER_READY songs=" + Songs.Length + " courier=" + _couriers.SelectedId +
                " song=" + Selected.id + " menuOnly=" + OpeningOnMenu);
        }

        public void BindInterface(IGamePresentation presenter)
        {
            if (Presenter != null) throw new InvalidOperationException("A presenter is already attached.");
            Presenter = presenter ?? throw new ArgumentNullException(nameof(presenter));
        }

        public bool SelectSong(int catalogId) => SwitchTrack(catalogId, true);

        public bool PreviewTrack(int catalogId) => SwitchTrack(catalogId, false);

        private bool SwitchTrack(int catalogId, bool rememberSelection)
        {
            var song = Songs.FirstOrDefault(s => s.catalogId == catalogId);
            if (song == null) return false;
            if (!Progression.CanPlaySong(song.id)) return false;
            CommitRunReward();
            if (rememberSelection) { Progression.State.selectedSong = song.id; Progression.Save(); }
            Prepare(song, RunPhase.Menu);
            return true;
        }

        private void Prepare(SongRecord song, RunPhase phase)
        {
            SilenceVoice();
            _songSource.Stop();
            ResetLaps();
            BindPendingIsland(song);
            if (!Actor.gameObject.activeSelf) Actor.gameObject.SetActive(true);
            Selected = song; Map = _catalog.LoadMap(song.id);
            LoadIslandNotes();
            _attemptKey = _sessionFactory.Begin().Id; _resultStored = _secondChanceUsed = false; RunStarCount = RideStarCount = 0;
            _finishLineZ = Map.elements.First(e => e.kind == "FinishJump").pos.z;
            float delayLength = Mathf.Min(0, UserDelay) * Map.forwardSpeed;
            _chartOriginZ = 0; // Every lap stays in the same local chart and route coordinates.
            var firstTile = Map.elements.First(e => e.kind == "Start");
            firstTile.pos.z += delayLength; firstTile.jumpDistance -= delayLength; firstTile.gameTime += delayLength / Map.forwardSpeed;
            GameTime = firstTile.gameTime;
            _dragging = false; _steeringX = 0;
            _onFinalJump = _onMeadow = _victory = _shieldLanding = false; _shieldDeadline = -1;
            _previousPad = Support = null;
            CreateStageRig();
            SpawnPads();
            if (_courierPending) RebuildCourier();
            else BindIslandCourier();
            Actor.position = new Vector3(0, .25f, firstTile.pos.z);
            _motion.ResetMotion();
            _motion.PlayIdle();
            _motion.SetPaused(false);
            Phase = phase;
            FollowCamera(true);
            if (phase == RunPhase.Menu) StartMenuAudio();
            NotifyChanged();
        }

        private void CreateStageRig()
        {
            if (_stageRig != null) { _stageRig.gameObject.SetActive(false); Destroy(_stageRig.gameObject); }
            if (_finishRig != null) { _finishRig.gameObject.SetActive(false); Destroy(_finishRig.gameObject); }
            _theme = Progression.Config.islandTheme;
            var environment = Assets.prefabs.FirstOrDefault(p => p.name == "Environment" + _theme);
            if (environment == null) throw new InvalidOperationException("Island camera unavailable: " + _theme);
            _stageRig = Instantiate(environment.asset).transform;
            _stageRig.SetParent(transform, true);
            _stageRig.name = "Stage rig " + _theme;
            var cameras = _stageRig.GetComponentsInChildren<Camera>(true);
            _camera = cameras.FirstOrDefault(c => c.gameObject.activeInHierarchy) ?? cameras.FirstOrDefault();
            foreach (var camera in cameras) camera.enabled = camera == _camera;
            foreach (var canvas in _stageRig.GetComponentsInChildren<Canvas>(true)) canvas.gameObject.SetActive(false);
            var platform = Assets.prefabs.FirstOrDefault(p => p.name == "EndPlatform" + _theme);
            if (platform != null)
            {
                _finishRig = Instantiate(platform.asset).transform;
                _finishRig.SetParent(transform, true);
                _finishRig.name = "Reward meadow";
                _finishRig.gameObject.SetActive(true);
            }
            if (IslandActive) islandStage.PrepareEnvironment(_stageRig, _camera);
        }

        private void OnCourierChanged()
        {
            // The podium has its own model. Defer the covered world actor even
            // when the island has already been loaded by a previous run.
            if (MenuWorldHidden) _courierPending = true;
            else RebuildCourier();
        }

        public void RebuildCourier()
        {
            if (Actor == null || _couriers == null) return;
            // Mobile startup hides the world actor while the menu previews
            // outfits. Baking an inactive skin would give the light rig zero
            // bounds. Apply the last selection once the stage is active.
            if (!Actor.gameObject.activeInHierarchy) { _courierPending = true; return; }
            _courierPending = false;
            if (islandStage != null) islandStage.RestoreCourierParent(Actor);
            foreach (Transform child in Actor) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
            var definition = _couriers.SelectedDefinition;
            if (definition.prefab == null) throw new InvalidOperationException("The selected courier has no model: " + definition.id);
            var instance = Instantiate(definition.prefab, Actor, false);
            _couriers.ApplyTo(instance);
            instance.name = definition.id;
            instance.transform.localPosition = new Vector3(0, -.25f, 0);
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one * (IslandActive ? islandStage.Definition.CourierScale : .47f);
            _motion = instance.GetComponent<CourierMotion>();
            if (_motion == null) throw new InvalidOperationException("The courier has no presentation rig: " + definition.id);
            _motion.ResetMotion();
            var lighting = new GameObject("Courier lighting"); lighting.transform.SetParent(Actor, false);
            var front = IslandActive ? Vector3.back : _camera != null ? _camera.transform.position - Actor.position : Vector3.back;
            _courierLights = lighting.AddComponent<CourierLightingRig>();
            _courierLights.Initialize(_couriers.Lighting, instance, front, ~0);
            _courierId = definition.id;
            if (Phase==RunPhase.Playing || Phase==RunPhase.Paused) PrepareVoice();
            BindIslandCourier();
            NotifyChanged();
        }

        private void SpawnPads()
        {
            foreach (Transform child in _padRoot) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
            _pads.Clear();
            _starTargets.Clear(); _finishCollider = null;
            _animatedPads.Clear();
            _steeringNotes.Clear();
            _holdPads.Clear();
            var phrases=new Dictionary<int,BeatPhrase>(Map.segments.Length);
            foreach(var phrase in Map.segments) phrases.TryAdd(phrase.sourceIndex,phrase);
            foreach (var element in Map.elements.OrderBy(e => e.pos.z).ThenBy(e => e.sourceIndex))
            {
                string stem = element.id == 0 ? "Jump1" : element.id == 1 ? "Jump2" : element.id == 2 || element.id == 3 ? "Hold" : element.id == 4 ? "Follow" : element.id == 5 ? "FollowMid" : element.id == 6 ? "FollowEnd" : "MidShotItem";
                var instance = Instantiate(Assets.Prefab(stem), _padRoot, false);
                instance.name=stem;
                instance.transform.position=element.pos;
                phrases.TryGetValue(element.sourceIndex,out var segment);
                var tile = instance.AddComponent<RhythmPad>();
                tile.Initialize(this, element, segment, element.id == 5);
                if ((element.id == 2 || element.id == 3) && segment != null)
                {
                    var box = instance.GetComponentsInChildren<BoxCollider>(true).FirstOrDefault();
                    if (box != null)
                    {
                        float length = segment.endZ - segment.z;
                        var size = box.size; size.z = length + 1.2f; box.size = size;
                        var center = box.center; center.z = length * .5f; box.center = center;
                    }
                }
                if ((element.id == 2 || element.id == 3) && segment != null)
                {
                    PadEffects.SetHoldMarker(instance, Assets.Prefab("Hold_Light"));
                    PadEffects.Configure(instance, element, segment);
                    var ticks = segment.holdTicks ?? Array.Empty<HoldTick>();
                    foreach (var tick in ticks.Where(t => t.z > element.pos.z + .01f))
                    {
                        var point = PadEffects.CreateHoldMarker(instance, new Vector3(element.pos.x, element.pos.y, tick.z));
                        if (point == null) throw new InvalidOperationException("Cannot spawn a hold pearl.");
                        var pointElement = new PadNote { id = 9, kind = "HoldPoint", pos = point.transform.position, sourceIndex = element.sourceIndex, gameTime = tick.gameTime };
                        var binding = point.AddComponent<RhythmPad>(); binding.Initialize(this, pointElement, segment, true);
                        PadEffects.RestartLap(point);
                        _pads.Add(binding);
                    }
                    var exit = instance.transform.Find("Jump");
                    if (exit == null) throw new InvalidOperationException("Missing takeoff zone on a hold.");
                    var exitElement = new PadNote { id = 8, kind = "HoldExit", pos = exit.position, jumpDistance = element.jumpDistance, sourceIndex = element.sourceIndex };
                    var exitBinding = exit.gameObject.AddComponent<RhythmPad>(); exitBinding.Initialize(this, exitElement, segment, true);
                    _pads.Add(exitBinding);
                }
                else if (element.id != 7) PadEffects.Configure(instance, element, segment);
                _pads.Add(tile);
                if (element.updateType!=0) _animatedPads.Add(tile);
                if (element.id==5) _steeringNotes.Add(tile);
                if (element.id==2 || element.id==3) _holdPads.Add(tile);
            }
            _pads.Sort((a, b) => a.initialZ.CompareTo(b.initialZ));
            if (UsesIslandWallet && islandStage.Definition.FinishCurrencyPrefab != null)
            {
                int ride = 0;
                foreach (var tile in _pads)
                    if (tile.element.id == 4 && tile.element.updateType == 2 && tile.segment?.path?.Length >= 2)
                        tile.GlideStars = new RadioArchipelago.World.IslandGlideStars(tile.segment, ride++);
            }
            if (_finishRig != null)
            {
                _finishRig.position = Vector3.forward * (_finishLineZ + 5);
                _finishRig.gameObject.SetActive(!Endless);
                var endElement = new PadNote { id = 10, kind = "EndPlatform", pos = _finishRig.position, sourceIndex = int.MaxValue };
                var end = _finishRig.gameObject.AddComponent<RhythmPad>(); end.Initialize(this, endElement);
                _pads.Add(end);
                foreach (Transform node in _finishRig.GetComponentsInChildren<Transform>(true))
                {
                    if (node.name.StartsWith("Pickable", StringComparison.Ordinal) && node.TryGetComponent<Collider>(out var collider)) _starTargets.Add(collider);
                    if (node.name == "FinalTile01") _finishCollider = node.GetComponent<Collider>();
                }
            }
            if (IslandActive) { islandStage.BindTrack(_pads); islandStage.BindFinishCoins(_starTargets); }
        }

        public void BeginRun()
        {
            if (Phase != RunPhase.Menu && Phase != RunPhase.Ready) return;
            if (!Progression.CanPlaySong(Selected.id)) return;
            if (pendingIsland != null) Prepare(Selected, RunPhase.Ready);
            if (_courierPending) RebuildCourier();
            var start = _pads.First(t => t.element.kind == "Start");
            ResetLaps();
            // Only legacy, non-island charts can override the normal starting tempo.
            if (!Endless && !IslandActive && Selected.catalog?.speedAdd is { Length: > 0 } speedAdd)
                SetPlaybackRate(1f + speedAdd[0]);
            PreviousBestScore = Progression.BestScore(Selected.id,Endless);
            IsNewRecord = false;
            Progression.CountAttempt(Selected.id);
            if (_finishRig != null) _finishRig.gameObject.SetActive(!Endless);
            _previousPad = start; start.MarkConsumed();
            PrepareVoice();
            LaunchCourier(start.element.pos, start.element.jumpDistance);
            Schedule(start.element.gameTime);
            Phase = RunPhase.Playing;
            NotifyChanged();
        }

        private void Schedule(double gameTime)
        {
            _songSource.Stop(); _songSource.clip = _catalog.LoadAudio(Selected); _songSource.loop = Endless;
            // The compressed menu preview is separate. Decode the gameplay master before
            // taking the DSP timestamp so first-play loading cannot shift the beat clock.
            if (IslandActive && _songSource.clip.loadState == AudioDataLoadState.Unloaded)
                _songSource.clip.LoadAudioData();
            _songSource.pitch = _rate; ApplySavedMix();
            double audioTime = gameTime - _chartOriginZ / Map.forwardSpeed - Mathf.Min(UserDelay, 0) - EffectiveDelay;
            if (Endless && _circuit>0 && audioTime<0) audioTime+=LapDuration;
            _timeAtStart = gameTime; _musicEpoch = _songClock.DspTime;
            _songSource.timeSamples = Mathf.Clamp((int)Math.Round(Math.Max(0, audioTime) * _songSource.clip.frequency), 0, _songSource.clip.samples - 1);
            if (audioTime < _songSource.clip.length) _songSource.PlayScheduled(_musicEpoch + Math.Max(0, -audioTime) / _rate);
#if UNITY_EDITOR
            ObserveEditorTiming("schedule", null);
#endif
        }

        private void StartMenuAudio()
        {
            _songSource.clip = _catalog.LoadAudio(Selected, true);
            _songSource.pitch = 1; _songSource.loop = true; ApplySavedMix();
            if (_songSource.clip != null) _songSource.Play();
        }

        private void LaunchCourier(Vector3 point, float distance, bool jumpFromPad=false)
        {
            _shieldLanding = false;
            Support = null; _takeoff = point; _flightLength = Mathf.Max(.01f, distance);
            _height = JumpPhysics.HeightForDistance(_flightLength); _inFlight = true;
            _motion.PlayJump(_flightLength / Mathf.Max(.01f, Map.forwardSpeed * _rate));
            if (jumpFromPad) TryJumpVoice();
            _motion.SetFlightProgress(0);
        }

        private void Update()
        {
            if (Actor == null || AdInputBlocked) return;
            _motion.SetPaused(Phase == RunPhase.Paused);
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                if (Phase == RunPhase.Playing) Pause();
                else if (Phase == RunPhase.Paused) Resume();
                else if (Presenter is RadioArchipelago.UI.RadioMenuPresenter menu) { menu.HandleBack(); return; }
                else Home();
            }
            if (Phase == RunPhase.Playing)
            {
                if (_victory)
                {
                    float elapsed = Time.unscaledTime - _victoryTime;
                    var at = Actor.position; at.x = Mathf.Lerp(at.x, 0, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 8)); Actor.position = at;
                    if (elapsed < 1 && _stageRig != null) _stageRig.position += Vector3.forward * Map.forwardSpeed * _rate * Mathf.Cos(elapsed * Mathf.PI * .5f) * Time.unscaledDeltaTime;
                    if (elapsed >= (IslandActive ? RadioArchipelago.World.IslandFinishCelebration.Duration : 2f)) Complete();
                    return;
                }
                AdvanceVoiceClock();
                bool touching = ReadSteering();
                double previousTime = GameTime;
                double targetTime = _timeAtStart + Math.Max(0, _songClock.DspTime - _musicEpoch) * _rate;
                var previousPosition = Actor.position;
                float targetX = JumpPhysics.SteerLateral(previousPosition.x, _steeringX, Time.unscaledDeltaTime, touching);
                _motion.SetFacing(Mathf.Clamp((targetX - previousPosition.x) * IslandLateralScale * 160, -25, 25));
                int steps = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs((float)targetTime * Map.forwardSpeed - previousPosition.z) / .12f), 1, 1024);
                // Preserve the native once-per-frame lateral damping while sampling the real arc
                // densely enough that authored thin checkpoint/finish colliders survive a render hitch.
                for (int sample = 1; sample <= steps; sample++)
                {
                float fraction = (float)sample / steps;
                GameTime = previousTime + (targetTime - previousTime) * fraction;
                float z = (float)GameTime * Map.forwardSpeed;
                foreach (var tile in _animatedPads) tile.Tick(z);
                var position = Actor.position;
                position.x = Mathf.Lerp(previousPosition.x, targetX, fraction);
                position.z = z;
                if (Support != null)
                {
                    position.y = Support.TopY + .25f;
                }
                if (_inFlight) position.y = JumpPhysics.JumpY(_takeoff.y, _height, (z - _takeoff.z) / _flightLength) + .25f;
                Actor.position = position;
                if (Support != null && Support.GlideStars != null &&
                    Support.GlideStars.Collect(position.x, position.z, IslandLateralScale, islandStage.Definition.DistanceScale))
                {
                    RunStarCount++;
                    RideStarCount++;
                    PlayEffect("Twinkle");
                    Progression.CollectStar();
                }
                Physics.SyncTransforms();
                foreach (var tile in _pads)
                    if (!tile.consumed && !(Endless && tile.element.id==10) && Mathf.Abs(tile.initialZ - z) < 2 && TouchesPad(tile, position, .25f)) HitPad(tile);
                foreach (var tile in _steeringNotes)
                    if (!tile.consumed && z > tile.initialZ + 1)
                    { tile.MarkConsumed(); _score.BreakStreak(); NotifyChanged(); }
                foreach (var hold in _holdPads)
                    if (hold.consumed && hold.segment!=null && z<=hold.segment.endZ+.6f) PadEffects.UpdateHoldFill(hold.gameObject, z);
                if (Support != null && Support.element.id != 10 && !TouchesPad(Support, Actor.position, .25f))
                {
                    if (Time.unscaledTime < _shieldDeadline) RecoverOnRoute();
                    else { Die(); FollowCamera(false); return; }
                }
                if (_inFlight && Actor.position.y < -1 && Time.unscaledTime < _shieldDeadline)
                    RecoverOnRoute();
                if (Actor.position.y < -2 || _shieldLanding && Time.unscaledTime >= _shieldDeadline)
                {
                    Die();
                    FollowCamera(false); return;
                }
                if (_onMeadow)
                {
                    foreach (var coin in _starTargets)
                        if (coin != null && coin.enabled && coin.gameObject.activeInHierarchy && (coin.ClosestPoint(Actor.position) - Actor.position).sqrMagnitude <= .06251f)
                        {
                            coin.enabled = false;
                            var art = coin.transform.Find("Art"); if (art != null) art.gameObject.SetActive(false);
                            var effect = coin.transform.Find("Chime");
                            if (effect != null) { effect.gameObject.SetActive(true); foreach (var particle in effect.GetComponentsInChildren<ParticleSystem>(true)) particle.Play(false); }
                            RunStarCount++; PlayEffect("Twinkle");
                            if(UsesIslandWallet) Progression.CollectStar();
                            else NotifyChanged();
                        }
                    if (_finishCollider != null && (_finishCollider.ClosestPoint(Actor.position) - Actor.position).sqrMagnitude <= .06251f)
                    {
                        _victory = true; _victoryTime = Time.unscaledTime;
                        SilenceVoice();
                        PlayEffect("Fanfare");
                        if (UsesIslandWallet && !Endless)
                        {
                            IsNewRecord=Score>PreviousBestScore;
                            _resultStored=true;
                            Progression.SaveVictory(_attemptKey,Selected.id,Score,ProgressMarks,RunStarCount,DateTime.Now);
                        }
                        NotifyChanged();
                        break;
                    }
                }
                if (_onFinalJump && Endless && GameTime >= LapDuration)
                {
                    RestartCircuit(targetTime);
                    return;
                }
                }
                if (_inFlight) _motion.SetFlightProgress(JumpPercent);
                FollowCamera(false);
            }
            else if (Phase == RunPhase.Dead)
            {
                Actor.position += Vector3.down * Time.unscaledDeltaTime * 5;
                if (!CanWaitForRevive) AcceptFailure();
            }
        }

        private bool ReadSteering()
        {
            if (Presenter != null && Presenter.IsBlockingInput) { _dragging = false; return false; }
            bool held = false, touching = false; float pointer = 0;
            if (Touchscreen.current?.primaryTouch.press.isPressed == true) { held = touching = true; pointer = Touchscreen.current.primaryTouch.position.ReadValue().x; }
            else if (Mouse.current?.leftButton.isPressed == true) { held = true; pointer = Mouse.current.position.ReadValue().x; }
            if (held)
            {
                if (!_dragging) { _gestureX = pointer; _gestureLane = Actor.position.x; }
                _steeringX = JumpPhysics.DragTargetX(pointer, Screen.width, touching, ref _gestureX, ref _gestureLane);
                if (!touching && IslandLateralScale > 1)
                    _steeringX = ClampIslandPointerTarget(_steeringX, pointer, ref _gestureX, ref _gestureLane);
            }
            _dragging = held;
            if (Keyboard.current != null)
            {
                float axis = (Keyboard.current.rightArrowKey.isPressed || Keyboard.current.dKey.isPressed ? 1 : 0) - (Keyboard.current.leftArrowKey.isPressed || Keyboard.current.aKey.isPressed ? 1 : 0);
                _steeringX = Mathf.Clamp(_steeringX + axis * Time.unscaledDeltaTime * 6.6f, -1.5f, 1.5f);
            }
            return touching;
        }

        public void HitPad(RhythmPad tile)
        {
            if (Phase != RunPhase.Playing || tile.consumed || tile.element == null) return;
            // The broad pickup collider begins 80–115 ms before a glide note.
            // Keep its lateral tolerance, but wait for the nearest timing step.
            // Update still checks the same contact on every movement substep.
            if ((tile.element.id == 5 || tile.element.id == 6) && IslandActive &&
                ((Support != null && Support.GlideStars != null) ||
                 islandStage.Definition.FinishTheme >= RadioArchipelago.World.IslandFinishTheme.DrumValley) &&
                Actor.position.z < tile.initialZ-.04f) return;
            // Physics trigger callbacks must obey the same narrowed chart-space
            // width as the continuous contact/support checks on widened islands.
            if (IslandLateralScale > 1 && !TouchesPad(tile, Actor.position, .25f)) return;
            if (tile.element.id == 7) return;
            if (tile.element.id == 10)
            {
                if (Endless) return;
                if (_inFlight && !Descending) return;
                tile.MarkConsumed(); Support = tile; _inFlight = false; _shieldLanding = false; _onMeadow = true;
                _motion.PlayLanding(1.1f);
                if (IslandActive && islandStage.GroundFinishPath != null) _motion.PlayFinishRun();
                else _motion.PlayEnd();
                return;
            }
            if (tile.element.id == 8)
            {
                if (Support == null || Support.element.sourceIndex != tile.element.sourceIndex) return;
                tile.MarkConsumed();
                LaunchCourier(tile.element.pos, tile.element.jumpDistance, true);
                return;
            }
            if (tile.element.id == 5 || tile.checkpoint)
            {
                AwardNote(tile, JumpPhysics.IsPerfect(LandingOffset(tile), true, false));
                tile.MarkConsumed(); return;
            }
            if (_inFlight && !Descending) return;
            if (_previousPad != null && tile.element.pos.z <= _previousPad.element.pos.z) return;
            float arrivingFlight = _flightLength / Mathf.Max(.01f, Map.forwardSpeed * _rate);
            _motion.PlayLanding(Mathf.Lerp(.65f, 1.25f, Mathf.InverseLerp(.3f, 1.3f, arrivingFlight)));
            tile.MarkConsumed(); _previousPad = tile;
            bool slider = tile.element.id == 2 || tile.element.id == 3 || tile.element.id == 4;
            // Grade the pink carrier at its authored entry before it starts
            // following the player. Only the invisible exit has no aiming target.
            AwardNote(tile, JumpPhysics.IsPerfect(LandingOffset(tile), slider, tile.element.id == 6));
            if (slider)
            {
                _inFlight = false; _shieldLanding = false; Support = tile;
                Actor.position = new Vector3(Actor.position.x, tile.TopY + .25f, Actor.position.z);
                RidePad(tile);
            }
            else LaunchCourier(tile.transform.position, tile.element.jumpDistance, true);
            if (tile.element.kind == "FinishJump") _onFinalJump = true;
        }

        private void AwardNote(RhythmPad tile, bool perfect)
        {
#if UNITY_EDITOR
            ObserveEditorTiming("score-contact", tile);
            _editorTimingTile = tile;
#endif
            _score.Apply(perfect); Feedback = perfect ? "Perfect" : "Great";
            if (perfect) PlayEffect("Pearl");
#if UNITY_EDITOR
            _editorTimingTile = null;
#endif
            PadEffects.OnHit(tile.gameObject, perfect, tile.element.id == 2 || tile.element.id == 3, Streak);
#if UNITY_ANDROID || UNITY_IOS
            if (Progression.State.settings.vibration) Handheld.Vibrate();
#endif
            NotifyChanged();
        }

        public void ExitPad(RhythmPad tile)
        {
            if (Phase != RunPhase.Playing || Support != tile) return;
            if (tile.segment != null && Actor.position.z >= tile.segment.endZ - .1f)
                LaunchCourier(new Vector3(tile.CenterX, tile.TopY, tile.segment.endZ), tile.element.jumpDistance, true);
        }

        private void RidePad(RhythmPad tile)
        {
            float remaining = tile.segment != null ? tile.segment.endZ - Actor.position.z
                : tile.element.mfendPos - Mathf.Max(0, Actor.position.z - tile.initialZ);
            float duration = Mathf.Max(.08f, remaining / Mathf.Max(.01f, Map.forwardSpeed * _rate));
            _motion.PlaySupportedRide(duration);
        }

        private void RecoverOnRoute()
        {
            // Native invincibility resets Y at the current chart position. It neither seeks
            // the song to another note nor declares a finish without the actual final trigger.
            Support = null; _inFlight = false; _shieldLanding = true;
            var position = Actor.position; position.y = .25f; Actor.position = position;
        }

        private void Die()
        {
            if (Phase != RunPhase.Playing) return;
            _songSource.Stop(); SilenceVoice(); _score.BreakStreak(); _fallTime = Time.unscaledTime;
            if (!Endless) Progression.FlushPickups();
            PlayEffect("Tumble");
            Phase = RunPhase.Dead; Feedback = "";
            if (!CanWaitForRevive) { AcceptFailure(); return; }
            NotifyChanged();
        }

        public void Pause()
        {
            if (Phase != RunPhase.Playing || _victory) return;
            _shieldAtPause = Mathf.Max(0,_shieldDeadline-Time.unscaledTime);
            _songSource.Stop(); SilenceVoice(); Phase=RunPhase.Paused; _motion.SetPaused(true); _dragging=false;
            Progression.FlushPickups();
            NotifyChanged();
        }
        public void Resume()
        {
            if (Phase != RunPhase.Paused) return;
            Schedule(GameTime);
            _shieldDeadline = _shieldAtPause>0 ? Time.unscaledTime+_shieldAtPause : -1;
            Phase=RunPhase.Playing; _motion.SetPaused(false); NotifyChanged();
        }
        public void Retry() { CommitRunReward(); Prepare(Selected, RunPhase.Ready); }
        public void Home() { CommitRunReward(); Prepare(Selected, RunPhase.Menu); }
        public void NextSong()
        {
            if (Presenter is RadioArchipelago.UI.RadioMenuPresenter menu)
            {
                menu.SelectNextSong();
                return;
            }
            var next = NextSongRecord;
            if (next != null && SelectSong(next.catalogId)) return;
            Home(); Presenter.OpenPanel("MusicList_UIPanel");
        }
        public void Revive()
        {
            if (!CanRevive) return;
            _secondChanceUsed = true;
            var previous = _previousPad;
            GameTime = previous != null ? previous.element.gameTime : 0;
            _shieldDeadline = Time.unscaledTime + 3;
            _shieldLanding = false;
            var contact = previous != null ? previous.ContactPosition : Vector3.zero;
            Actor.position = contact + Vector3.up * .25f;
            _steeringX = Actor.position.x; _dragging = false;
            if (previous != null && (previous.element.id == 2 || previous.element.id == 3 || previous.element.id == 4))
            {
                Support = previous; _inFlight = false; RidePad(previous);
                if (previous.element.id == 2 || previous.element.id == 3)
                {
                    foreach (var exit in _pads.Where(t => t.element.id == 8 && t.element.sourceIndex == previous.element.sourceIndex)) exit.consumed = false;
                    PadEffects.ResetHoldFill(previous.gameObject, Actor.position.z);
                }
            }
            else LaunchCourier(contact, previous?.element.jumpDistance ?? 3.25f);
            Schedule(GameTime); Phase = RunPhase.Playing; NotifyChanged();
        }

        private void Complete()
        {
            if (Phase != RunPhase.Playing) return;
            _songSource.Stop();
            if (!IslandActive) _motion.PlayEnd();
            Phase = RunPhase.Results;
            if (!_resultStored)
            {
                _resultStored = true;
                Progression.SaveAttempt(Selected.id, ProgressMarks, Score, Endless, true, DateTime.Now);
            }
            NotifyChanged();
        }

        public void AcceptFailure()
        {
            if (Phase != RunPhase.Dead) return;
            Phase = RunPhase.Results;
            if (!_resultStored)
            {
                _resultStored = true;
                IsNewRecord=Endless && Score>PreviousBestScore;
                Progression.SaveAttempt(Selected.id, ProgressMarks, Score, Endless, false, DateTime.Now);
            }
            // Keep the reached lap and score available to the results card.
            SetPlaybackRate(1f);
            NotifyChanged();
        }

        private bool UsesIslandWallet => IslandActive && Presenter is RadioArchipelago.UI.RadioMenuPresenter;

        internal bool DoubleRunStars(RunReceipt offer)
        {
            return Phase == RunPhase.Results && _victory && UsesIslandWallet && offer != null &&
                ReferenceEquals(offer,CurrentReceipt) && Progression.DoubleIslandReward(_attemptKey);
        }

        public void CommitRunReward()
        {
            if (string.IsNullOrEmpty(_attemptKey) || Progression==null) return;
            if (UsesIslandWallet && Endless && !_resultStored &&
                (Phase==RunPhase.Playing || Phase==RunPhase.Paused || Phase==RunPhase.Dead))
            {
                _resultStored=true;
                IsNewRecord=Score>PreviousBestScore;
                Progression.SaveAttempt(Selected.id,ProgressMarks,Score,true,false,DateTime.Now);
            }
            Progression.FlushPickups();
        }
        private void PlayEffect(string resource)
        {
#if UNITY_EDITOR
            ObserveEditorTiming("effect-request", _editorTimingTile, resource);
#endif
            if (!_cueClips.TryGetValue(resource,out var clip))
            {
                clip=_resources.Load<AudioClip>("CloudBeat/Sounds/"+resource);
                _cueClips[resource]=clip;
            }
            if (clip != null && Progression.State.settings.sound)
            {
#if UNITY_EDITOR
                ObserveEditorTiming("effect-submit", _editorTimingTile, resource);
#endif
                _cueSource.PlayOneShot(clip);
#if UNITY_EDITOR
                ObserveEditorTiming("effect-return", _editorTimingTile, resource);
#endif
            }
        }

        private void FollowCamera(bool immediate)
        {
            if (IslandActive) { islandStage.UpdatePresentation(Actor.position, immediate); return; }
            if (_stageRig != null) _stageRig.position = Vector3.forward * Actor.position.z;
            if (_camera == null) return;
            float x = immediate ? Actor.position.x : Mathf.Lerp(_camera.transform.position.x, Actor.position.x, 1 - Mathf.Exp(-4.60517f * Time.unscaledDeltaTime / 5));
            _camera.transform.SetPositionAndRotation(new Vector3(x, 3.85f, Actor.position.z - 7.9f), Quaternion.Euler(20, 0, 0));
            _camera.fieldOfView = 45;
        }

        public void SetVolume(float volume) { _volume = Mathf.Clamp01(volume); ApplySavedMix(); }

        private void ApplySavedMix()
        {
            if (Progression == null) return;
            var settings = Progression.State.settings;
            PreviewMix(settings.musicVolume, settings.effectsVolume);
        }

        // While a slider is dragged only the two audio sources change.
        // The menu commits the final values on release.
        internal void PreviewMix(float music, float sounds)
        {
            float master = Progression.State.settings.sound ? _volume : 0;
            if (_songSource) _songSource.volume = master * Mathf.Clamp01(music);
            if (_cueSource) _cueSource.volume = master * Mathf.Clamp01(sounds);
            if (_voiceSource) _voiceSource.volume = master * Mathf.Clamp01(sounds) * VoiceGain;
        }

        internal void PreviewPickup()
        {
            if (Phase == RunPhase.Menu && _cueSource && _cueSource.volume > 0) PlayEffect("Twinkle");
        }
        public int GetSongBest(int id)
        {
            string key = Songs.FirstOrDefault(s => s.catalogId == id)?.id;
            return Progression.BestScore(key,Endless);
        }
        public int GetSongStars(int id)
        {
            string key = Songs.FirstOrDefault(s => s.catalogId == id)?.id;
            var record = Progression.State.songs.FirstOrDefault(s => s.id == key);
            return record == null ? 0 : Endless ? record.endlessStars : record.normalStars;
        }
        public void NotifyChanged()
        {
            if (Progression != null)
            {
                if (Actor != null && _courierId != _couriers.SelectedId) OnCourierChanged();
                var settings = Progression.State.settings;
                ApplySavedMix();
                _renderSettings.Apply(_camera, settings.postProcessing);
                ApplyPhaseRendering(settings.postProcessing);
            }
            Changed?.Invoke();
        }
        private void OnApplicationPause(bool paused) { if (paused) Pause(); }
        private void OnApplicationFocus(bool focused) { if (!focused) Progression?.FlushPickups(); }
        private void OnDestroy()
        {
            Progression?.FlushPickups();
            if (Progression != null) Progression.Changed -= NotifyChanged;
            if (_couriers != null) _couriers.Changed -= OnCourierChanged;
            if (_songSource != null) _songSource.Stop();
            if (_cueSource != null) _cueSource.Stop();
        }
    }
}
