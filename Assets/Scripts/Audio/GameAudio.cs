using Escape.Core;
using Escape.Enemy;
using Escape.Player;
using System.Linq;
using UnityEngine;

namespace Escape.Audio
{
    /// <summary>
    /// 게임 소리 전체. 배경 소리, 추적자가 가까울수록 빨라지고 커지는 심장 소리, 발소리, 비명.
    /// 소리가 곧 긴장감이라서, 추적자가 상태(추적/수색)일 때 심장 소리가 더 커진다.
    /// </summary>
    public class GameAudio : MonoBehaviour
    {
        public static GameAudio Instance { get; private set; }

        [SerializeField] PlayerController player;
        [SerializeField] float heartbeatMaxDistance = 18f;

        AudioSource ambient, heart, steps, sfx, sfxLow, sfxHigh;
        AudioClip footstep, scream, sting, click, metal;
        AudioClip[] footsteps;

        /// <summary>Resources/Audio에 있는 소리 파일을 불러온다. 없으면 null (그때는 코드로 만든 소리로 대신한다).</summary>
        public static AudioClip Load(string name) => Resources.Load<AudioClip>("Audio/" + name);

        void Awake()
        {
            Instance = this;
            if (player == null) player = FindFirstObjectByType<PlayerController>();
            click = Load("Click") ?? ProceduralSounds.Click();

            ambient = NewSource("Ambient", Load("Amb_Drone") ?? ProceduralSounds.AmbientDrone(), loop: true, volume: 0.5f);
            heart = NewSource("Heartbeat", Load("Heartbeat") ?? ProceduralSounds.Heartbeat(), loop: true, volume: 0f);
            steps = NewSource("Steps", null, loop: false, volume: 0.6f);
            sfx = NewSource("Sfx", null, loop: false, volume: 1f);
            sfxLow = NewSource("SfxLow", null, loop: false, volume: 1f);
            sfxHigh = NewSource("SfxHigh", null, loop: false, volume: 1f);
            footsteps = new[] { Load("Footstep1"), Load("Footstep2"), Load("Footstep3"), Load("Footstep4") };
            if (footsteps.Any(c => c == null)) footsteps = new[] { ProceduralSounds.Footstep() };
            footstep = footsteps[0];
            scream = Load("Scream") ?? ProceduralSounds.Scream();
            sting = Load("Sting") ?? ProceduralSounds.Sting();
            growl = Load("Growl");

            // 층마다 다른 배경음: 위층일수록 순하고 지하2층이 가장 괴이하다 (파일이 없으면 공용 배경음)
            floorBeds = new AudioSource[TowerLayout.Floors];
            bool anyBed = false;
            for (int f = 0; f < floorBeds.Length; f++)
            {
                var clip = Load("Amb_F" + f);
                if (clip == null) continue;
                floorBeds[f] = NewSource("Ambient_F" + f, clip, loop: true, volume: 0f);
                floorBeds[f].Play();
                anyBed = true;
            }
            if (anyBed) ambient.volume = 0.12f;
            ambient.Play();
            heart.Play();
            nextEvent = Time.time + 12f;
        }

        // ---------- 층별 배경음과 불시에 들리는 소리 ----------

        AudioSource[] floorBeds;
        float nextEvent;
        int lastFloor = -1;

        // 층 번호 0=지하2 ... 4=3층. 배경음 크기, 불시 소리 간격(초), 크기, 종류
        static readonly float[] BedVolume = { 0.85f, 0.7f, 0.6f, 0.5f, 0.7f };   // 3층은 소리가 적어 0.4에서는 거의 안 들려 0.7로 올림 (그래도 실제 크기는 지하·1·2층보다 작다)
        static readonly float[] EventMin = { 7f, 12f, 20f, 30f, 45f };
        static readonly float[] EventMax = { 15f, 25f, 40f, 55f, 80f };
        static readonly float[] EventVolume = { 1f, 0.85f, 0.7f, 0.55f, 0.4f };
        static readonly string[][] EventClips =
        {
            new[] { "Ev_Moan", "Ev_Drip", "Ev_Scrape", "Ev_Knock", "Ev_Slam", "Whisper" },
            new[] { "Ev_Scrape", "Ev_Knock", "Ev_Moan", "Ev_Drip" },
            new[] { "Ev_Moan", "Ev_Drip", "Ev_Scrape", "Ev_Slam" },
            new[] { "Ev_Moan", "Ev_Scrape", "Ev_Knock" },
            new[] { "Ev_Creak" },   // 3층: 바람(배경음)과 끼익 소리만
        };

