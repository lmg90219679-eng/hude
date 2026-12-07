using System.Collections.Generic;
using System.Linq;
using Escape.Core;
using UnityEditor;
using UnityEngine;

namespace Escape.EditorTools
{
    /// <summary>
    /// 더러움: 바닥의 진흙·진액 웅덩이와 끌린 자국, 벽을 타고 흐른 진액 자국, 배관 아래 고인 물.
    /// 텍스처는 코드로 만든다 (불규칙한 얼룩 모양의 알파 컷아웃). 모델이 필요 없다.
    /// </summary>
    public static partial class Week1SceneBuilder
    {
        enum GrimeKind { Mud, Slime, Streak, Rust, Moss, Moss2, Moss3, Moss4, Moss5 }
        static bool IsMoss(GrimeKind k) => k >= GrimeKind.Moss;

        static readonly Dictionary<GrimeKind, Material> grimeMats = new Dictionary<GrimeKind, Material>();

        static Material GrimeMaterial(GrimeKind kind)
        {
            if (grimeMats.TryGetValue(kind, out var cached) && cached != null) return cached;

            string name = "Grime" + kind;
            string texPath = $"{DecayTexDir}/{name}.png";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(texPath) == null) WriteGrimeTexture(kind, texPath);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);

            string matPath = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Surface", 0f);
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", 0.45f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            mat.SetOverrideTag("RenderType", "TransparentCutout");
            mat.SetFloat("_Metallic", 0f);
            // 진액은 젖은 듯이 반짝이고(손전등이 닿으면 번들거린다), 진흙은 둔하다
            mat.SetFloat("_Smoothness", kind == GrimeKind.Slime ? 0.6f : kind == GrimeKind.Streak ? 0.5f : kind == GrimeKind.Mud ? 0.35f : 0.2f);
            // 하늘 반사로 하얗게 뜨지 않게 (어두운 복도에서 얼룩이 흰 물웅덩이처럼 보이던 문제)
            mat.SetFloat("_EnvironmentReflections", 0f);
            mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            EditorUtility.SetDirty(mat);
            grimeMats[kind] = mat;
            return mat;
        }

        /// <summary>256x256 RGBA 얼룩 텍스처를 만들어 PNG로 저장한다. 알파가 모양이다.</summary>
        static void WriteGrimeTexture(GrimeKind kind, string path)
        {
            const int N = 512;
            var px = new Color[N * N];
            var rng = new System.Random(77 + (int)kind * 13);
            float seed = (float)rng.NextDouble() * 100f;

            // 실제 질감 사진에서 색을 따온다 (단색 얼룩이 밋밋해 보이던 문제): 진흙·진액은 흙빛 바닥, 이끼는 이끼 사진
            Texture2D src = null;
            string srcName = IsMoss(kind) ? "MossSource.png" : (kind == GrimeKind.Rust ? null : "FloorMoss.png");
            if (srcName != null)
            {
                src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                src.LoadImage(System.IO.File.ReadAllBytes($"{DecayTexDir}/{srcName}"));
            }
            Color Src(float u, float v, float scale) => src.GetPixelBilinear(Mathf.Repeat(u * scale + seed, 1f), Mathf.Repeat(v * scale + seed * 0.37f, 1f));

            Color a, b;   // 얼룩의 두 색 (바깥과 안쪽)
            switch (kind)
            {
                case GrimeKind.Mud: a = new Color(0.12f, 0.08f, 0.05f); b = new Color(0.22f, 0.15f, 0.09f); break;
                case GrimeKind.Slime: a = new Color(0.07f, 0.05f, 0.04f); b = new Color(0.17f, 0.12f, 0.09f); break;
                case GrimeKind.Moss: case GrimeKind.Moss2: case GrimeKind.Moss3: case GrimeKind.Moss4: case GrimeKind.Moss5: a = new Color(0.13f, 0.2f, 0.07f); b = new Color(0.32f, 0.42f, 0.15f); break;
                case GrimeKind.Rust: a = new Color(0.2f, 0.08f, 0.04f); b = new Color(0.42f, 0.2f, 0.08f); break;
                default: a = new Color(0.08f, 0.06f, 0.05f); b = new Color(0.2f, 0.14f, 0.1f); break;
            }

            if (kind == GrimeKind.Streak)
            {
                // 천장에서 흘러내린 진액: 위에서 아래로 가늘게 흐르다 끝에 방울이 맺힌 줄기 여러 가닥
                var drips = new List<(float x, float w, float len)>();
                int count = 5 + rng.Next(3);
                for (int i = 0; i < count; i++) drips.Add((12f + (float)rng.NextDouble() * (N - 24f), 5f + (float)rng.NextDouble() * 9f, 70f + (float)rng.NextDouble() * 170f));
                for (int y = 0; y < N; y++)
                {
                    float fromTop = N - 1 - y;   // 텍스처 위쪽(y 큼)이 흐름의 시작
                    for (int x = 0; x < N; x++)
                    {
                        float al = 0f;
                        foreach (var d in drips)
                        {
                            float cx = d.x + Mathf.Sin(fromTop * 0.045f + d.x) * 3.5f;
                            float width = d.w * (0.7f + 0.3f * Mathf.PerlinNoise(fromTop * 0.04f, d.x)) ;
                            if (fromTop <= d.len)
                            {
                                if (Mathf.Abs(x - cx) < width * 0.5f * (1f - 0.35f * fromTop / d.len)) al = 1f;
                            }
                            // 끝의 방울
                            float dy = fromTop - d.len, dx = x - cx;
                            if (dy > -4f && dy < d.w * 1.6f && dx * dx + dy * dy < (d.w * 0.85f) * (d.w * 0.85f)) al = 1f;
                        }
                        // 맨 위는 번진 띠
                        if (fromTop < 10f) al = Mathf.Max(al, Mathf.PerlinNoise(x * 0.07f + seed, 3f) > 0.35f ? 1f : 0f);
                        float n = Mathf.PerlinNoise(x * 0.05f + seed, y * 0.05f);
                        var c = Color.Lerp(a, b, n * 0.8f + (1f - fromTop / N) * 0.15f);
                        if (src != null) { var t = Src(x / (float)N, y / (float)N, 1.5f); c = Color.Lerp(c, t * 0.5f, 0.6f); }
                        c.a = al;
                        px[y * N + x] = c;
                    }
                }
            }
            else
            {
                // 불규칙한 웅덩이: 가장자리가 울퉁불퉁하고 바깥에 튄 방울이 있다
                var drops = new List<(Vector2 p, float r)>();
                int dc = 4 + rng.Next(4);
                for (int i = 0; i < dc; i++)
                {
                    float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float rad = 0.55f + (float)rng.NextDouble() * 0.38f;
                    drops.Add((new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rad, 0.035f + (float)rng.NextDouble() * 0.06f));
                }
                for (int y = 0; y < N; y++)
                {
                    for (int x = 0; x < N; x++)
                    {
                        float u = (x / (float)(N - 1)) * 2f - 1f, v = (y / (float)(N - 1)) * 2f - 1f;
                        float r = Mathf.Sqrt(u * u + v * v);
                        float th = Mathf.Atan2(v, u);
                        float edge = 0.5f + 0.28f * (Mathf.PerlinNoise(Mathf.Cos(th) * 1.4f + seed, Mathf.Sin(th) * 1.4f + seed) - 0.5f) * 2f
                                         + 0.07f * (Mathf.PerlinNoise(Mathf.Cos(th) * 5f + seed, Mathf.Sin(th) * 5f + seed) - 0.5f) * 2f;
                        float al = r < edge ? 1f : 0f;
                        if (IsMoss(kind))
                        {
                            // 변형마다 모양이 다르다: 0 큰 덩어리, 1 잘게 흩어진 점, 2 성긴 무리, 3 세로로 긴 줄기, 4 가로로 번진 띠
                            int mv = kind - GrimeKind.Moss;
                            float fq = new[] { 8f, 20f, 12f, 10f, 10f }[mv], thr = new[] { 0.26f, 0.34f, 0.42f, 0.3f, 0.3f }[mv];
                            float ax = mv == 4 ? 0.3f : 1f, ay = mv == 3 ? 0.3f : 1f;
                            float lim = new[] { 1.05f, 1.0f, 0.85f, 1.0f, 1.0f }[mv];
                            float big = Mathf.PerlinNoise(u * 2.2f + seed, v * 2.2f + seed);   // 큰 덩어리 안에서 더 촘촘
                            float fine = Mathf.PerlinNoise(u * fq * ax + seed, v * fq * ay + seed) * 0.75f + Mathf.PerlinNoise(u * fq * 3f + seed, v * fq * 3f + seed) * 0.25f;
                            al = (r < edge * lim && fine > thr + r * 0.3f - (big - 0.5f) * 0.25f) ? 1f : 0f;
                        }
                        if (!IsMoss(kind)) foreach (var d in drops) if ((new Vector2(u, v) - d.p).sqrMagnitude < d.r * d.r) al = 1f;
                        // 안쪽에 구멍(마른 자리) 몇 군데
                        if (r < edge * 0.8f && Mathf.PerlinNoise(u * 4f + seed, v * 4f + seed) > 0.8f) al = 0f;
                        float n = Mathf.PerlinNoise(u * 3f + seed, v * 3f + seed);
                        float depth = Mathf.Clamp01((1f - r / Mathf.Max(0.01f, edge)) * 2.2f);   // 가장자리 0, 안쪽 1
                        var c = Color.Lerp(a, b, Mathf.Clamp01(n * 1.2f - 0.1f + depth * 0.35f));
                        if (src != null)
                        {
                            var t = Src(u * 0.5f + 0.5f, v * 0.5f + 0.5f, 1.6f);
                            if (IsMoss(kind))
                            {
                                // 사진 이끼색을 그대로 쓰고 가장자리는 어둡게, 군데군데 밝은 끝
                                c = t * (0.75f + 0.5f * n) * Mathf.Lerp(0.55f, 1f, depth);
                                c.r *= 2.0f; c.g *= 2.5f; c.b *= 1.6f;   // 어둠 속에서 검은 먹물처럼 보이지 않게 밝게
                            }
                            else
                            {
                                // 진흙·진액: 흙 질감 + 가장자리에 마른 테두리(어두움) + 안쪽이 젖어 더 검다
                                float k = kind == GrimeKind.Slime ? 0.32f : 0.62f;
                                c = t * Mathf.Lerp(k * 1.25f, k * 0.7f, depth) * (0.8f + 0.5f * n);
                            }
                            c.a = 1f;
                        }
                        c.a = al;
                        px[y * N + x] = c;
                    }
                }
            }

            var t2 = new Texture2D(N, N, TextureFormat.RGBA32, false);
            t2.SetPixels(px);
            System.IO.File.WriteAllBytes(path, t2.EncodeToPNG());
            Object.DestroyImmediate(t2);
            AssetDatabase.ImportAsset(path);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                imp.alphaIsTransparency = true;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.mipmapEnabled = true;
                imp.SaveAndReimport();
            }
        }

        static void GrimeQuad(Transform parent, string name, Vector3 pos, Quaternion rot, Vector2 size, GrimeKind kind)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = pos;
            go.transform.rotation = rot;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            go.GetComponent<Renderer>().sharedMaterial = GrimeMaterial(kind);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            // 길찾기 굽기에서 뺀다: 렌더 메시로 굽기 때문에 벽·천장 얼룩이 걷는 면이나 장애물로 잡힌다
            go.AddComponent<Unity.AI.Navigation.NavMeshModifier>().ignoreFromBuild = true;
        }

        /// <summary>층의 복도와 방에 진흙·진액 웅덩이, 끌린 자국, 벽을 타고 흐른 진액을 뿌린다 (시드 고정).</summary>
        static void BuildGrime(Transform root, int floor)
        {
            float y = TowerLayout.FloorY(floor);
            var rng = new System.Random(31000 + floor);
            double R() => rng.NextDouble();
            float Rf(float a, float b) => a + (float)R() * (b - a);
            var grime = new GameObject("Grime").transform;
            grime.SetParent(root);

            var doors = new List<Vector2>();
            foreach (var d in doorRequests.Where(d => d.floor == floor)) doors.Add(new Vector2(d.center.x, d.center.z));
            foreach (var e in Edges) doors.Add(new Vector2(e.x, e.z));

            // 창 자리: 벽 얼룩이 창을 가리지 않게 피한다
            var windowsAt = new List<Vector2>();
            foreach (var ws in WindowSpotList())
            {
                if (floor < TowerLayout.GroundFloor || !RoomThemes.Get(floor, ws.room).windowed) continue;
                switch (ws.wall)
                {
                    case 'S': windowsAt.Add(new Vector2(ws.at, 0f)); break;
                    case 'N': windowsAt.Add(new Vector2(ws.at, TowerLayout.SpanZ)); break;
                    case 'W': windowsAt.Add(new Vector2(0f, ws.at)); break;
                    default: windowsAt.Add(new Vector2(TowerLayout.SpanX, ws.at)); break;
                }
            }
            bool NearWindow(float x, float z, float halfW) => windowsAt.Any(wp => Mathf.Abs(wp.x - x) < halfW + 0.9f && Mathf.Abs(wp.y - z) < halfW + 0.9f);

            int layer = 0;   // 겹친 얼룩이 깜박이지 않게 높이를 조금씩 다르게
            float FloorY() { layer = (layer + 1) % 40; return y + 0.022f + layer * 0.0007f; }
            var floorRot = Quaternion.Euler(90f, 0f, 0f);
            GrimeKind MossVar() => (GrimeKind)((int)GrimeKind.Moss + rng.Next(5));
            GrimeKind Puddle() => R() < 0.2 ? GrimeKind.Rust : MossVar();   // 흙 얼룩은 없애고 바닥에도 이끼

            void Streak(float x, float z, bool southWall, float w, float h, GrimeKind k)
            {
                if (doors.Any(d => Vector2.Distance(d, new Vector2(x, z)) < 1.5f) || NearWindow(x, z, w * 0.5f)) return;
                float top = y + 2.95f;
                var pos = new Vector3(x, top - h * 0.5f, z + (southWall ? 0.17f : -0.17f));
                GrimeQuad(grime, "Streak", pos, Quaternion.Euler(0f, southWall ? 180f : 0f, 0f), new Vector2(w, h), k);
            }

            // 이끼: 바닥·벽·천장 어디든 다양한 모양으로 낀다 (변형 5종, 크기·방향 제각각)
            void WallMoss(Rect rr, int count)
            {
                for (int i = 0; i < count; i++)
                {
                    bool south = R() < 0.5;
                    float x = Rf(rr.xMin + 0.6f, rr.xMax - 0.6f), z = south ? rr.yMin : rr.yMax;
                    float w = Rf(0.8f, 3.4f), h = Rf(0.5f, 2.2f);
                    if (doors.Any(d => Vector2.Distance(d, new Vector2(x, z)) < 1.5f) || NearWindow(x, z, w * 0.5f)) continue;
                    float cy = Rf(0.35f + h * 0.5f, 2.9f - h * 0.5f);   // 바닥 가까이부터 천장 밑까지 아무 높이
                    GrimeQuad(grime, "WallMoss", new Vector3(x, y + cy, z + (south ? 0.17f : -0.17f) + (i % 4) * (south ? 0.002f : -0.002f)), Quaternion.Euler(0f, south ? 180f : 0f, Rf(-12f, 12f)), new Vector2(w, h), MossVar());
                }
            }
            void CeilMoss(Rect rr, int count)
            {
                for (int i = 0; i < count; i++)
                {
                    float sz = Rf(1.0f, 3.6f);
                    GrimeQuad(grime, "CeilMoss", new Vector3(Rf(rr.xMin + 0.5f, rr.xMax - 0.5f), y + 2.94f - (i % 5) * 0.0007f, Rf(rr.yMin + 0.5f, rr.yMax - 0.5f)), Quaternion.Euler(-90f, Rf(0f, 360f), 0f), new Vector2(sz, sz * Rf(0.5f, 1f)), MossVar());
                }
            }
            void FloorMoss(Rect rr, int count)
            {
                for (int i = 0; i < count; i++)
                {
                    float sz = Rf(0.9f, 3.0f);
                    // 절반은 벽 가장자리를 따라, 나머지는 아무 데나
                    float px = Rf(rr.xMin + 0.5f, rr.xMax - 0.5f), pz = R() < 0.5 ? (R() < 0.5 ? rr.yMin + 0.5f : rr.yMax - 0.5f) : Rf(rr.yMin + 0.5f, rr.yMax - 0.5f);
                    GrimeQuad(grime, "FloorMoss", new Vector3(px, FloorY(), pz), Quaternion.Euler(0f, Rf(0f, 360f), 0f) * floorRot, new Vector2(sz, sz * Rf(0.5f, 1f)), MossVar());
                }
            }

            for (int room = 0; room < TowerLayout.RoomsPerFloor; room++)
            {
                if (TowerLayout.IsVoidRoom(room)) continue;
                if (TowerLayout.IsCorridorRoom(room) && (room == TowerLayout.WestStairRoom || room == TowerLayout.EastStairRoom) && HallHasStairs(floor, room)) continue;
                Rect r = TowerLayout.RoomRect(room);

                if (TowerLayout.IsCorridorRoom(room))
                {
                    if (r.width < 6f) continue;
                    float zc = r.center.y;
                    WallMoss(r, Mathf.RoundToInt(r.width / 4.5f));
                    CeilMoss(r, Mathf.RoundToInt(r.width / 6f));
                    FloorMoss(r, Mathf.RoundToInt(r.width / 7f));
                    for (float x = r.xMin + Rf(1f, 4f); x < r.xMax - 1f; x += Rf(3.5f, 8f))
                    {
                        double roll = R();
                        if (roll < 0.40)   // 웅덩이
                        {
                            float s = Rf(1.2f, 3.2f);
                            GrimeQuad(grime, "Puddle", new Vector3(x, FloorY(), zc + Rf(-1.5f, 1.5f)), Quaternion.Euler(0f, Rf(0f, 360f), 0f) * floorRot, new Vector2(s, s * Rf(0.7f, 1f)), Puddle());
                        }
                        else if (roll < 0.58)   // 끌린 자국: 복도를 따라 길게
                        {
                            float len = Rf(3.5f, 8f);
                            GrimeQuad(grime, "Trail", new Vector3(x + len * 0.4f, FloorY(), zc + Rf(-1.2f, 1.2f)), Quaternion.Euler(0f, Rf(-8f, 8f), 0f) * floorRot, new Vector2(len, Rf(0.5f, 0.95f)), MossVar());
                        }
                        else if (roll < 0.86)   // 벽을 타고 흐른 진액
                        {
                            bool south = R() < 0.5;
                            Streak(x, south ? r.yMin : r.yMax, south, Rf(0.7f, 1.7f), Rf(1.0f, 2.7f), R() < 0.65 ? GrimeKind.Streak : GrimeKind.Rust);
                            // 흘러내린 자리 밑에 고인 웅덩이
                            GrimeQuad(grime, "Puddle", new Vector3(x, FloorY(), south ? r.yMin + 0.55f : r.yMax - 0.55f), Quaternion.Euler(0f, Rf(0f, 360f), 0f) * floorRot, new Vector2(Rf(0.9f, 1.6f), Rf(0.7f, 1.2f)), GrimeKind.Slime);
                        }
                        // 나머지는 일부러 깨끗한 구간
                    }
                    continue;
                }

                // 방: 면적에 따라 웅덩이 1~4개, 벽 자국 0~2개
                float area = r.width * r.height;
                int puddles = Mathf.Clamp(Mathf.RoundToInt(area / 40f) + (int)Rf(0f, 2f), 1, 4);
                for (int i = 0; i < puddles; i++)
                {
                    float s = Rf(0.9f, 2.4f);
                    GrimeQuad(grime, "Puddle", new Vector3(Rf(r.xMin + 1f, r.xMax - 1f), FloorY(), Rf(r.yMin + 1f, r.yMax - 1f)), Quaternion.Euler(0f, Rf(0f, 360f), 0f) * floorRot, new Vector2(s, s * Rf(0.7f, 1f)), Puddle());
                }
                WallMoss(r, 2 + (int)(area / 22f));
                CeilMoss(r, 1 + (int)(area / 18f));
                FloorMoss(r, 1 + (int)(area / 25f));
                int streaks = R() < 0.5 ? 1 + (R() < 0.4 ? 1 : 0) : 0;
                for (int i = 0; i < streaks; i++)
                {
                    bool south = R() < 0.5;
                    Streak(Rf(r.xMin + 1f, r.xMax - 1f), south ? r.yMin : r.yMax, south, Rf(0.7f, 1.5f), Rf(1.0f, 2.6f), R() < 0.65 ? GrimeKind.Streak : GrimeKind.Rust);
                }
            }
        }
    }
}
