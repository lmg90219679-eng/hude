using System.Collections.Generic;
using System.Linq;
using Escape.Core;
using UnityEditor;
using UnityEngine;

namespace Escape.EditorTools
{
    /// <summary>
    /// 방 내부 변화. 소품이 벽 가장자리에만 놓여 방 한가운데가 비어 보이던 것을 고친다.
    /// - 방 중앙 소품 무리: 테마에 맞는 큰 소품(침대, 탁자, 수술대, 선반 줄)을 가운데 쪽에 놓는다
    /// - 기둥: 넓은 방에 콘크리트 기둥
    /// - 낮은 칸막이 벽: 중간 크기 방에 벽에서 뻗어 나온 반 높이 벽
    /// - 천장 들보: 일부 방에 어두운 콘크리트 보
    /// 문에서 방 중심으로 이어지는 걷는 길(문 중심 → 방 중심, 양옆 1.3m)은 항상 비워 둔다.
    /// 모델은 기존 Varco 소품을 다른 배치로 쓴다 (새 모델이 필요 없다). NavMesh를 굽기 전에 부른다.
    /// </summary>
    public static partial class Week1SceneBuilder
    {
        const float SpineClearance = 1.3f;

        // 테마 이름에 들어 있는 낱말로 가운데 소품 목록을 고른다
        static string[] CenterModelsFor(RoomEnv env)
        {
            string t = env.theme ?? "";
            bool Has(params string[] k) => k.Any(t.Contains);
            if (Has("소아")) return new[] { "Crib", "ToyChest", "RockingChair" };
            if (Has("수술", "마취")) return new[] { "OperatingTable", "SurgicalLamp", "Gurney" };
            if (Has("영안", "안치", "부검", "병리")) return new[] { "AutopsyTable", "Coffin", "MorgueUnit", "Gurney" };
            if (Has("병실", "회복", "격리", "중환자", "VIP", "분만")) return new[] { "HospitalBed", "Gurney", "IVStand", "Wheelchair" };
            if (Has("급식", "식당", "취사", "회의", "면회", "휴게", "도서")) return new[] { "DiningTable", "BrokenChair", "FoodTrolley", "Sofa" };
            if (Has("예배")) return new[] { "WaitingBench", "WaitingBench", "WaitingBench" };
            if (Has("창고", "보일러", "기계", "배전", "폐기물", "환기", "장비", "공급", "약품", "혈액", "냉동", "세탁", "린넨", "정비", "수조"))
                return new[] { "MetalShelf", "WoodenCrate", "CardboardBoxes", "LaundryCart", "Gurney" };
            if (Has("접수", "대기", "매점", "상담", "원무", "수납", "경비", "원장", "기록", "의국"))
                return new[] { "WaitingBench", "OfficeDesk", "Sofa", "Armchair", "DiningTable" };
            if (Has("검사", "진료", "처치", "주사", "물리", "방사선", "MRI", "연구", "소독", "약국", "탈의", "샤워"))
                return new[] { "ExamTable", "Gurney", "MedicineCart", "LabBench", "Wheelchair" };
            return new[] { "Gurney", "WoodenCrate", "CardboardBoxes", "Wheelchair" };
        }

        static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = ab.sqrMagnitude < 1e-4f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        /// <summary>점 p(반지름 radius)가 문에서 방 중심으로 이어지는 길을 막지 않고, 문 가까이도 아닌가.</summary>
        static bool SpineClear(Vector2 p, float radius, Vector2 center, List<Vector2> doors)
        {
            foreach (var d in doors)
            {
                if (DistToSegment(p, d, center) < SpineClearance + radius) return false;
                if (Vector2.Distance(p, d) < 2.4f + radius * 0.5f) return false;
            }
            return Vector2.Distance(p, center) >= SpineClearance + radius;
        }