        void UpdateFloorAudio()
        {
            int floor = Mathf.Clamp(TowerLayout.FloorOf(player.transform.position.y), 0, TowerLayout.Floors - 1);
            for (int f = 0; f < floorBeds.Length; f++)
            {
                if (floorBeds[f] == null) continue;
                float target = f == floor ? BedVolume[f] : 0f;
                floorBeds[f].volume = Mathf.MoveTowards(floorBeds[f].volume, target, Time.deltaTime * 0.35f);
            }
            // 공용 저음 배경(웅웅)은 3층에서 끈다: 3층은 바람과 끼익 소리만 난다
            if (floorBeds.Any(b => b != null))
                ambient.volume = Mathf.MoveTowards(ambient.volume, floor == TowerLayout.Floors - 1 ? 0f : 0.12f, Time.deltaTime * 0.1f);
            if (floor != lastFloor)
            {
                lastFloor = floor;
                nextEvent = Mathf.Max(nextEvent, Time.time + 6f);   // 층을 옮긴 직후엔 잠시 조용하다
            }
            if (Time.time < nextEvent) return;
            nextEvent = Time.time + Random.Range(EventMin[floor], EventMax[floor]);

            var names = EventClips[floor];
            string pick = names[Random.Range(0, names.Length)];
            // 플레이어 주변 8~20m 어딘가에서 들린다 (방향은 무작위)
            var dir = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
            PlayAt(pick, player.transform.position + dir * Random.Range(8f, 20f), EventVolume[floor], 40f);
        }

        void OnEnable() => PlayerController.Stepped += OnStep;
        void OnDisable() => PlayerController.Stepped -= OnStep;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        AudioSource NewSource(string name, AudioClip clip, bool loop, float volume)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = loop;
            s.volume = volume;
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            return s;
        }

        /// <summary>소리 파일을 한 지점에서 입체음으로 한 번 재생한다 (문, 서랍, 레버 등). 파일이 없으면 아무것도 안 한다.</summary>
        public void PlayAt(string clipName, Vector3 position, float volume = 1f, float maxDistance = 28f, float startTime = 0f)
        {
            var clip = Load(clipName);
            if (clip == null || startTime >= clip.length - 0.05f) return;
            var go = new GameObject("Sfx_" + clipName);
            go.transform.position = position;
            var s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.volume = volume;
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 1.5f;
            s.maxDistance = maxDistance;
            s.pitch = Random.Range(0.94f, 1.06f);
            s.time = startTime;
            // 벽이나 닫힌 문 너머에서 나는 소리는 먹먹하고 작게 들린다
            if (player != null && Camera.main != null && !s.GetComponent<AudioLowPassFilter>())
            {
                var ear = Camera.main.transform.position;
                if (Physics.Linecast(ear, position, out var hit, ~0, QueryTriggerInteraction.Ignore)
                    && !hit.collider.transform.IsChildOf(player.transform))
                {
                    var lp = go.AddComponent<AudioLowPassFilter>();
                    lp.cutoffFrequency = 700f;
                    s.volume = volume * 0.65f;
                }
            }
            s.Play();
            Destroy(go, (clip.length - startTime) / Mathf.Max(0.5f, s.pitch) + 0.2f);
        }

        // ---------- 소리 저장과 불러오기 ----------
        // 재생 중인 소리를 저장했다가, 불러올 때 그 소리의 남은 부분을 이어서 들려 준다.

        struct LiveShot { public string name; public float vol, start, length; }
        readonly System.Collections.Generic.List<LiveShot> liveShots = new System.Collections.Generic.List<LiveShot>();

        /// <summary>재생한 한 번짜리 소리를 기록해 둔다 (아직 재생 중인 것만 남긴다).</summary>
        void Track(string name, AudioClip clip, float vol, float startOffset = 0f)
        {
            if (clip == null) return;
            liveShots.RemoveAll(l => Time.time - l.start >= l.length);
            liveShots.Add(new LiveShot { name = name, vol = vol, start = Time.time - startOffset, length = clip.length });
        }

