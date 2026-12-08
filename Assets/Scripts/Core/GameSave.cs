using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Escape.Enemy;
using Escape.Interaction;
using Escape.Items;
using Escape.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Escape.Core
{
    // ---------- 저장 파일에 들어가는 자료 ----------

    [Serializable] public class DoorSave { public string k; public bool open, unlocked, byChaser; }
    [Serializable] public class ContainerSave { public string k; public bool open; public int kind; public int type; public string text; }   // kind 0=빈 서랍, 1=아이템, 2=방 열쇠, 3=잡동사니
    [Serializable] public class SmokeSave { public float x, y, z, left; }
    [Serializable] public class SoundSave { public string name; public bool spatial; public float x, y, z, vol, maxDist, time; }

    [Serializable]
    public class ChaserSave
    {
        public string name; public bool active, hunt;
        public float x, y, z, yaw;
        public int state, waypoint;
        public float search, grace;
        public float lx, ly, lz;
    }

    [Serializable]
    public class SaveData
    {
        public int version = 1;
        public int layoutSig;        // 저장할 때 맵(문 위치 집합)의 서명. 다르면 맵이 바뀐 것이라 위치를 느슨하게 맞춘다
        public string savedAt;
        public int difficulty;
        public float elapsed;

        public float px, py, pz, yaw, pitch;
        public bool crouch;
        public float battery;
        public bool lightOn;

        public List<int> itemTypes = new List<int>();
        public List<int> itemCounts = new List<int>();
        public List<string> roomKeys = new List<string>();
        public string visited;

        public List<DoorSave> doors = new List<DoorSave>();
        public List<ContainerSave> containers = new List<ContainerSave>();
        public List<string> restoredPowerBoxes = new List<string>();
        public int powerRaised;

        public bool elevUnlocked;
        public int elevCabinFloor, elevState, elevDest;
        public float elevSeconds;

        public List<ChaserSave> chasers = new List<ChaserSave>();
        public List<SmokeSave> smokes = new List<SmokeSave>();
        public List<SoundSave> sounds = new List<SoundSave>();
    }

    /// <summary>
    /// 판을 파일로 저장하고 불러온다 (껐다 켜도 이어서 하기).
    /// 게임 중 Esc를 누를 때(그리고 창을 닫을 때) 저장한다. 위치, 소지품, 서랍 속 물건, 문, 차단기, 엘리베이터, 추적자, 지도, 시간을 담는다.
    /// 판이 끝나면(클리어, 잡힘) 저장 파일을 지운다.
    /// 문과 서랍은 씬 안의 위치로 구분한다 (씬은 항상 같게 만들어진다).
    /// </summary>
    public static class GameSave
    {
        const int Version = 1;
        static string PathFile => Path.Combine(Application.persistentDataPath, "escape_save.json");

        static SaveData pending;

        public static bool Exists => File.Exists(PathFile);
        public static bool HasPending => pending != null;
        public static SaveData TakePending() { var p = pending; pending = null; return p; }

        static string Key(Vector3 p) => string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:F1},{1:F1},{2:F1}", p.x, p.y, p.z);

        static bool TryParseKey(string k, out Vector3 p)
        {
            p = default;
            var a = k.Split(',');
            if (a.Length != 3) return false;
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            if (!float.TryParse(a[0], System.Globalization.NumberStyles.Float, ci, out p.x)) return false;
            if (!float.TryParse(a[1], System.Globalization.NumberStyles.Float, ci, out p.y)) return false;
            return float.TryParse(a[2], System.Globalization.NumberStyles.Float, ci, out p.z);
        }

        /// <summary>맵 서명: 문 위치들의 합 (순서와 무관). 방 구성이 바뀌면 달라진다.</summary>
        static int LayoutSignature()
        {
            unchecked
            {
                int sum = 0;
                foreach (var door in Door.All)
                {
                    if (door == null) continue;
                    int h = 17;
                    foreach (char ch in Key(door.transform.position)) h = h * 31 + ch;
                    sum += h;
                }
                return sum;
            }
        }

        /// <summary>저장한 위치 키와 정확히 같은 것을 우선, 없으면 반경 안에서 가장 가까운 아직 안 쓴 저장 항목을 찾는다.</summary>
        static T Match<T>(Dictionary<string, T> byKey, List<KeyValuePair<Vector3, string>> pos, HashSet<string> used, Vector3 p, float radius) where T : class
        {
            string key = Key(p);
            if (byKey.TryGetValue(key, out var exact) && used.Add(key)) return exact;
            string best = null;
            float bestD = radius * radius;
            foreach (var kv in pos)
            {
                if (used.Contains(kv.Value)) continue;
                if (Mathf.Abs(kv.Key.y - p.y) > 1.5f) continue;
                float d = (kv.Key - p).sqrMagnitude;
                if (d < bestD) { bestD = d; best = kv.Value; }
            }
            if (best == null) return null;
            used.Add(best);
            return byKey[best];
        }

        static List<KeyValuePair<Vector3, string>> PositionsOf<T>(Dictionary<string, T> byKey)
        {
            var list = new List<KeyValuePair<Vector3, string>>();
            foreach (var k in byKey.Keys) if (TryParseKey(k, out var p)) list.Add(new KeyValuePair<Vector3, string>(p, k));
            return list;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded += (scene, mode) =>
            {
                if (pending != null && scene.name == MenuScene.GameSceneName && mode == LoadSceneMode.Single)
                    new GameObject("SaveRestorer").AddComponent<SaveRestorer>();
            };
        }

        public static void Delete()
        {
            try { if (File.Exists(PathFile)) File.Delete(PathFile); }
            catch (Exception e) { Debug.LogWarning("[GameSave] 저장 파일을 지우지 못했다: " + e.Message); }
        }

        public static SaveData Read()
        {
            try
            {
                if (!File.Exists(PathFile)) return null;
                var d = JsonUtility.FromJson<SaveData>(File.ReadAllText(PathFile));
                return d != null && d.version == Version ? d : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[GameSave] 저장 파일을 읽지 못했다: " + e.Message);
                return null;
            }
        }

        /// <summary>메뉴에 보여 줄 한 줄 설명. 저장이 없거나 망가졌으면 null.</summary>
        public static string Summary()
        {
            var d = Read();
            if (d == null) return null;
            int floor = TowerLayout.FloorOf(d.py);
            int sec = Mathf.RoundToInt(d.elapsed);
            return $"{TowerLayout.Label(floor)}  ·  {sec / 60:00}:{sec % 60:00} 경과  ·  {d.savedAt}";
        }

        /// <summary>저장 파일로 새로 불러오기를 시작한다. 씬을 다시 불러오고 준비가 끝나면 상태를 맞춘다.</summary>
        public static bool BeginLoad()
        {
            var d = Read();
            if (d == null) return false;
            pending = d;
            GameSettings.Difficulty = (Difficulty)Mathf.Clamp(d.difficulty, 0, 2);
            GameSession.Discard();
            SceneManager.LoadScene(MenuScene.GameSceneName);
            return true;
        }

        // ---------- 저장 ----------

        public static bool Save()
        {
            var inv = UnityEngine.Object.FindFirstObjectByType<Inventory>();
            var pc = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
            var flow = GameFlow.Instance;
            if (inv == null || pc == null || flow == null || flow.State != GameState.Playing) return false;

            var d = new SaveData
            {
                savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                layoutSig = LayoutSignature(),
                difficulty = (int)GameSettings.Difficulty,
                elapsed = flow.Elapsed,
            };

            // 플레이어
            pc.GetState(out var pos, out d.yaw, out d.pitch, out d.crouch);
            var ec = ElevatorController.Instance;
            if (ec != null && ec.InTrip)
            {
                // 엘리베이터 이동 중이면 도착한 것으로 저장한다 (층 높이만 맞춘다)
                ec.GetState(out _, out int arrived, out _, out _, out _);
                pos.y = TowerLayout.FloorY(arrived) + (pos.y - ec.CabinY);
            }
            d.px = pos.x; d.py = pos.y; d.pz = pos.z;

            var fl = pc.GetComponentInChildren<Flashlight>();
            if (fl != null) { d.battery = fl.Battery; d.lightOn = fl.IsOn; }

            inv.Export(d.itemTypes, d.itemCounts, d.roomKeys);
            if (MapTracker.Instance != null) d.visited = MapTracker.Instance.Export();

            foreach (var door in Door.All)
                if (door != null) d.doors.Add(new DoorSave { k = Key(door.transform.position), open = door.IsOpen, unlocked = door.IsUnlocked, byChaser = door.OpenedByChaser });

            foreach (var c in UnityEngine.Object.FindObjectsByType<Container>(FindObjectsSortMode.None))
            {
                var s = new ContainerSave { k = Key(c.transform.position), open = c.IsOpen };
                var drop = c.Content;
                if (drop != null)
                {
                    if (drop.IsJunk) { s.kind = 3; s.text = drop.JunkName; }
                    else if (drop.Type.HasValue) { s.kind = 1; s.type = (int)drop.Type.Value; }
                    else { s.kind = 2; s.text = drop.KeyId; }
                }
                d.containers.Add(s);
            }

            if (PowerGrid.Instance != null) d.powerRaised = PowerGrid.Instance.Raised;
            foreach (var box in UnityEngine.Object.FindObjectsByType<PowerBox>(FindObjectsSortMode.None))
                if (box.Restored) d.restoredPowerBoxes.Add(Key(box.transform.position));

            if (ec != null)
            {
                ec.GetState(out d.elevUnlocked, out d.elevCabinFloor, out d.elevState, out d.elevDest, out d.elevSeconds);
            }

            foreach (var c in UnityEngine.Object.FindObjectsByType<ChaserAI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var p = c.transform.position;
                d.chasers.Add(new ChaserSave
                {
                    name = c.name, active = c.gameObject.activeSelf, hunt = c.HuntMode,
                    x = p.x, y = p.y, z = p.z, yaw = c.transform.eulerAngles.y,
                    state = (int)c.Current, waypoint = c.WaypointIndex, search = c.SearchTimeLeft, grace = c.GraceLeft,
                    lx = c.LastKnownPosition.x, ly = c.LastKnownPosition.y, lz = c.LastKnownPosition.z,
                });
            }

            var thrower = UnityEngine.Object.FindFirstObjectByType<Interactor>();
            if (thrower != null) thrower.ExportSmokes(d.smokes);
            if (Escape.Audio.GameAudio.Instance != null) Escape.Audio.GameAudio.Instance.ExportSounds(d.sounds);

            try
            {
                Directory.CreateDirectory(Application.persistentDataPath);
                string tmp = PathFile + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(d));
                if (File.Exists(PathFile)) File.Delete(PathFile);
                File.Move(tmp, PathFile);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[GameSave] 저장하지 못했다: " + e.Message);
                return false;
            }
        }

        // ---------- 불러오기 ----------

        /// <summary>새로 불러온 씬 위에 저장한 상태를 덮어 쓴다. 씬의 Start가 모두 끝난 뒤에 불러야 한다.</summary>
        public static void Apply(SaveData d)
        {
            var inv = UnityEngine.Object.FindFirstObjectByType<Inventory>();
            var pc = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
            if (inv == null || pc == null) { Debug.LogWarning("[GameSave] 플레이어를 찾지 못해 불러오지 못했다."); return; }

            inv.Import(d.itemTypes, d.itemCounts, d.roomKeys);
            var fl = pc.GetComponentInChildren<Flashlight>();
            if (fl != null) fl.SetState(d.battery, d.lightOn);

            // 맵이 바뀌어 서랍·문 위치가 조금 달라졌어도 가까운 것끼리 이어 붙인다 (정확히 같은 위치가 우선).
            bool sameMap = d.layoutSig == LayoutSignature();
            var byKey = new Dictionary<string, ContainerSave>();
            foreach (var s in d.containers) byKey[s.k] = s;
            var cPos = PositionsOf(byKey);
            var cUsed = new HashSet<string>();
            int cTotal = 0, cMatched = 0;
            foreach (var c in UnityEngine.Object.FindObjectsByType<Container>(FindObjectsSortMode.None))
            {
                cTotal++;
                var s = Match(byKey, cPos, cUsed, c.transform.position, 1.5f);
                if (s == null) continue;
                cMatched++;
                ItemDrop drop = null;
                if (s.kind == 1) drop = ItemDrop.Item((ItemType)s.type);
                else if (s.kind == 2) drop = ItemDrop.RoomKey(s.text);
                else if (s.kind == 3) drop = ItemDrop.Junk(s.text);
                c.RestoreState(drop, s.open);
            }

            var doorByKey = new Dictionary<string, DoorSave>();
            foreach (var s in d.doors) doorByKey[s.k] = s;
            var dPos = PositionsOf(doorByKey);
            var dUsed = new HashSet<string>();
            int dTotal = 0, dMatched = 0;
            foreach (var door in Door.All)
            {
                if (door == null) continue;
                dTotal++;
                var s = Match(doorByKey, dPos, dUsed, door.transform.position, 0.6f);
                if (s == null) continue;
                dMatched++;
                door.RestoreState(s.open, s.unlocked, s.byChaser);
            }
            Debug.Log($"[GameSave] 불러옴: 맵 {(sameMap ? "같음" : "바뀜")}, 서랍 {cMatched}/{cTotal}, 문 {dMatched}/{dTotal}");

            if (PowerGrid.Instance != null) PowerGrid.Instance.RestoreRaised(d.powerRaised);
            foreach (var lever in UnityEngine.Object.FindObjectsByType<BreakerLever>(FindObjectsSortMode.None))
                lever.RestoreRaised(lever.index < d.powerRaised);
            var boxes = new HashSet<string>(d.restoredPowerBoxes);
            foreach (var box in UnityEngine.Object.FindObjectsByType<PowerBox>(FindObjectsSortMode.None))
                box.RestoreState(boxes.Contains(Key(box.transform.position)));
            if (d.powerRaised >= PowerGrid.LeverCount && ChaserDirector.Instance != null) ChaserDirector.Instance.EnterHuntMode();

            if (MapTracker.Instance != null) MapTracker.Instance.Import(d.visited);
            if (ElevatorController.Instance != null)
                ElevatorController.Instance.SetState(d.elevUnlocked, d.elevCabinFloor, d.elevState, d.elevDest, d.elevSeconds);

            // 맵이 바뀌어 저장한 자리가 벽이나 소품 속이면 가장 가까운 걸을 수 있는 자리로 옮긴다
            var spawn = new Vector3(d.px, d.py, d.pz);
            if (!sameMap && UnityEngine.AI.NavMesh.SamplePosition(spawn, out var navHit, 3f, UnityEngine.AI.NavMesh.AllAreas))
                spawn = new Vector3(navHit.position.x, d.py, navHit.position.z);
            pc.SetState(spawn, d.yaw, d.pitch, d.crouch);

            var saved = new Dictionary<string, ChaserSave>();
            foreach (var s in d.chasers) saved[s.name] = s;
            foreach (var c in UnityEngine.Object.FindObjectsByType<ChaserAI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!saved.TryGetValue(c.name, out var s)) continue;
                c.RestoreState(new Vector3(s.x, s.y, s.z), s.yaw, (ChaserAI.State)s.state, s.waypoint, s.search,
                               new Vector3(s.lx, s.ly, s.lz), s.grace, s.hunt, s.active);
            }

            var thrower = UnityEngine.Object.FindFirstObjectByType<Interactor>();
            if (thrower != null) foreach (var s in d.smokes) thrower.RestoreSmoke(new Vector3(s.x, s.y, s.z), s.left);
            if (Escape.Audio.GameAudio.Instance != null) foreach (var s in d.sounds) Escape.Audio.GameAudio.Instance.RestoreSound(s);

            if (GameFlow.Instance != null) GameFlow.Instance.RestoreElapsed(d.elapsed);
            inv.Say(sameMap ? "저장한 판을 불러왔다" : "저장한 판을 불러왔다 (맵이 바뀌어 일부 위치가 어긋날 수 있다)");
        }
    }

    /// <summary>씬이 새로 열린 직후 한 번 떠서, 모든 Start가 끝난 뒤 저장한 상태를 덮어 쓰고 사라진다.</summary>
    public class SaveRestorer : MonoBehaviour
    {
        IEnumerator Start()
        {
            yield return null;
            yield return null;
            var d = GameSave.TakePending();
            if (d != null) GameSave.Apply(d);
            Destroy(gameObject);
        }
    }

    /// <summary>씬 이름 상수 (UI 어셈블리를 거치지 않고 Core에서 쓴다).</summary>
    public static class MenuScene
    {
        public const string GameSceneName = "Tower";
    }
}
