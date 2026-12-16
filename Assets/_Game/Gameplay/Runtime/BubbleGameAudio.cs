using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BubbleRide.Gameplay
{
    public enum MissionSoundCue { Station, Countdown, Start, Gate, Stop }
    [Serializable] public sealed class BubbleSound
    {
        public string code;
        public AudioClip clip;
        [Range(0, 1)] public float volume = .5f;
        [Min(0)] public float cooldown = .12f;
    }

    // Bounded voice pools; no per-pop GameObjects, no dependence on translated HUD text.
    [DefaultExecutionOrder(100)]
    public sealed class BubbleGameAudio : MonoBehaviour
    {
        public static BubbleGameAudio Instance { get; private set; }
        public BubbleMissionRunner runner;
        public BubbleGameMenus menus;
        public BubbleVehicleInput input;
        public Transform fountain;
        public BubbleSound[] sounds = Array.Empty<BubbleSound>();
        [SerializeField] AudioClip mainMenuMusicClip;
        [SerializeField, Range(0, 1)] float mainMenuMusicVolume = .22f;
        [SerializeField] AudioClip[] drivingTracks = Array.Empty<AudioClip>();
        [SerializeField, Range(0, 1)] float drivingMusicVolume = .10f;
        [Range(0, 1)] public float effectsVolume = .8f, interfaceVolume = .7f, ambienceVolume = .45f;
        public int PlayedCount { get; private set; }
        public string LastCode { get; private set; }
        public bool WorldPaused { get; private set; }
        readonly Dictionary<string, BubbleSound> bank = new Dictionary<string, BubbleSound>();
        readonly Dictionary<string, float> nextAt = new Dictionary<string, float>();
        readonly Dictionary<AudioSource, float> effectGains = new Dictionary<AudioSource, float>();
        AudioSource[] ui, world;
        AudioSource underwater, water, mainMenuMusic, drivingMusic;
        float musicLevel = 1, effectsLevel = 1;
        int drivingTrackIndex;
        bool drivingMusicPaused;
        bool startedEngine, warned;

        void Awake()
        {
            Instance = this;
            foreach (var sound in sounds) if (sound != null && sound.clip != null) bank[sound.code] = sound;
            ui = CreatePool("UI", 3, true);
            world = CreatePool("Effect", 8, false);
            if (mainMenuMusicClip != null)
            {
                mainMenuMusic = MakeSource("Main Menu Music", true);
                mainMenuMusic.clip = mainMenuMusicClip;
                mainMenuMusic.loop = true;
                mainMenuMusic.volume = mainMenuMusicVolume;
            }
            if (drivingTracks.Length > 0) drivingMusic = MakeSource("Driving Music", false);
            underwater = MakeSource("Underwater", false);
            water = MakeSource("Fountain", false);
            SetLoop(underwater, "S40", .16f);
            SetLoop(water, "S41", .65f);
            water.spatialBlend = 1; water.rolloffMode = AudioRolloffMode.Linear;
            water.minDistance = 3; water.maxDistance = 26;
            if (fountain != null) water.transform.position = fountain.position + Vector3.up;
            else SetEffectGain(water, 0);
        }
        AudioSource MakeSource(string label, bool menu)
        {
            var go = new GameObject(label); go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>(); source.playOnAwake = false;
            source.spatialBlend = 0; source.ignoreListenerPause = menu; source.dopplerLevel = 0;
            source.priority = menu ? 80 : 128;
            return source;
        }
        AudioSource[] CreatePool(string label, int count, bool menu)
        {
            var pool = new AudioSource[count];
            for (int i = 0; i < count; i++) pool[i] = MakeSource(label + i, menu);
            return pool;
        }
        void SetLoop(AudioSource source, string code, float gain)
        {
            if (!bank.TryGetValue(code, out var entry)) return;
            source.clip = entry.clip; source.loop = true;
            SetEffectGain(source, entry.volume * gain * ambienceVolume);
            source.Play();
        }
        void SetEffectGain(AudioSource source, float gain)
        {
            effectGains[source] = gain;
            source.volume = gain * effectsLevel;
        }

        public void SetMusicLevel(float level)
        {
            musicLevel = Mathf.Clamp01(level);
            if (mainMenuMusic != null) mainMenuMusic.volume = mainMenuMusicVolume * musicLevel;
            if (drivingMusic != null) drivingMusic.volume = drivingMusicVolume * musicLevel;
        }

        public void SetEffectsLevel(float level)
        {
            effectsLevel = Mathf.Clamp01(level);
            foreach (var entry in effectGains) entry.Key.volume = entry.Value * effectsLevel;
        }
        void OnEnable()
        {
            Instance = this;
            if (underwater != null && underwater.clip != null) underwater.Play();
            if (water != null && water.clip != null) water.Play();
            WorldPaused = false;
            SetWorldPaused(!Driving);
            if (runner != null) { runner.SoundCue += MissionCue; runner.MissionFinished += Finished; }
            if (menus != null)
            {
                menus.ScreenChanged += ScreenChanged;
                UpdateMainMenuMusic(menus.MusicScreen);
            }
            if (input != null) input.HornPressed += Horn;
        }
        void OnDisable()
        {
            if (runner != null) { runner.SoundCue -= MissionCue; runner.MissionFinished -= Finished; }
            if (menus != null) menus.ScreenChanged -= ScreenChanged;
            if (input != null) input.HornPressed -= Horn;
            StopAllCoroutines();
            if (ui != null) foreach (var s in ui) if (s != null) s.Stop();
            if (world != null) foreach (var s in world) if (s != null) s.Stop();
            if (underwater != null) underwater.Stop();
            if (water != null) water.Stop();
            if (mainMenuMusic != null) mainMenuMusic.Stop();
            if (drivingMusic != null)
            {
                drivingMusic.Stop();
                drivingMusicPaused = false;
            }
            if (Instance == this) Instance = null;
        }
        bool Driving => (menus == null || menus.Screen == BubbleMenuScreen.Driving) && Time.timeScale > 0;
        void LateUpdate()
        {
            SetWorldPaused(!Driving);
            UpdateDrivingMusic();
            if (!Driving || runner == null || runner.State != MissionState.Active) return;
            if (!warned && runner.TimerStarted && runner.Current != null && runner.Current.timeLimit > 0 && runner.Remaining <= 10)
            { warned = true; Play("S22"); }
        }
        void SetWorldPaused(bool paused)
        {
            if (WorldPaused == paused) return;
            WorldPaused = paused;
            foreach (var source in world) { if (paused) source.Pause(); else source.UnPause(); }
            if (paused) { underwater.Pause(); water.Pause(); }
            else { underwater.UnPause(); water.UnPause(); }
        }
        public bool Play(string code, bool menu = false, float strength = 1)
        {
            if (!isActiveAndEnabled || (!menu && !Driving) || !bank.TryGetValue(code, out var sound)) return false;
            bool feedback = menu && (code is "S11" or "S13" or "S14");
            if (!feedback && nextAt.TryGetValue(code, out float next) && Time.unscaledTime < next) return false;
            var voice = feedback ? FindMenuFeedbackVoice(sound.clip) : FindIdleVoice(menu ? ui : world);
            if (voice == null) return false;
            if (voice.isPlaying) voice.Stop();
            nextAt[code] = Time.unscaledTime + sound.cooldown;
            voice.clip = sound.clip;
            SetEffectGain(voice, sound.volume * (menu ? interfaceVolume : effectsVolume) * Mathf.Clamp01(strength));
            voice.Play(); PlayedCount++; LastCode = code;
            return true;
        }

        static AudioSource FindIdleVoice(AudioSource[] pool)
        {
            foreach (var source in pool)
                if (!source.isPlaying) return source;
            return null;
        }

        AudioSource FindMenuFeedbackVoice(AudioClip clip)
        {
            bank.TryGetValue("S12", out var hover);
            AudioSource idle = null, hoverVoice = null, oldest = null;
            foreach (var source in ui)
            {
                if (!source.isPlaying)
                {
                    idle ??= source;
                    continue;
                }
                // A new press restarts the same cue without layering copies of it.
                if (source.clip == clip) return source;
                if (source.clip == hover?.clip) hoverVoice ??= source;
                if (oldest == null || source.time > oldest.time) oldest = source;
            }
            return idle ?? hoverVoice ?? oldest;
        }
        void MissionCue(MissionSoundCue cue)
        {
            switch (cue)
            {
                case MissionSoundCue.Station: warned = false; Play("S15"); break;
                case MissionSoundCue.Countdown: Play("S17"); break;
                case MissionSoundCue.Start: warned = false; Play("S18"); break;
                case MissionSoundCue.Gate: Play("S19"); break;
                case MissionSoundCue.Stop: Play("S21"); break;
            }
        }
        void Finished(MissionResultSnapshot result)
        {
            StopAllCoroutines();
            if (result.reason == MissionResultReason.Timeout) { Play("S06"); return; }
            if (result.reason == MissionResultReason.Cancelled) { Play("S23"); return; }
            Play("S24"); Play("S01", false, .55f);
            StartCoroutine(Celebrate(result.timed && result.medalRank > 0));
        }
        IEnumerator Celebrate(bool medal)
        {
            yield return new WaitForSeconds(.85f);
            Play("S39", false, .45f);
            if (medal) Play("S26", false, .7f);
            yield return new WaitForSeconds(.75f);
            Play("S42", false, .4f);
        }
        void Horn() => Play("S38");
        void UpdateMainMenuMusic(BubbleMenuScreen screen)
        {
            if (mainMenuMusic == null) return;
            if (screen != BubbleMenuScreen.Main) mainMenuMusic.Stop();
            else if (!mainMenuMusic.isPlaying) mainMenuMusic.Play();
        }

        void ScreenChanged(BubbleMenuScreen previous, BubbleMenuScreen current)
        {
            UpdateMainMenuMusic(menus.MusicScreen);
            UpdateDrivingMusic();
            if (previous == BubbleMenuScreen.Settings ||
                (previous == BubbleMenuScreen.Pause && current == BubbleMenuScreen.Driving))
                Play("S13", true);
            else if (current == BubbleMenuScreen.Pause) Play("S14", true);
            SetWorldPaused(!Driving);
            if (current == BubbleMenuScreen.Driving && !startedEngine)
            { startedEngine = true; Play("S35", false, .65f); }
        }

        void UpdateDrivingMusic()
        {
            if (drivingMusic == null) return;
            if (menus != null && menus.MusicScreen == BubbleMenuScreen.Main)
            {
                if (drivingMusic.isPlaying)
                {
                    drivingMusic.Pause();
                    drivingMusicPaused = true;
                }
                return;
            }

            if (drivingMusicPaused)
            {
                drivingMusic.UnPause();
                drivingMusicPaused = false;
            }
            if (drivingMusic.isPlaying) return;

            for (int i = 0; i < drivingTracks.Length; i++)
            {
                var clip = drivingTracks[drivingTrackIndex];
                drivingTrackIndex = (drivingTrackIndex + 1) % drivingTracks.Length;
                if (clip == null) continue;
                drivingMusic.clip = clip;
                drivingMusic.Play();
                return;
            }
        }
    }
}
