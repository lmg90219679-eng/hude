using System.Collections.Generic;
using System.Linq;
using Escape.Core;
using Escape.Interaction;
using UnityEngine;

namespace Escape.Items
{
    /// <summary>
    /// 판이 시작될 때 컨테이너(서랍 등)에 아이템과 방 열쇠를 무작위로 채운다.
    /// 풀 수 있게 보장한다: 잠긴 문의 방 열쇠는 "그 문을 열기 전에 갈 수 있는 방"의 컨테이너에만 넣는다.
    /// (복도는 모두 열려 있고, 일반 문은 열쇠 없이 지나므로, 도달 가능한 방을 문 연결로 계산한다.)
    /// 층마다 탈출 열쇠 조각 1개는 층에 들어오는 자리에서 걸어서 가장 먼 서랍들 중 하나에 숨긴다.
    /// </summary>
    public class TowerSpawner : MonoBehaviour
    {
        [SerializeField] int batteriesPerFloor = 2;
        [SerializeField, Range(0f, 1f)] float chainBias = 0.6f;   // 방 열쇠를 "직전에 열린 구역 안"에 놓을 확률. 높을수록 열쇠를 차례로 따라가야 해서 한 층이 오래 걸린다
        [SerializeField, Range(0.5f, 1f)] float pieceFarFraction = 0.96f;   // 조각은 들어오는 자리에서 걸어서 가장 먼 거리의 이 비율 이상인 서랍에 놓인다
        [SerializeField] int[] spareFlashlightFloors = { 0, 2, 4 };

        void Start()
        {
            batteriesPerFloor = GameSettings.BatteriesPerFloor;
            var containers = FindObjectsByType<Container>(FindObjectsSortMode.None);
            var allDoors = FindObjectsByType<Door>(FindObjectsSortMode.None).Where(d => !d.secret && d.roomA != d.roomB).ToArray();

            // 전선은 전원함이 있는 1층 근처에 도움이 되도록 지하1~2층 중 한 곳에 하나만 둔다
            int wireFloor = Random.Range(1, 4);

            for (int f = 0; f < TowerLayout.Floors; f++)
                FillFloor(f, containers.Where(c => c.floor == f).ToList(),
                          allDoors.Where(d => d.floor == f).ToList(), f == wireFloor);
        }

        /// <summary>열려 있는 문(잠기지 않은 문, 또는 이미 열쇠를 둔 문)만 지나서 갈 수 있는 방들.</summary>
        static HashSet<int> Reachable(List<Door> doors, HashSet<Door> passable)
        {
            var reach = new HashSet<int>();
            for (int r = 0; r < TowerLayout.RoomsPerFloor; r++) if (TowerLayout.IsCorridorRoom(r)) reach.Add(r);   // 복도는 모두 이어져 있다
            bool grew = true;
            while (grew)
            {
                grew = false;
                foreach (var d in doors)
                {
                    bool open = string.IsNullOrEmpty(d.lockKeyId) || passable.Contains(d);
                    if (!open) continue;
                    bool a = reach.Contains(d.roomA), b = reach.Contains(d.roomB);
                    if (a == b) continue;
                    reach.Add(a ? d.roomB : d.roomA);
                    grew = true;
                }
            }
            return reach;
        }

        /// <summary>
        /// 들어오는 자리들에서 각 서랍까지 걸어가는 거리(m). 문과 문 사이를 직선으로 잇는 그래프에서 구한다
        /// (잠긴 문도 지나갈 수 있는 것으로 센다: 열쇠를 찾는 시간은 따로 든다).
        /// </summary>
        static Dictionary<Container, float> WalkDistances(List<Door> doors, List<Container> containers, List<Vector3> entries)
        {
            var result = new Dictionary<Container, float>();
            if (doors.Count == 0 || entries.Count == 0) return result;

            var dist = new float[doors.Count];
            for (int i = 0; i < dist.Length; i++) dist[i] = float.MaxValue;

            Vector2 XZ(Vector3 v) => new Vector2(v.x, v.z);
            int RoomAt(Vector3 p)
            {
                for (int r = 0; r < TowerLayout.RoomsPerFloor; r++)
                    if (TowerLayout.RoomRect(r).Contains(XZ(p))) return r;
                return -1;
            }
            bool InRoom(Door d, int room) => d.roomA == room || d.roomB == room;

            var entryRooms = new List<(Vector3 pos, int room)>();
            foreach (var e in entries) entryRooms.Add((e, RoomAt(e)));
            for (int i = 0; i < doors.Count; i++)
                foreach (var (pos, room) in entryRooms)
                    if (room >= 0 && InRoom(doors[i], room))
                        dist[i] = Mathf.Min(dist[i], Vector2.Distance(XZ(pos), XZ(doors[i].transform.position)));

            // 다익스트라: 같은 방에 닿는 두 문은 직선으로 이어진다
            var done = new bool[doors.Count];
            for (int step = 0; step < doors.Count; step++)
            {
                int u = -1; float best = float.MaxValue;
                for (int i = 0; i < doors.Count; i++) if (!done[i] && dist[i] < best) { best = dist[i]; u = i; }
                if (u < 0) break;
                done[u] = true;
                for (int v = 0; v < doors.Count; v++)
                {
                    if (done[v]) continue;
                    bool share = InRoom(doors[v], doors[u].roomA) || InRoom(doors[v], doors[u].roomB);
                    if (!share) continue;
                    float nd = dist[u] + Vector2.Distance(XZ(doors[u].transform.position), XZ(doors[v].transform.position));
                    if (nd < dist[v]) dist[v] = nd;
                }
            }

            foreach (var c in containers)
            {
                float best = float.MaxValue;
                var cp = XZ(c.transform.position);
                foreach (var (pos, room) in entryRooms)               // 들어오는 자리와 같은 방이면 바로 걸어간다
                    if (room == c.room) best = Mathf.Min(best, Vector2.Distance(XZ(pos), cp));
                for (int i = 0; i < doors.Count; i++)
                    if (dist[i] < float.MaxValue && InRoom(doors[i], c.room))
                        best = Mathf.Min(best, dist[i] + Vector2.Distance(XZ(doors[i].transform.position), cp));
                if (best < float.MaxValue) result[c] = best;
            }
            return result;
        }