        /// <summary>지금 재생 중인 소리를 저장용으로 내보낸다. spatial이면 자리가 있는 소리(문, 서랍 등)다.</summary>
        public void ExportSounds(System.Collections.Generic.List<SoundSave> list)
        {
            foreach (var a in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
            {
                if (a.clip == null || !a.gameObject.name.StartsWith("Sfx_") || a.gameObject.name.StartsWith("Sfx_Resumed_")) continue;
                if (a.time >= a.clip.length - 0.05f) continue;
                var p = a.transform.position;
                list.Add(new SoundSave { name = a.gameObject.name.Substring(4), spatial = true, x = p.x, y = p.y, z = p.z, vol = a.volume, maxDist = a.maxDistance, time = a.time });
            }
            foreach (var l in liveShots)
            {
                float t = Time.time - l.start;
                if (t < l.length - 0.05f) list.Add(new SoundSave { name = l.name, vol = l.vol, time = t });
            }
        }

        /// <summary>저장한 소리를 남은 부분부터 다시 들려 준다.</summary>
        public void RestoreSound(SoundSave s)
        {
            if (s.spatial) { PlayAt(s.name, new Vector3(s.x, s.y, s.z), s.vol, s.maxDist, s.time); return; }
            var clip = Load(s.name);
            if (clip == null || s.time >= clip.length - 0.05f) return;
            var go = new GameObject("Sfx_Resumed_" + s.name);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.clip = clip; src.volume = s.vol; src.spatialBlend = 0f; src.time = s.time;
            src.Play();
            Track(s.name, clip, s.vol, s.time);
            Destroy(go, clip.length - s.time + 0.2f);
        }

        /// <summary>플레이어 자신이 내는 소리(줍기, 인벤토리)를 한 번 재생한다.</summary>
        public void PlayUi(string clipName, float volume = 1f)
        {
            var clip = Load(clipName);
            if (clip != null) { sfx.PlayOneShot(clip, volume); Track(clipName, clip, volume); }
        }

        AudioClip growl;
        float nextGrowl;
        readonly System.Collections.Generic.Dictionary<ChaserAI, ChaserAI.State> lastStates = new System.Collections.Generic.Dictionary<ChaserAI, ChaserAI.State>();

        ChaserAI[] chasers = new ChaserAI[0];
        float nextScan;

        void Update()
        {
            if (player == null) return;
            UpdateFloorAudio();
            UpdateRideAudioFades();

            // 추적자가 여러 명(층마다 1명)이라 가끔 목록을 갱신한다
            if (Time.time >= nextScan)
            {
                chasers = FindObjectsByType<ChaserAI>(FindObjectsSortMode.None);
                nextScan = Time.time + 1f;
            }

            // 가장 위협적인 추적자를 기준으로 심장 소리를 정한다
            float closeness = 0f;
            foreach (var c in chasers)
            {
                if (c == null || !c.isActiveAndEnabled) continue;
                float dist = Vector3.Distance(player.transform.position, c.transform.position);
                // 다른 층이면 거리를 크게 보정 (벽과 바닥이 가로막는다)
                if (c.Floor != Escape.Core.TowerLayout.FloorOf(player.transform.position.y)) dist += 14f;
                float k = 1f - Mathf.Clamp01(dist / heartbeatMaxDistance);
                // 추적자가 추격을 시작하면 으르렁거린다 (가까울 때만, 너무 자주는 아니게)
                if (lastStates.TryGetValue(c, out var prev) && prev != ChaserAI.State.Chase && c.Current == ChaserAI.State.Chase
                    && growl != null && dist < 32f && Time.time >= nextGrowl)
                {
                    PlayAt("Growl", c.transform.position, 1f, 36f);
                    nextGrowl = Time.time + 6f;
                }
                lastStates[c] = c.Current;
                if (c.Current == ChaserAI.State.Chase) k = Mathf.Max(k, 0.7f);
                else if (c.Current == ChaserAI.State.Search) k = Mathf.Max(k, 0.25f);
                closeness = Mathf.Max(closeness, k);
            }

            heart.volume = Mathf.Lerp(heart.volume, closeness, 3f * Time.deltaTime);
            heart.pitch = Mathf.Lerp(0.85f, 1.6f, closeness);
        }

        // ---------- 엘리베이터 ----------

        AudioClip ding, hum, whisper;
        AudioSource humSource, whisperSource;
        Coroutine dreadRoutine;

        public void PlayDing()
        {
            if (ding == null) ding = Load("Ding") ?? ProceduralSounds.Ding();
            sfx.PlayOneShot(ding, 0.9f);
            Track("Ding", ding, 0.9f);
        }

        /// <summary>엘리베이터가 움직이는 동안 낮은 윙윙 소리를 켜고 끈다.</summary>
        public void SetElevatorHum(bool on)
        {
            if (humSource == null)
            {
                hum = Load("ElevatorHum") ?? ProceduralSounds.ElevatorHum();
                humSource = NewSource("ElevatorHum", hum, loop: true, volume: 0f);
            }
            // 소리가 뚝 켜지고 끊기지 않게 서서히 키우고 줄인다 (Update에서 따라간다)
            humTarget = on ? 0.5f : 0f;
            if (on && !humSource.isPlaying) { humSource.volume = 0f; humSource.Play(); }
        }

        float humTarget;

        /// <summary>엘리베이터 윙윙 소리와 속삭임이 갑자기 끊기지 않게 부드럽게 줄인다.</summary>
        void UpdateRideAudioFades()
        {
            float dt = Time.unscaledDeltaTime;
            if (humSource != null && humSource.isPlaying)
            {
                humSource.volume = Mathf.MoveTowards(humSource.volume, humTarget, dt * 0.7f);
                if (humTarget <= 0f && humSource.volume <= 0.001f) humSource.Stop();
            }
            if (dreadRoutine == null && whisperSource != null && whisperSource.isPlaying)
            {
                whisperSource.volume = Mathf.MoveTowards(whisperSource.volume, 0f, dt * 1.1f);
                if (whisperSource.volume <= 0.001f) whisperSource.Stop();
            }
        }

        /// <summary>
        /// 엘리베이터 안에서 뒤쪽 소리가 점점 가까워진다: 속삭임이 커지고 발소리가 빨라지며 커진다.
        /// seconds 동안 0에서 1까지 다가온다.
        /// </summary>
        public void StartDread(float seconds)
        {
            StopDread();
            dreadRoutine = StartCoroutine(DreadRoutine(seconds));
        }

        public void StopDread()
        {
            if (dreadRoutine != null) StopCoroutine(dreadRoutine);
            dreadRoutine = null;   // 속삭임은 UpdateRideAudioFades가 서서히 줄여 끈다
        }

        System.Collections.IEnumerator DreadRoutine(float seconds)
        {
            if (whisperSource == null)
            {
                whisper = Load("Whisper") ?? ProceduralSounds.Whisper();
                whisperSource = NewSource("Whisper", whisper, loop: true, volume: 0f);
            }
            whisperSource.Play();

            float t = 0f, nextStep = 0f;
            while (t < seconds)
            {
                float k = Mathf.Clamp01(t / seconds);
                whisperSource.volume = Mathf.Lerp(0.05f, 1f, k * k);
                whisperSource.pitch = Random.Range(0.95f, 1.05f);

                if (t >= nextStep)
                {
                    steps.pitch = Random.Range(0.75f, 0.95f);
                    steps.PlayOneShot(footsteps[Random.Range(0, footsteps.Length)], Mathf.Lerp(0.1f, 1f, k));
                    nextStep = t + Mathf.Lerp(0.9f, 0.4f, k);   // 다가올수록 빨라진다
                }
                t += Time.deltaTime;
                yield return null;
            }
        }

        public void PlayClick()
        {
            if (click != null) sfx.PlayOneShot(click, 0.7f);
        }

        AudioClip alarm;

        public void PlayAlarm()
        {
            if (alarm == null) alarm = Load("Alarm") ?? ProceduralSounds.Alarm();
            sfx.PlayOneShot(alarm, 0.9f);
            Track("Alarm", alarm, 0.9f);
        }

        public void PlayMetal()
        {
            if (metal == null) metal = Load("MetalClang") ?? ProceduralSounds.Metal();
            sfx.PlayOneShot(metal, 1f);
            Track("MetalClang", metal, 1f);
        }

        readonly AudioSource[] stepPool = new AudioSource[3];
        int stepIdx;

        void OnStep(bool crouching, bool sprinting)
        {
            float vol = crouching ? 0.15f : sprinting ? 0.9f : 0.5f;
            // 발소리 꼬리가 다음 걸음과 겹치는데 한 소스의 pitch를 바꾸면 재생 중인 앞 소리까지 음이 흔들린다:
            // 걸음마다 돌아가며 다른 소스를 쓴다
            stepIdx = (stepIdx + 1) % 3;
            if (stepPool[stepIdx] == null) stepPool[stepIdx] = NewSource("Steps" + stepIdx, null, loop: false, volume: 0.6f);
            var src = stepPool[stepIdx];
            src.pitch = Random.Range(0.92f, 1.08f);
            src.PlayOneShot(footsteps[Random.Range(0, footsteps.Length)], vol);
        }

        System.Collections.IEnumerator DelayedSting(float delay)
        {
            yield return new WaitForSeconds(delay);
            sfx.PlayOneShot(sting, 1f);
        }

        public void PlayScream()
        {
            ambient.Stop();
            if (floorBeds != null) foreach (var b in floorBeds) if (b != null) b.Stop();
            nextEvent = float.MaxValue;
            heart.volume = 0f;
            AudioListener.volume = 1f;
            sfx.PlayOneShot(sting, 1f);
            sfx.PlayOneShot(scream, 1f);
            // 낮은 피치의 비명을 겹쳐서 더 섬뜩하고 묵직하게
            sfxLow.pitch = 0.6f;
            sfxLow.PlayOneShot(scream, 1f);
            // 높은 피치의 비명도 겹쳐서 귀를 찌르는 소리로
            sfxHigh.pitch = 1.35f;
            sfxHigh.PlayOneShot(scream, 0.8f);
            // 충격음을 한 번 더 늦게 때려서 연달아 놀라게 한다
            StartCoroutine(DelayedSting(0.45f));
        }
    }
}