        static void BuildRoomFeatures(Transform parent)
        {
            var propRoot = GameObject.Find("Tower/HospitalProps")?.transform;
            if (propRoot == null) { Debug.LogWarning("[RoomFeatures] HospitalProps가 없어 건너뛴다."); return; }
            var root = new GameObject("RoomFeatures").transform;
            root.SetParent(parent);
            Physics.SyncTransforms();

            var concrete = wallShortMat != null ? wallShortMat : wallMat;

            // 숨는 곳 출구 자리 (층별). 새로 놓는 것이 출구를 막지 않게 피한다.
            var exits = new List<(int floor, Vector2 pos)>();
            void AddExit(Transform t)
            {
                var ex = t.Find("ExitPoint");
                if (ex != null) exits.Add((TowerLayout.FloorOf(ex.position.y), new Vector2(ex.position.x, ex.position.z)));
            }
            foreach (var hs in Object.FindObjectsByType<Escape.Interaction.HidingSpot>(FindObjectsInactive.Include, FindObjectsSortMode.None)) AddExit(hs.transform);
            int centers = 0, pillars = 0, partitions = 0, beams = 0, pilasters = 0, bulkheads = 0, platforms = 0;

            for (int f = 0; f < TowerLayout.Floors; f++)
            {
                float y = TowerLayout.FloorY(f);
                for (int room = 0; room < TowerLayout.RoomsPerFloor; room++)
                {
                    if (TowerLayout.IsVoidRoom(room) || TowerLayout.IsCorridorRoom(room) || HallHasStairsInRoom(f, room)) continue;
                    Rect r = TowerLayout.RoomRect(room);
                    float area = r.width * r.height;
                    if (area < 40f) continue;

                    var env = RoomThemes.Get(f, room);
                    var rng = new System.Random(f * 4099 + room * 211 + 91);
                    var center = r.center;
                    var doors = TowerLayout.Edges.Where(e => e.a == room || e.b == room).Select(e => new Vector2(e.x, e.z)).ToList();

                    // 후보 자리: 방 안쪽 0.5m 격자 중 벽에서 1.1m 이상 떨어진 곳을 무작위 순서로
                    var cand = new List<Vector2>();
                    for (float x = r.xMin + 1.1f; x <= r.xMax - 1.1f; x += 0.5f)
                        for (float z = r.yMin + 1.1f; z <= r.yMax - 1.1f; z += 0.5f) cand.Add(new Vector2(x, z));
                    cand = cand.OrderBy(_ => rng.Next()).ToList();

                    bool Free(Vector2 p, float half, float yaw)
                    {
                        if (!SpineClear(p, half, center, doors)) return false;
                        foreach (var ex in exits) if (ex.floor == f && Vector2.Distance(ex.pos, p) < half + 1.1f) return false;
                        return !Physics.CheckBox(new Vector3(p.x, y + 0.9f, p.y), new Vector3(half, 0.6f, half), Quaternion.Euler(0f, yaw, 0f));
                    }

                    // 직사각형 자리 검사: 길(걷는 곳)과 출구를 비우고, 다른 물체와 겹치지 않아야 한다
                    bool FreeRect(Vector2 p, float hx, float hz, float spineRadius, float height)
                    {
                        if (!SpineClear(p, spineRadius, center, doors)) return false;
                        foreach (var ex in exits) if (ex.floor == f && Vector2.Distance(ex.pos, p) < Mathf.Max(hx, hz) + 1.1f) return false;
                        return !Physics.CheckBox(new Vector3(p.x, y + height * 0.5f + 0.05f, p.y), new Vector3(hx, height * 0.5f, hz));
                    }

                    // 1) 중앙 소품 무리
                    var models = CenterModelsFor(env);
                    int want = area < 70f ? 1 : area < 120f ? 2 : 3;
                    float baseYaw = rng.Next(2) * 90f;   // 한 방 안의 소품은 같은 방향으로 늘어놓아 줄이 선 느낌을 준다
                    int got = 0;
                    foreach (var p in cand)
                    {
                        if (got >= want) break;
                        string m = ResolveModel(models[rng.Next(models.Length)]);
                        if (m == null || !PropSpecs.TryGetValue(m, out var spec)) continue;
                        float half = Mathf.Max(spec.maxSide, 0.7f) * 0.5f + 0.2f;
                        float yaw = baseYaw + (rng.Next(4) == 0 ? 90f : 0f) + (float)(rng.NextDouble() * 16.0 - 8.0);
                        if (!Free(p, half, yaw)) continue;

                        // 숨을 수 있는 소품은 나오는 자리(앞쪽 1.9m)가 방 안에 있고 비어 있어야 한다
                        if (LowHideProps.ContainsKey(m))
                        {
                            var ex = p + new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad)) * 1.9f;
                            if (ex.x < r.xMin + 0.8f || ex.x > r.xMax - 0.8f || ex.y < r.yMin + 0.8f || ex.y > r.yMax - 0.8f) continue;
                            if (Physics.CheckBox(new Vector3(ex.x, y + 0.9f, ex.y), new Vector3(0.5f, 0.6f, 0.5f))) continue;
                        }
                        if (PlacePropAt(propRoot, f, m, new Vector3(p.x, y, p.y), yaw, null))
                        {
                            got++; centers++; Physics.SyncTransforms();
                            AddExit(propRoot.GetChild(propRoot.childCount - 1));
                        }
                    }

                    // 2) 기둥: 넓은 방 (폭 9m 이상, 깊이 7m 이상)
                    if (r.width >= 9f && r.height >= 7f)
                    {
                        foreach (var q in new[] { new Vector2(-0.5f, -0.5f), new Vector2(0.5f, -0.5f), new Vector2(-0.5f, 0.5f), new Vector2(0.5f, 0.5f) }.OrderBy(_ => rng.Next()).Take(2 + rng.Next(3)))
                        {
                            var p = new Vector2(center.x + q.x * (r.width - 3f), center.y + q.y * (r.height - 3f));
                            if (!Free(p, 0.5f, 0f)) continue;
                            var pillar = Box("Pillar", root, new Vector3(p.x, y + 1.485f, p.y), new Vector3(0.6f, 2.97f, 0.6f), concrete);
                            MarkNotWalkable(pillar);
                            pillars++; Physics.SyncTransforms();
                        }
                    }

                    // 3) 낮은 칸막이 벽: 벽에서 뻗어 나온 반 높이 벽 (일부 방)
                    if (r.width >= 4.8f && rng.Next(100) < 45)
                    {
                        float lenMax = r.width * 0.5f - SpineClearance - 0.4f;   // 방 중심의 걷는 길을 막지 않는 길이
                        float len = Mathf.Min(2.2f + (float)rng.NextDouble() * 0.8f, lenMax);
                        bool west = rng.Next(2) == 0;
                        float zz = Mathf.Lerp(r.yMin + 1.8f, r.yMax - 1.8f, (float)rng.NextDouble());
                        float cx = west ? r.xMin + 0.15f + len * 0.5f : r.xMax - 0.15f - len * 0.5f;
                        var p = new Vector2(cx, zz);
                        // 벽 쪽 끝에서 안쪽 끝까지 모두 길을 막지 않아야 한다
                        var innerEnd = new Vector2(west ? cx + len * 0.5f : cx - len * 0.5f, zz);
                        bool ok = len >= 1.3f && SpineClear(innerEnd, 0.15f, center, doors) && FreeRect(p, len * 0.5f - 0.1f, 0.3f, 0.1f, 1.2f);
                        if (ok)
                        {
                            var wall = Box("Partition", root, new Vector3(cx, y + 0.65f, zz), new Vector3(len, 1.3f, 0.14f), concrete);
                            MarkNotWalkable(wall);
                            partitions++; Physics.SyncTransforms();
                        }
                    }

                    // 4) 천장 들보: 방의 약 30%. 천장 가까이의 어두운 보라서 충돌체는 없다
                    if (rng.Next(100) < 30)
                    {
                        bool alongZ = r.width >= r.height * 0.6f;   // 폭이 넓으면 보를 남북으로 건다
                        int n = Mathf.Max(2, Mathf.FloorToInt((alongZ ? r.width : r.height) / 3.2f));
                        for (int i = 1; i < n; i++)
                        {
                            float t = i / (float)n;
                            var beam = alongZ
                                ? Box("Beam", root, new Vector3(Mathf.Lerp(r.xMin, r.xMax, t), y + 2.77f, center.y), new Vector3(0.3f, 0.4f, r.height - 0.4f), concrete, false)
                                : Box("Beam", root, new Vector3(center.x, y + 2.77f, Mathf.Lerp(r.yMin, r.yMax, t)), new Vector3(r.width - 0.4f, 0.4f, 0.3f), concrete, false);
                            beams++;
                        }
                    }

                    // 5) 벽 기둥(벽에 붙은 얇은 기둥): 긴 벽을 따라 3m쯤마다. 벽이 밋밋하지 않게 리듬을 준다
                    if (rng.Next(100) < 55)
                    {
                        int made = 0;
                        for (int side = 0; side < 4 && made < 5; side++)
                        {
                            bool alongX = side < 2;   // 남/북쪽 벽은 x를 따라, 서/동쪽 벽은 z를 따라
                            float len = alongX ? r.width : r.height;
                            if (len < 5f) continue;
                            float off = 0.45f + (float)rng.NextDouble() * 0.8f;
                            for (float t = 1.6f + off; t < len - 1.4f && made < 5; t += 3.2f + (float)rng.NextDouble() * 0.9f)
                            {
                                Vector2 p = alongX ? new Vector2(r.xMin + t, side == 0 ? r.yMin + 0.34f : r.yMax - 0.34f)
                                                   : new Vector2(side == 2 ? r.xMin + 0.34f : r.xMax - 0.34f, r.yMin + t);
                                var size = alongX ? new Vector3(0.5f, 2.97f, 0.34f) : new Vector3(0.34f, 2.97f, 0.5f);
                                if (!FreeRect(p, size.x * 0.45f, size.z * 0.45f, 0.3f, 2.4f)) continue;
                                var pil = Box("WallPilaster", root, new Vector3(p.x, y + 1.485f, p.y), size, concrete);
                                MarkNotWalkable(pil);
                                pilasters++; made++; Physics.SyncTransforms();
                            }
                        }
                    }

                    // 6) 낮은 천장 구간: 방 한쪽 끝에 천장에서 내려온 두꺼운 덮개 (배관을 감싼 것처럼). 충돌체 없음
                    if (area >= 50f && rng.Next(100) < 35)
                    {
                        float w = 2.4f + (float)rng.NextDouble() * 0.9f;
                        bool west = rng.Next(2) == 0;
                        float cx = west ? r.xMin + 0.2f + w * 0.5f : r.xMax - 0.2f - w * 0.5f;
                        Box("CeilingBulkhead", root, new Vector3(cx, y + 2.97f - 0.3f, center.y), new Vector3(w, 0.6f, r.height - 0.4f), concrete, false);
                        bulkheads++;
                    }

                    // 7) 낮은 단상(0.22m): 넓은 방의 한쪽 구석. 위에는 아무것도 놓지 않아 걸어 올라가도 된다
                    if (area >= 70f && rng.Next(100) < 30)
                    {
                        foreach (var p in cand)
                        {
                            if (!FreeRect(p, 1.8f, 1.3f, 1.4f, 0.5f)) continue;
                            var stage = Box("Stage", root, new Vector3(p.x, y + 0.11f, p.y), new Vector3(3.4f, 0.22f, 2.4f), concrete);
                            platforms++; Physics.SyncTransforms();
                            break;
                        }
                    }
                }
            }
            Debug.Log($"[RoomFeatures] 중앙 소품 {centers}개, 기둥 {pillars}개, 칸막이 {partitions}개, 천장 들보 {beams}개, 벽 기둥 {pilasters}개, 낮은 천장 {bulkheads}개, 단상 {platforms}개");
        }
    }
}