        void FillFloor(int floor, List<Container> all, List<Door> doors, bool placeWire)
        {
            foreach (var c in all) c.Fill(null);
            var free = new List<Container>(all);

            // 직원 출입카드: 간호사실의 금속 서랍에 고정 (열면 큰 소음이 난다)
            var metal = free.FirstOrDefault(c => c.metalDrawer);
            if (metal != null) Place(metal, ItemDrop.Item(ItemType.SecurityCard), free);

            var locked = doors.Where(d => !string.IsNullOrEmpty(d.lockKeyId)).OrderBy(d => d.treeOrder).ToList();

            // 탈출 열쇠 조각: 층에 들어오는 자리(계단, 1층은 시작 방도)에서 "걸어서" 가장 먼 서랍들 중 하나에 먼저 예약한다.
            // - 잠긴 문 뒤 방으로 고르면, 복도가 고리를 이뤄 돌아갈 수 있어서 조각이 아무 서랍에나 놓였다.
            // - 직선거리로 고르면 층마다 한 층을 훑는 시간이 들쭉날쭉했다 (벽 때문에 걸어서는 훨씬 멀기도 하다).
            var entries = StairPortal.All.Where(sp => sp.floor == floor).Select(sp => sp.transform.position).ToList();
            if (floor == TowerLayout.GroundFloor) entries.Add(TowerLayout.RoomCenter(floor, TowerLayout.StartRoom));
            var walk = WalkDistances(doors, all, entries);
            Container pieceSpot = null;
            if (walk.Count > 0)
            {
                float maxWalk = walk.Values.Max();
                pieceSpot = PickRandom(free, c => walk.TryGetValue(c, out float d) && d >= maxWalk * pieceFarFraction);
            }
            Place(pieceSpot ?? PickRandom(free, c => true), ItemDrop.Item(ItemInfo.PieceForFloor(floor)), free);

            // 방 열쇠: 열리는 순서대로, 그 시점에 갈 수 있는 방의 컨테이너에만
            var opened = new HashSet<Door>();
            HashSet<int> prevReach = null;
            foreach (var door in locked)
            {
                var reach = Reachable(doors, opened);
                Container spot = null;
                if (prevReach != null && Random.value < chainBias)
                {
                    var fresh = new HashSet<int>(reach);
                    fresh.ExceptWith(prevReach);   // 직전 문을 열어서 새로 갈 수 있게 된 방
                    if (fresh.Count > 0) spot = PickRandom(free, c => fresh.Contains(c.room));
                }
                if (spot == null) spot = PickRandom(free, c => reach.Contains(c.room));
                prevReach = reach;
                if (spot == null)
                {
                    Debug.LogWarning($"[TowerSpawner] {TowerLayout.Label(floor)} 열쇠 {door.lockKeyId}를 둘 자리가 없다.");
                }
                else Place(spot, ItemDrop.RoomKey(door.lockKeyId), free);
                opened.Add(door);
            }

            // 나머지 아이템은 아무 컨테이너에나
            var extras = new List<ItemType> { ItemType.Cloth, ItemType.Lighter, ItemType.Crowbar };
            for (int i = 0; i < batteriesPerFloor; i++) extras.Add(ItemType.Battery);
            if (placeWire) extras.Add(ItemType.Wire);
            if (System.Array.IndexOf(spareFlashlightFloors, floor) >= 0) extras.Add(ItemType.SpareFlashlight);

            foreach (var t in extras)
            {
                var spot = PickRandom(free, c => true);
                if (spot == null) break;
                Place(spot, ItemDrop.Item(t), free);
            }

            // 남은 서랍에는 잡동사니를 채운다 (약병, 주사기 등, 줍기만 하고 조합에는 쓰이지 않는다). 열었을 때 대부분 무언가 들어 있고, 일부만 비어 있다.
            foreach (var c in free.ToList())
            {
                if (Random.value < 0.08f) continue;
                Place(c, ItemDrop.Item(ItemInfo.JunkTypes[Random.Range(0, ItemInfo.JunkTypes.Length)]), free);
            }
        }

        static void Place(Container c, ItemDrop drop, List<Container> free)
        {
            if (c == null) return;
            c.Fill(drop);
            free.Remove(c);
        }

        static Container PickRandom(List<Container> list, System.Func<Container, bool> filter)
        {
            var candidates = list.Where(filter).ToList();
            return candidates.Count == 0 ? null : candidates[Random.Range(0, candidates.Count)];
        }
    }
}
