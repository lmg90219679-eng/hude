using System.Collections.Generic;
using System.Linq;
using Escape.Core;
using Escape.Interaction;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace Escape.EditorTools
{
    /// <summary>
    /// 폐병원 방 구성. 방마다 다른 소품(Varco 모델)을 네 모서리 자리(NW, NE, SW, SE)에 놓는다.
    /// 소품은 방 한가운데 십자 통로(문에서 문으로 이어지는 길)를 비워 두고, 서랍장과 계단, 로커 자리를 피해서 놓는다.
    /// 방 이름은 RoomNames에 있다.
    /// </summary>
    public static partial class Week1SceneBuilder
    {
        // 자리: 방 중심 기준 (x, z)와, 소품이 바라볼 방향(방 안쪽)의 yaw
        struct AnchorSpot { public Vector2 pos; public float faceYaw; }

        /// <summary>
        /// 소품 자리 이름(NW, NE, SW, SE)을 방 크기에 맞는 좌표로 바꾼다. 좌표는 방 중심 기준 (x, z).
        /// - 일반 방: 서/동쪽 벽 가까이, 방 중심선 위아래. 소품은 방 안쪽을 본다.
        /// - 복도·계단 홀(깊이 4m 이하): 긴 벽을 따라 놓고 반대쪽 벽을 본다.
        /// </summary>
        static AnchorSpot ResolveAnchor(string name, int room)
        {
            Rect r = TowerLayout.RoomRect(room);
            float hx = r.width * 0.5f, hz = r.height * 0.5f;

            // 좁은 방(폭 7.5m 미만): 양쪽 긴 벽을 따라 세 자리씩 (W0..W2 서쪽 벽, E0..E2 동쪽 벽). 소품은 방 안쪽을 본다.
            if (char.IsDigit(name[1]))
            {
                bool west = name[0] == 'W';
                int idx = name[1] - '0';
                float z = new[] { -hz + 1.8f, 0f, hz - 1.8f }[Mathf.Clamp(idx, 0, 2)];
                return new AnchorSpot { pos = new Vector2((west ? -1f : 1f) * (hx - 1.0f), z), faceYaw = west ? 90f : 270f };
            }

            bool north = name[0] == 'N', east = name[1] == 'E';
            float sx = east ? 1f : -1f, sz = north ? 1f : -1f;
            if (name[1] == 'M')   // 북쪽/남쪽 벽 가운데: 벽에 붙어 방 안쪽을 본다
                return new AnchorSpot { pos = new Vector2(0f, sz * (hz - 1.9f)), faceYaw = north ? 180f : 0f };

            if (hz < 3f)
                return new AnchorSpot { pos = new Vector2(sx * hx * 0.5f, sz * (hz - 0.75f)), faceYaw = north ? 180f : 0f };

            float x = sx * (hx - (north ? 1.6f : 2.1f));
            float zz = sz * (hz - (hz >= 4.5f ? 2.5f : 2.2f));
            return new AnchorSpot { pos = new Vector2(x, zz), faceYaw = east ? 270f : 90f };
        }

        /// <summary>계단 홀에는 소품을 놓지 않는다.</summary>
        static bool AnchorUsable(int floor, int room, string anchorName)
        {
            if ((room == TowerLayout.WestStairRoom || room == TowerLayout.EastStairRoom) && HallHasStairs(floor, room)) return false;   // 계단통이 차지한다
            return true;
        }

        struct PropSpec
        {
            public float height;       // 목표 높이 (m)
            public float maxSide;      // 가로/깊이 중 긴 쪽의 상한 (m)
            public float frontYaw;     // 모델의 앞면을 +Z로 돌리는 각도 (모델마다 다르다)
            public PropSpec(float h, float side, float front = 0f) { height = h; maxSide = side; frontYaw = front; }
        }

        static readonly Dictionary<string, PropSpec> PropSpecs = new Dictionary<string, PropSpec>
        {
            { "HospitalBed",   new PropSpec(0.85f, 1.9f) },
            { "NurseCounter",  new PropSpec(1.1f,  2.0f) },
            { "WaitingBench",  new PropSpec(0.9f,  1.7f) },
            { "Wheelchair",    new PropSpec(0.95f, 0.8f) },
            { "IVStand",       new PropSpec(1.8f,  0.8f) },
            { "MedicineCart",  new PropSpec(0.9f,  0.8f) },
            { "ExamTable",     new PropSpec(0.85f, 1.9f) },
            { "FoldingScreen", new PropSpec(1.6f,  1.5f) },
            { "MetalShelf",    new PropSpec(2.0f,  1.2f) },
            { "OperatingTable", new PropSpec(0.95f, 2.0f) },
            { "SurgicalLamp",  new PropSpec(2.0f,  0.9f) },
            { "Gurney",        new PropSpec(0.95f, 1.9f) },
            { "OfficeDesk",    new PropSpec(0.85f, 1.6f) },
            { "FilingCabinet", new PropSpec(1.5f,  0.7f) },
            { "XRayMachine",   new PropSpec(2.0f,  1.5f) },
            { "WashingMachine", new PropSpec(1.0f, 0.85f) },
            { "KitchenCounter", new PropSpec(0.95f, 1.8f) },
            { "DiningTable",   new PropSpec(0.85f, 1.9f) },
            { "Bookshelf",     new PropSpec(2.0f,  1.2f) },
            { "MorgueUnit",    new PropSpec(1.7f,  1.5f) },
            { "Boiler",        new PropSpec(1.9f,  1.3f) },
            { "Crib",          new PropSpec(1.0f,  1.2f) },
            { "OxygenTank",    new PropSpec(1.4f,  0.5f) },
            { "Sink",          new PropSpec(1.0f,  0.8f) },
            { "SteelLocker",   new PropSpec(1.9f,  0.9f) },
            { "Toilet",        new PropSpec(0.8f,  0.8f) },
            { "Bathtub",       new PropSpec(0.8f,  1.8f) },
            { "Refrigerator",  new PropSpec(1.9f,  0.9f, -90f) },
            { "VendingMachine", new PropSpec(1.85f, 1.0f) },
            { "Altar",         new PropSpec(1.3f,  1.8f, 90f) },
            { "CardboardBoxes", new PropSpec(1.0f, 0.9f) },
            { "MopBucket",     new PropSpec(1.2f,  0.7f) },
            { "BrokenChair",   new PropSpec(0.9f,  0.8f) },
            { "WoodenCrate",   new PropSpec(0.75f, 0.85f) },
            { "MedicalWasteBin", new PropSpec(0.95f, 0.65f) },
            { "CrashCart",     new PropSpec(1.0f,  0.8f) },
            { "Incubator",     new PropSpec(1.1f,  1.0f) },
            { "LabBench",      new PropSpec(1.0f,  1.8f) },
            { "AutopsyTable",  new PropSpec(0.95f, 2.0f) },
            { "Coffin",        new PropSpec(0.95f, 2.0f) },
            { "Skeleton",      new PropSpec(1.8f,  0.8f) },
            { "Crutches",      new PropSpec(1.3f,  0.7f) },
            { "FireExtinguisher", new PropSpec(1.2f, 0.5f) },
            { "WaterCooler",   new PropSpec(1.2f,  0.5f) },
            { "TVCart",        new PropSpec(1.6f,  0.8f) },
            { "RockingChair",  new PropSpec(1.0f,  0.8f) },
            { "ToyChest",      new PropSpec(0.7f,  0.8f) },
            { "Piano",         new PropSpec(1.4f,  1.6f, -90f) },
            { "Generator",     new PropSpec(1.4f,  1.8f) },
            { "PipeManifold",  new PropSpec(2.2f,  1.0f) },
            { "LaundryCart",   new PropSpec(1.0f,  1.0f) },
            { "FoodTrolley",   new PropSpec(1.3f,  0.9f) },
            { "Safe",          new PropSpec(1.1f,  0.8f, 90f) },
            { "Armchair",      new PropSpec(0.9f,  0.9f) },
            { "Sofa",          new PropSpec(0.9f,  1.9f) },
            { "KitchenStove",  new PropSpec(0.95f, 1.3f) },
            { "CrackedMirror", new PropSpec(1.9f,  0.9f) },
            { "Statue",        new PropSpec(1.8f,  0.8f) },
            { "Confessional",  new PropSpec(2.3f,  1.4f) },
        };

        static readonly string[] WideAnchors = { "NW", "NE", "SW", "SE", "NM", "SM" };
        static readonly string[] NarrowAnchors = { "W0", "W1", "W2", "E0", "E1", "E2" };

        /// <summary>방 하나의 소품 목록 ("모델:자리"). 방의 환경(RoomThemes)이 정한 소품 중에서 무작위로 놓는다. 복도는 따로(CorridorPropSpots) 놓는다.</summary>
        static List<string> PropsFor(int floor, int room)
        {
            var list = new List<string>();
            if (TowerLayout.IsCorridorRoom(room)) return list;
            var env = RoomThemes.Get(floor, room);
            if (env.props == null || env.props.Length == 0) return list;

            var rng = new System.Random(floor * 977 + room * 31 + 5);
            Rect rr = TowerLayout.RoomRect(room);
            bool narrow = rr.width < 7.5f;
            var names = new List<string>(narrow ? NarrowAnchors : WideAnchors);
            if (!narrow && rr.width * rr.height < 80f) { names.Remove("NM"); names.Remove("SM"); }

            // 문 앞은 피한다
            var doorPts = doorRequests.Where(d => d.floor == floor).Select(d => new Vector2(d.center.x, d.center.z))
                .Concat(Edges.Select(e => new Vector2(e.x, e.z))).ToList();
            names = names.Where(n =>
            {
                var a = ResolveAnchor(n, room);
                var wp = new Vector2(rr.center.x + a.pos.x, rr.center.y + a.pos.y);
                return !doorPts.Any(d => Vector2.Distance(d, wp) < 2.4f);
            }).OrderBy(_ => rng.Next()).ToList();

            int count = narrow ? 3 + rng.Next(3) : 4 + rng.Next(3);
            for (int i = 0; i < count && i < names.Count; i++)
            {
                string pick = env.props[rng.Next(env.props.Length)];
                if (ForcedProps.TryGetValue(env.theme, out var forced) && i < forced.Length) pick = forced[i];   // 이 방의 상징적인 소품은 반드시 놓는다
                list.Add(pick + ":" + names[i]);
            }
            return list;
        }

        // 테마마다 먼저 반드시 놓이는 소품 (무작위로는 한 번도 안 뽑히는 방이 없도록)
        static readonly Dictionary<string, string[]> ForcedProps = new Dictionary<string, string[]>
        {
            { "예배실", new[] { "Altar", "Statue", "Confessional" } },
            { "샤워실", new[] { "Bathtub", "Toilet", "Sink" } },
            { "소아 병실", new[] { "ToyChest", "Crib", "Incubator" } },
            { "영안실", new[] { "AutopsyTable", "Coffin", "MorgueUnit" } },
            { "수술실", new[] { "OperatingTable", "SurgicalLamp", "CrashCart" } },
            { "분만실", new[] { "Incubator", "Crib" } },
            { "탈의실", new[] { "SteelLocker", "Toilet" } },
            { "방사선실", new[] { "XRayMachine" } },
            { "MRI실", new[] { "XRayMachine" } },
        };

        static bool HallHasStairsInRoom(int floor, int room) =>
            (room == TowerLayout.WestStairRoom || room == TowerLayout.EastStairRoom) && HallHasStairs(floor, room);

        struct CorridorProp { public string model; public Vector3 pos; public float yaw; }

        /// <summary>복도 한 구간의 소품 자리: 긴 벽을 따라 5m쯤마다 번갈아 놓는다. 문과 이음매 앞은 비운다.</summary>
        static List<CorridorProp> CorridorPropSpots(int floor, int room)
        {
            var spots = new List<CorridorProp>();
            if (!TowerLayout.IsCorridorRoom(room) || HallHasStairsInRoom(floor, room)) return spots;
            Rect r = TowerLayout.RoomRect(room);
            if (r.width < 6f) return spots;   // 세로 연결 복도

            var avoid = new List<Vector2>();
            foreach (var d in doorRequests.Where(d => d.floor == floor)) avoid.Add(new Vector2(d.center.x, d.center.z));
            foreach (var e in Edges) avoid.Add(new Vector2(e.x, e.z));

            var rng = new System.Random(floor * 131 + room * 17 + 3);
            string[] models = { "WaitingBench", "Wheelchair", "IVStand", "MedicineCart", "WaitingBench", "FoldingScreen", "FireExtinguisher", "WaterCooler", "Crutches", "CrashCart" };
            int k = 0;
            for (float x = r.xMin + 2.2f; x < r.xMax - 1.2f; x += 4.6f + (float)rng.NextDouble() * 1.8f)
            {
                bool south = (k % 2 == 0);
                float z = south ? r.yMin + 0.8f : r.yMax - 0.8f;
                var p = new Vector2(x, z);
                if (avoid.Any(a => Vector2.Distance(a, p) < 2.5f)) { k++; continue; }
                spots.Add(new CorridorProp { model = models[rng.Next(models.Length)], pos = new Vector3(x, TowerLayout.FloorY(floor), z), yaw = south ? 0f : 180f });
                k++;
            }
            return spots;
        }

        const string HospitalTexDir = "Assets/Textures/Hospital";
        static Material wallShortMat, wallLongMat;

        /// <summary>벽과 바닥에 Varco 병원 텍스처를 입힌다. 벽은 길이에 따라 반복 횟수를 달리해서 무늬 크기를 비슷하게 맞춘다.</summary>
        static void EnsureHospitalMaterials()
        {
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(HospitalTexDir + "/FloorTile.png") == null) return;

            floorMat = TextureMaterial("HospitalFloor", HospitalTexDir + "/FloorTile.png", new Vector2(12f, 12f), Vector2.zero, 0.25f);
            // 벽 코어(문틀 옆 단면, 모서리 끝)는 방마다 입히는 벽 질감 밑으로 보이는 부분이라, 어느 벽과도 어울리는 어두운 콘크리트로 한다
            string corePath = AssetDatabase.LoadAssetAtPath<Texture2D>(HospitalTexDir + "/WallBunker.png") != null ? HospitalTexDir + "/WallBunker.png" : HospitalTexDir + "/WallPaint.png";
            wallShortMat = TextureMaterial("HospitalWallShort", corePath, new Vector2(1f, 1f), Vector2.zero, 0.1f);
            wallMat = TextureMaterial("HospitalWallMid", corePath, new Vector2(2f, 1f), Vector2.zero, 0.1f);
            wallLongMat = TextureMaterial("HospitalWallLong", corePath, new Vector2(3f, 1f), Vector2.zero, 0.1f);
            foreach (var m in new[] { wallShortMat, wallMat, wallLongMat }) { m.SetColor("_BaseColor", new Color(0.5f, 0.5f, 0.5f)); EditorUtility.SetDirty(m); }

            // 방문: 두 짝이 좌우로 갈라지는 미닫이 양문이라 짝마다 이미지 한 장
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(HospitalTexDir + "/DoorRoom.png") != null)
                doorMat = TextureMaterial("HospitalDoor", HospitalTexDir + "/DoorRoom.png", new Vector2(1f, 1f), Vector2.zero, 0.2f);
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(HospitalTexDir + "/DoorLocked.png") != null)
                lockedDoorMat = TextureMaterial("HospitalDoorLocked", HospitalTexDir + "/DoorLocked.png", new Vector2(1f, 1f), Vector2.zero, 0.25f);
        }

        /// <summary>벽 코어(속)용 재질. 보이는 면은 방마다 EnvBuilder의 벽 면이 덮는다.</summary>
        static Material WallMaterialFor(float length) => wallMat;

        /// <summary>모든 층의 방과 복도에 소품을 놓는다. 없는 모델은 건너뛴다 (모델이 준비되는 대로 늘어난다).</summary>
        static List<Vector3> earlyHideExits = new List<Vector3>();   // 옷장 등 먼저 놓인 숨는 곳의 출구 (소품을 띄울 때 피한다)

        static void BuildHospitalRooms(Transform parent)
        {
            var root = new GameObject("HospitalProps").transform;
            root.SetParent(parent);
            int placed = 0, skipped = 0;
            earlyHideExits = Object.FindObjectsByType<HidingSpot>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Select(h => h.transform.Find("ExitPoint")).Where(t => t != null).Select(t => t.position).ToList();

            for (int f = 0; f < TowerLayout.Floors; f++)
            {
                for (int room = 0; room < TowerLayout.RoomsPerFloor; room++)
                {
                    foreach (var entry in PropsFor(f, room))
                    {
                        var parts = entry.Split(':');
                        if (PlaceProp(root, f, room, parts[0], parts[1])) placed++; else skipped++;
                    }
                    foreach (var cp in CorridorPropSpots(f, room))
                    {
                        if (PlacePropAt(root, f, cp.model, cp.pos, cp.yaw, null)) placed++; else skipped++;
                    }
                }
            }
            Debug.Log($"[HospitalBuilder] 소품 {placed}개 배치, 건너뜀 {skipped}개 (모델 없음)");
        }

        /// <summary>모델 파일이 있으면 그대로, 없으면 비슷한 모델로 대신한다. 둘 다 없으면 null.</summary>
        static string ResolveModel(string model)
        {
            string[] chain;
            switch (model)
            {
                case "Crib": chain = new[] { "Crib", "HospitalBed" }; break;
                case "OxygenTank": chain = new[] { "OxygenTank", "IVStand" }; break;
                case "Sink": chain = new[] { "Sink", "KitchenCounter", "MedicineCart" }; break;
                case "Toilet": chain = new[] { "Toilet", "Sink", "KitchenCounter" }; break;
                case "Bathtub": chain = new[] { "Bathtub", "Gurney" }; break;
                case "Refrigerator": chain = new[] { "Refrigerator", "SteelLocker" }; break;
                case "VendingMachine": chain = new[] { "VendingMachine", "SteelLocker" }; break;
                case "Altar": chain = new[] { "Altar", "DiningTable" }; break;
                default: chain = new[] { model }; break;
            }
            foreach (var m in chain)
                if (System.IO.File.Exists($"{PropTools.PropsDir}/{m}/{m}.fbx")) return m;
            return null;
        }

        static bool PlaceProp(Transform root, int floor, int room, string model, string anchorName)
        {
            if (!AnchorUsable(floor, room, anchorName)) return false;
            var anchor = ResolveAnchor(anchorName, room);
            Vector3 center = TowerLayout.RoomCenter(floor, room);
            Vector3 pos = center + new Vector3(anchor.pos.x, 0f, anchor.pos.y);

            // 모든 소품이 벽에 똑같이 붙어 줄 서 보이지 않게: 숨는 곳이 아닌 소품은 방 안쪽으로 조금 띄우고 살짝 돌린다
            float yaw = anchor.faceYaw;
            string resolved = ResolveModel(model);
            bool nearExit = earlyHideExits.Any(e => Mathf.Abs(e.y - TowerLayout.FloorY(floor)) < 2f && Vector2.Distance(new Vector2(e.x, e.z), new Vector2(pos.x, pos.z)) < 2.6f);
            if (resolved != null && resolved != "HospitalBed" && !LowHideProps.ContainsKey(resolved) && !nearExit)   // 옷장 출구 옆은 그대로 둔다
            {
                int h = floor * 131 + room * 17;
                foreach (char c in anchorName) h = h * 31 + c;
                var jr = new System.Random(h);
                Vector3 inward = (center - pos); inward.y = 0f;
                if (inward.sqrMagnitude > 0.01f) pos += inward.normalized * (float)(jr.NextDouble() * 0.28);
                yaw += (float)(jr.NextDouble() * 16.0 - 8.0);
            }
            return PlacePropAt(root, floor, model, pos, yaw, anchor);
        }

        /// <summary>소품 하나를 pos에 놓는다 (faceYaw: 소품이 바라볼 방향). anchor가 있으면 침대에 숨는 자리를 붙인다.</summary>
        static bool PlacePropAt(Transform root, int floor, string model, Vector3 pos, float faceYaw, AnchorSpot? anchor, float tilt = 0f)
        {
            model = ResolveModel(model);
            if (model == null) return false;
            if (!PropSpecs.TryGetValue(model, out var spec)) return false;

            var holder = new GameObject($"{model}_{TowerLayout.ShortLabel(floor)}").transform;
            holder.SetParent(root);
            holder.position = pos;

            var go = PropTools.Instantiate(model, holder, spec.height, spec.maxSide, faceYaw + spec.frontYaw);
            if (go == null) { Object.DestroyImmediate(holder.gameObject); return false; }

            if (tilt != 0f)
            {
                // 쓰러뜨려 눕힌다: 바닥 중앙을 축으로 옆으로 돌린 뒤 바닥에 다시 맞춘다
                go.transform.Rotate(0f, 0f, tilt, Space.World);
                var tb = PropTools.Bounds(go);
                go.transform.position += Vector3.up * (TowerLayout.FloorY(floor) - tb.min.y + 0.02f);
            }

            // 충돌체 (플레이어가 통과하지 못한다) + 추적자 길찾기에서 비켜 가도록 걸을 수 없는 구역 표시
            var b = PropTools.Bounds(go);
            var col = holder.gameObject.AddComponent<BoxCollider>();
            col.center = holder.InverseTransformPoint(b.center);
            col.size = b.size;

            MarkNotWalkable(holder.gameObject);

            if (model == "HospitalBed" && anchor.HasValue) AddBedHidingSpot(holder, anchor.Value, TowerLayout.FloorY(floor));
            else if (LowHideProps.TryGetValue(model, out var hide)) AddCenterHidingSpot(holder, faceYaw, TowerLayout.FloorY(floor), hide.prompt, hide.eye);
            return true;
        }

        // 숨을 수 있는 소품: 탁자·책상·검진대 밑, 욕조 안, 이동 침대 밑, 칸막이 뒤 (옷장, 침대와 함께 섞여 있다)
        static readonly Dictionary<string, (string prompt, float eye)> LowHideProps = new Dictionary<string, (string, float)>
        {
            { "DiningTable", ("탁자 밑에 숨는다", 0.55f) },
            { "OfficeDesk", ("책상 밑에 숨는다", 0.55f) },
            { "ExamTable", ("검진대 밑에 숨는다", 0.55f) },
            { "Gurney", ("이동 침대 밑에 숨는다", 0.55f) },
            { "Bathtub", ("욕조 안에 숨는다", 0.55f) },
            { "FoldingScreen", ("칸막이 뒤에 숨는다", -1f) },
            { "Coffin", ("관 뒤에 숨는다", 0.55f) },
            { "LabBench", ("실험대 밑에 숨는다", 0.55f) },
            { "LaundryCart", ("세탁 카트 뒤에 숨는다", 0.55f) },
            { "Confessional", ("고해소 안에 숨는다", 1.5f) },
        };

        /// <summary>소품 한가운데(밑, 안, 뒤)에 숨는다. 플레이어는 숨는 동안 충돌이 꺼지므로 소품 안에 들어가도 된다. 방 안쪽으로 빠져나온다.</summary>
        static void AddCenterHidingSpot(Transform holder, float faceYaw, float floorY, string prompt, float eye)
        {
            var fwd = Quaternion.Euler(0f, faceYaw, 0f) * Vector3.forward;
            bool behind = eye < 0f;   // 칸막이: 앞이 아니라 뒤쪽에 선다

            var hide = new GameObject("HidePoint").transform;
            hide.SetParent(holder);
            hide.position = new Vector3(holder.position.x, floorY + 0.1f, holder.position.z) + (behind ? -fwd * 0.55f : Vector3.zero);
            hide.rotation = Quaternion.Euler(0f, faceYaw, 0f);

            var exit = new GameObject("ExitPoint").transform;
            exit.SetParent(holder);
            exit.position = new Vector3(holder.position.x, floorY + 0.1f, holder.position.z) + fwd * 1.9f;

            var spot = holder.gameObject.AddComponent<HidingSpot>();
            var so = new SerializedObject(spot);
            so.FindProperty("hidePoint").objectReferenceValue = hide;
            so.FindProperty("exitPoint").objectReferenceValue = exit;
            so.FindProperty("eyeHeight").floatValue = eye;
            so.FindProperty("prompt").stringValue = prompt;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>침대 옆 바닥(벽 쪽)에 몸을 낮춰 숨는다. 눈높이를 낮추고, 방 안쪽으로 빠져나온다.</summary>
        static void AddBedHidingSpot(Transform holder, AnchorSpot anchor, float floorY)
        {
            float towardWallZ = anchor.pos.y > 0f ? 1f : -1f;
            float towardCenterX = anchor.pos.x < 0f ? 1f : -1f;

            var hide = new GameObject("HidePoint").transform;
            hide.SetParent(holder);
            hide.position = new Vector3(holder.position.x, floorY + 0.1f, holder.position.z + towardWallZ * 0.82f);
            hide.rotation = Quaternion.Euler(0f, anchor.faceYaw, 0f);

            var exit = new GameObject("ExitPoint").transform;
            exit.SetParent(holder);
            exit.position = new Vector3(holder.position.x + towardCenterX * 1.9f, floorY + 0.1f, hide.position.z);

            var spot = holder.gameObject.AddComponent<HidingSpot>();
            var so = new SerializedObject(spot);
            so.FindProperty("hidePoint").objectReferenceValue = hide;
            so.FindProperty("exitPoint").objectReferenceValue = exit;
            so.FindProperty("eyeHeight").floatValue = 0.55f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}