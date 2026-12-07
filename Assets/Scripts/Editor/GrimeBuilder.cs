using System.Collections.Generic;
using System.Linq;
using Escape.Core;
using UnityEditor;
using UnityEngine;

namespace Escape.EditorTools
{
    /// <summary>
    /// 핏자국: 이끼·진흙 얼룩은 없애고, 건물 전체(복도, 방, 문 앞, 벽, 천장)에 핏자국을 뿌린다.
    /// 알파 컷아웃 판이고 텍스처는 코드로 만든다 (모델 필요 없음). 충돌체가 없고 길찾기 굽기에서 뺀다. 시드 고정.
    /// 모양 5종: 웅덩이, 튄 자국, 끌린 자국, 벽을 타고 흐른 줄기, 손자국·손가락 긁힘.
    /// </summary>
    public static partial class Week1SceneBuilder
    {
        enum GrimeKind { Pool, Splatter, Smear, Drips, Hands }

        static readonly Dictionary<GrimeKind, Material> grimeMats = new Dictionary<GrimeKind, Material>();

        static Material GrimeMaterial(GrimeKind kind)
        {
            if (grimeMats.TryGetValue(kind, out var cached) && cached != null) return cached;

            string name = "GrimeBlood" + (kind == GrimeKind.Pool ? "" : ((int)kind + 1).ToString());
            string texPath = $"{DecayTexDir}/{name}.png";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(texPath) == null) WriteBloodTexture(kind, texPath);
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
            // 반투명 혼합: 가장자리가 부드럽게 번지고 얇은 곳은 비쳐 보인다 (불투명 컷아웃은 페인트처럼 보였다)
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_AlphaClip", 0f);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", 0.3f);
            // 방 조명·손전등이 닿아 하얗게 번지는 광택 점을 없앤다 (피는 어둡고 둔하게)
            mat.SetFloat("_SpecularHighlights", 0f);
            mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            // 하늘 반사로 하얗게 뜨지 않게
            mat.SetFloat("_EnvironmentReflections", 0f);
            mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            EditorUtility.SetDirty(mat);
            grimeMats[kind] = mat;
            return mat;
        }

        /// <summary>512x512 RGBA 핏자국 텍스처를 만들어 PNG로 저장한다. 알파가 모양이다.</summary>
        static void WriteBloodTexture(GrimeKind kind, string path)
        {
            const int N = 512;
            var px = new Color[N * N];
            var rng = new System.Random(4100 + (int)kind * 17);
            float seed = (float)rng.NextDouble() * 100f;
            float Rn() => (float)rng.NextDouble();
            var alpha = new float[N * N];
            float Noise(float u, float v, float f) => Mathf.PerlinNoise(u * f + seed, v * f + seed * 0.7f);

            switch (kind)
            {
                case GrimeKind.Pool:
                {
                    var drops = new List<(Vector2 p, float r)>();
                    int dc = 6 + rng.Next(5);
                    for (int i = 0; i < dc; i++)
                    {
                        float ang = Rn() * Mathf.PI * 2f, rad = 0.55f + Rn() * 0.38f;
                        drops.Add((new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rad, 0.02f + Rn() * 0.05f));
                    }
                    for (int y = 0; y < N; y++)
                        for (int x = 0; x < N; x++)
                        {
                            float u = x / (float)(N - 1) * 2f - 1f, v = y / (float)(N - 1) * 2f - 1f;
                            float r = Mathf.Sqrt(u * u + v * v), th = Mathf.Atan2(v, u);
                            float edge = 0.48f + 0.26f * (Mathf.PerlinNoise(Mathf.Cos(th) * 1.4f + seed, Mathf.Sin(th) * 1.4f + seed) - 0.5f) * 2f
                                       + 0.06f * (Mathf.PerlinNoise(Mathf.Cos(th) * 6f + seed, Mathf.Sin(th) * 6f + seed) - 0.5f) * 2f;
                            float al = r < edge ? 1f : 0f;
                            foreach (var d in drops) if ((new Vector2(u, v) - d.p).sqrMagnitude < d.r * d.r) al = 1f;
                            alpha[y * N + x] = al;
                        }
                    break;
                }
                case GrimeKind.Splatter:
                {
                    int rays = 14 + rng.Next(8);
                    var rayAng = new float[rays]; var rayLen = new float[rays]; var rayW = new float[rays];
                    for (int i = 0; i < rays; i++) { rayAng[i] = Rn() * 360f; rayLen[i] = 0.3f + Rn() * 0.6f; rayW[i] = 0.02f + Rn() * 0.035f; }
                    var drops = new List<(Vector2 p, float r)>();
                    for (int i = 0; i < 40; i++)
                    {
                        float ang = Rn() * Mathf.PI * 2f, rad = 0.15f + Rn() * Rn() * 0.8f;
                        drops.Add((new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rad, 0.012f + Rn() * 0.03f * (1.1f - rad)));
                    }
                    for (int y = 0; y < N; y++)
                        for (int x = 0; x < N; x++)
                        {
                            float u = x / (float)(N - 1) * 2f - 1f, v = y / (float)(N - 1) * 2f - 1f;
                            float r = Mathf.Sqrt(u * u + v * v), thDeg = Mathf.Atan2(v, u) * Mathf.Rad2Deg;
                            float al = r < 0.16f + 0.05f * Noise(u, v, 5f) ? 1f : 0f;
                            for (int i = 0; i < rays; i++)
                            {
                                float da = Mathf.Abs(Mathf.DeltaAngle(thDeg, rayAng[i])) * Mathf.Deg2Rad;
                                if (r < rayLen[i] && da * r < rayW[i] * (1f - r / rayLen[i]) + 0.004f) al = 1f;
                            }
                            foreach (var d in drops) if ((new Vector2(u, v) - d.p).sqrMagnitude < d.r * d.r) al = 1f;
                            alpha[y * N + x] = al;
                        }
                    break;
                }
                case GrimeKind.Smear:
                {
                    // 가로로 끌린 자국: 왼쪽이 굵고 오른쪽으로 가늘어지며 끊긴다
                    float ph = Rn() * 6f;
                    for (int y = 0; y < N; y++)
                        for (int x = 0; x < N; x++)
                        {
                            float u = x / (float)(N - 1), v = y / (float)(N - 1) * 2f - 1f;
                            float cv = 0.12f * Mathf.Sin(u * 5f + ph);
                            float half = 0.5f * Mathf.Pow(1f - u, 0.7f) * (0.55f + 0.45f * Noise(u, 0.3f, 6f)) + 0.04f;
                            float al = Mathf.Abs(v - cv) < half ? 1f : 0f;
                            if (al > 0f && Noise(u, v, 22f) > 0.72f && u > 0.25f) al = 0f;   // 긁힌 줄 사이 빈틈
                            if (u > 0.82f && Noise(u * 3f, v, 9f) < 0.5f) al = 0f;
                            alpha[y * N + x] = al;
                        }
                    for (int i = 0; i < 14; i++)   // 가장자리에 튄 방울
                    {
                        float cx = Rn() * 0.9f, cy = (Rn() * 2f - 1f) * 0.8f, rr = 0.01f + Rn() * 0.02f;
                        for (int y = 0; y < N; y++)
                            for (int x = 0; x < N; x++)
                            {
                                float u = x / (float)(N - 1), v = y / (float)(N - 1) * 2f - 1f;
                                if ((u - cx) * (u - cx) * 0.25f + (v - cy) * (v - cy) < rr * rr) alpha[y * N + x] = 1f;
                            }
                    }
                    break;
                }
                case GrimeKind.Drips:
                {
                    // 위(텍스처 y 큼)에서 아래로 흘러내린 줄기 여러 가닥, 끝에 방울
                    var drips = new List<(float x, float w, float len)>();
                    int count = 6 + rng.Next(4);
                    for (int i = 0; i < count; i++) drips.Add((12f + Rn() * (N - 24f), 5f + Rn() * 9f, 70f + Rn() * 250f));
                    for (int y = 0; y < N; y++)
                    {
                        float fromTop = N - 1 - y;
                        for (int x = 0; x < N; x++)
                        {
                            float al = 0f;
                            foreach (var d in drips)
                            {
                                float cx = d.x + Mathf.Sin(fromTop * 0.045f + d.x) * 3.5f;
                                float width = d.w * (0.7f + 0.3f * Mathf.PerlinNoise(fromTop * 0.04f, d.x));
                                if (fromTop <= d.len && Mathf.Abs(x - cx) < width * 0.5f * (1f - 0.35f * fromTop / d.len)) al = 1f;
                                float dy = fromTop - d.len, dx = x - cx;
                                if (dy > -4f && dy < d.w * 1.6f && dx * dx + dy * dy < (d.w * 0.85f) * (d.w * 0.85f)) al = 1f;
                            }
                            if (fromTop < 14f) al = Mathf.Max(al, Mathf.PerlinNoise(x * 0.07f + seed, 3f) > 0.3f ? 1f : 0f);
                            alpha[y * N + x] = al;
                        }
                    }
                    break;
                }
                default:   // Hands: 손바닥 자국과 아래로 끌린 손가락 긁힘 네 줄
                {
                    for (int y = 0; y < N; y++)
                        for (int x = 0; x < N; x++)
                        {
                            float u = x / (float)(N - 1), v = y / (float)(N - 1);   // v: 0 아래, 1 위
                            float al = 0f;
                            float pu = (u - 0.5f) / 0.2f, pv = (v - 0.78f) / 0.15f;
                            if (pu * pu + pv * pv < 1f + 0.24f * (Noise(u, v, 12f) - 0.5f)) al = 1f;
                            for (int f = 0; f < 4; f++)
                            {
                                float fx = 0.34f + f * 0.1f + 0.015f * Mathf.Sin(v * 9f + f * 2f);
                                float len = 0.4f + 0.18f * Mathf.PerlinNoise(f * 3.1f, seed);
                                float bottom = 0.7f - len;
                                float w = 0.028f * Mathf.Lerp(0.45f, 1f, (v - bottom) / Mathf.Max(0.01f, len));
                                if (v < 0.7f && v > bottom && Mathf.Abs(u - fx) < w) al = 1f;
                            }
                            alpha[y * N + x] = al;
                        }
                    break;
                }
            }

            // 모양을 흐려서 두께(0 얇음 ~ 1 두꺼움)로 쓴다: 가장자리는 얇고 비쳐 보이고 한가운데는 짙고 두껍다
            var thick = Blur(alpha, N, 5, 3);
            var thin = Blur(alpha, N, 1, 1);   // 살짝만 흐린 모양: 가장자리 선명도
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int i = y * N + x;
                    float u = x / (float)(N - 1), v = y / (float)(N - 1);
                    float t = thick[i];
                    float mottle = Noise(u, v, 14f) * 0.6f + Noise(u, v, 40f) * 0.4f;
                    // 얇은 막: 주황빛 도는 붉은 갈색 / 두꺼운 곳: 거의 검붉은 색
                    var thinCol = new Color(0.62f, 0.08f, 0.06f);
                    var thickCol = new Color(0.40f, 0.012f, 0.014f);
                    var c = Color.Lerp(thinCol, thickCol, Mathf.SmoothStep(0.25f, 0.9f, t + (mottle - 0.5f) * 0.3f));
                    // 가장자리에 마르며 생긴 짙은 테두리
                    float rim = Mathf.Clamp01(1f - Mathf.Abs(t - 0.42f) * 6f);
                    c = Color.Lerp(c, new Color(0.26f, 0.012f, 0.012f), rim * 0.55f);
                    float a = Mathf.Clamp01((thin[i] * 1.15f - 0.08f)) * Mathf.Lerp(0.55f, 0.94f, Mathf.SmoothStep(0.1f, 0.7f, t));
                    a *= 0.85f + 0.15f * mottle;
                    c.a = a;
                    px[i] = c;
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

        /// <summary>상자 흐림을 여러 번 겹쳐 가우시안 비슷하게 흐린다.</summary>
        static float[] Blur(float[] src, int n, int radius, int passes)
        {
            var a = (float[])src.Clone();
            var b = new float[a.Length];
            for (int p = 0; p < passes; p++)
            {
                for (int y = 0; y < n; y++)   // 가로
                {
                    float sum = 0f; int cnt = 0;
                    for (int x = -radius; x <= radius; x++) if (x >= 0 && x < n) { sum += a[y * n + x]; cnt++; }
                    for (int x = 0; x < n; x++)
                    {
                        b[y * n + x] = sum / cnt;
                        int add = x + radius + 1, rem = x - radius;
                        if (add < n) { sum += a[y * n + add]; cnt++; }
                        if (rem >= 0) { sum -= a[y * n + rem]; cnt--; }
                    }
                }
                for (int x = 0; x < n; x++)   // 세로
                {
                    float sum = 0f; int cnt = 0;
                    for (int y = -radius; y <= radius; y++) if (y >= 0 && y < n) { sum += b[y * n + x]; cnt++; }
                    for (int y = 0; y < n; y++)
                    {
                        a[y * n + x] = sum / cnt;
                        int add = y + radius + 1, rem = y - radius;
                        if (add < n) { sum += b[add * n + x]; cnt++; }
                        if (rem >= 0) { sum -= b[rem * n + x]; cnt--; }
                    }
                }
            }
            return a;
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

        /// <summary>층의 복도, 방, 문 앞, 벽, 천장에 핏자국을 뿌린다 (시드 고정).</summary>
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
            bool NearDoor(float x, float z, float d) => doors.Any(p => Vector2.Distance(p, new Vector2(x, z)) < d);

            int layer = 0;   // 겹친 얼룩이 깜박이지 않게 높이를 조금씩 다르게
            float FloorY() { layer = (layer + 1) % 40; return y + 0.022f + layer * 0.0007f; }
            var floorRot = Quaternion.Euler(90f, 0f, 0f);

            // 벽 4면: 0 남(z 최소), 1 북, 2 서(x 최소), 3 동. 얼룩이 방 안쪽을 보게 돌린다.
            void WallDecal(Rect rr, int wall, float along, float cy, float w, float h, GrimeKind k, float roll = 0f)
            {
                const float off = 0.17f;
                Vector3 pos; float yaw;
                switch (wall)
                {
                    case 0: pos = new Vector3(along, y + cy, rr.yMin + off); yaw = 180f; break;
                    case 1: pos = new Vector3(along, y + cy, rr.yMax - off); yaw = 0f; break;
                    case 2: pos = new Vector3(rr.xMin + off, y + cy, along); yaw = 270f; break;
                    default: pos = new Vector3(rr.xMax - off, y + cy, along); yaw = 90f; break;
                }
                bool alongX = wall < 2;
                float px = alongX ? along : pos.x, pz = alongX ? pos.z : along;
                if (NearDoor(px, pz, 1.4f) || NearWindow(px, pz, w * 0.5f)) return;
                var rot = Quaternion.Euler(0f, yaw, 0f);
                pos += rot * Vector3.back * ((layer++ % 4) * 0.002f);   // 판 앞쪽(방 안쪽)으로 살짝씩
                GrimeQuad(grime, "Blood" + k, pos, rot * Quaternion.Euler(0f, 0f, roll), new Vector2(w, h), k);
            }

            // 벽에 뿌리는 한 가지: 흐른 줄기(천장에서 시작), 튄 자국, 손자국
            void WallBlood(Rect rr)
            {
                int wall = R() < 0.5 ? (R() < 0.5 ? 0 : 1) : (R() < 0.5 ? 2 : 3);
                bool alongX = wall < 2;
                float lo = (alongX ? rr.xMin : rr.yMin) + 0.8f, hi = (alongX ? rr.xMax : rr.yMax) - 0.8f;
                if (hi <= lo) return;
                float along = Rf(lo, hi);
                double roll = R();
                if (roll < 0.40)
                {
                    float w = Rf(0.9f, 2.2f), h = Rf(1.2f, 2.7f);
                    WallDecal(rr, wall, along, 2.95f - h * 0.5f, w, h, GrimeKind.Drips);
                }
                else if (roll < 0.72)
                {
                    float s = Rf(0.9f, 2.0f);
                    WallDecal(rr, wall, along, Rf(0.7f, 2.2f), s, s, GrimeKind.Splatter, Rf(0f, 360f));
                }
                else
                {
                    float s = Rf(0.7f, 1.2f);
                    WallDecal(rr, wall, along, Rf(0.9f, 1.7f), s, s, GrimeKind.Hands, Rf(-14f, 14f));
                }
            }

            void FloorBlood(float x, float z, float size)
            {
                var rot = Quaternion.Euler(0f, Rf(0f, 360f), 0f) * floorRot;
                if (R() < 0.5) GrimeQuad(grime, "BloodPool", new Vector3(x, FloorY(), z), rot, new Vector2(size, size * Rf(0.7f, 1f)), GrimeKind.Pool);
                else GrimeQuad(grime, "BloodSplatter", new Vector3(x, FloorY(), z), rot, new Vector2(size * 1.2f, size * 1.2f), GrimeKind.Splatter);
            }

            void CeilBlood(Rect rr, int count)
            {
                for (int i = 0; i < count; i++)
                {
                    float sz = Rf(1.0f, 3.0f);
                    var k = R() < 0.5 ? GrimeKind.Pool : GrimeKind.Splatter;
                    GrimeQuad(grime, "CeilBlood", new Vector3(Rf(rr.xMin + 0.5f, rr.xMax - 0.5f), y + 2.94f - (i % 5) * 0.0007f, Rf(rr.yMin + 0.5f, rr.yMax - 0.5f)),
                        Quaternion.Euler(-90f, Rf(0f, 360f), 0f), new Vector2(sz, sz * Rf(0.6f, 1f)), k);
                }
            }

            // 문 앞 장면: 문으로 이어지는 끌린 자국과 끝의 웅덩이 (건물 전체의 문에 걸쳐)
            foreach (var e in Edges)
            {
                if (e.open || R() > 0.30) continue;
                bool alongX = e.vertical;   // 세로 벽(x 일정)에 난 문은 x축 방향으로 지난다
                float len = Rf(2.5f, 4.5f), dir = R() < 0.5 ? 1f : -1f;
                var c = new Vector3(e.x + (alongX ? dir * len * 0.5f : 0f), FloorY(), e.z + (alongX ? 0f : dir * len * 0.5f));
                float yaw = alongX ? (dir > 0 ? 0f : 180f) : (dir > 0 ? 270f : 90f);   // 굵은 쪽(텍스처 왼쪽)이 문 쪽
                GrimeQuad(grime, "DoorSmear", c, Quaternion.Euler(0f, yaw, 0f) * floorRot, new Vector2(len, Rf(0.7f, 1.1f)), GrimeKind.Smear);
                var end = new Vector3(e.x + (alongX ? dir * len : 0f), FloorY(), e.z + (alongX ? 0f : dir * len));
                GrimeQuad(grime, "DoorPool", end, Quaternion.Euler(0f, Rf(0f, 360f), 0f) * floorRot, new Vector2(Rf(1.0f, 1.8f), Rf(0.8f, 1.4f)), GrimeKind.Pool);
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
                    CeilBlood(r, Mathf.RoundToInt(r.width / 9f));
                    for (float x = r.xMin + Rf(1f, 3f); x < r.xMax - 1f; x += Rf(1.6f, 3.6f))
                    {
                        double roll = R();
                        if (roll < 0.25) FloorBlood(x, zc + Rf(-1.4f, 1.4f), Rf(1.2f, 3.0f));
                        else if (roll < 0.45)   // 끌린 자국: 복도를 따라 길게
                        {
                            float len = Rf(3.5f, 9f);
                            GrimeQuad(grime, "BloodTrail", new Vector3(x + len * 0.5f, FloorY(), zc + Rf(-1.1f, 1.1f)),
                                Quaternion.Euler(0f, (R() < 0.5 ? 0f : 180f) + Rf(-7f, 7f), 0f) * floorRot, new Vector2(len, Rf(0.6f, 1.1f)), GrimeKind.Smear);
                        }
                        else if (roll < 0.75)   // 복도의 긴 벽 두 면: 흐른 줄기(밑에 웅덩이), 튄 자국, 손자국
                        {
                            bool south = R() < 0.5;
                            int wall = south ? 0 : 1;
                            double wr = R();
                            if (wr < 0.45)
                            {
                                float h = Rf(1.2f, 2.7f), w = Rf(0.9f, 2.0f);
                                WallDecal(r, wall, x, 2.95f - h * 0.5f, w, h, GrimeKind.Drips);
                                GrimeQuad(grime, "BloodPool", new Vector3(x, FloorY(), south ? r.yMin + 0.55f : r.yMax - 0.55f),
                                    Quaternion.Euler(0f, Rf(0f, 360f), 0f) * floorRot, new Vector2(Rf(0.9f, 1.7f), Rf(0.7f, 1.3f)), GrimeKind.Pool);
                            }
                            else if (wr < 0.75) { float s = Rf(0.9f, 2.0f); WallDecal(r, wall, x, Rf(0.7f, 2.2f), s, s, GrimeKind.Splatter, Rf(0f, 360f)); }
                            else { float s = Rf(0.7f, 1.2f); WallDecal(r, wall, x, Rf(0.9f, 1.7f), s, s, GrimeKind.Hands, Rf(-14f, 14f)); }
                        }
                        // 나머지는 일부러 깨끗한 구간
                    }
                    continue;
                }

                // 방: 면적에 비례해 바닥 웅덩이·튄 자국, 네 벽, 천장
                float area = r.width * r.height;
                int floorSpots = Mathf.Clamp(Mathf.RoundToInt(area / 16f) + (int)Rf(1f, 3f), 2, 8);
                for (int i = 0; i < floorSpots; i++)
                    FloorBlood(Rf(r.xMin + 0.9f, r.xMax - 0.9f), Rf(r.yMin + 0.9f, r.yMax - 0.9f), Rf(0.9f, 2.4f));
                int wallSpots = 3 + (int)(area / 14f);
                for (int i = 0; i < wallSpots; i++) WallBlood(r);
                CeilBlood(r, 1 + (int)(area / 40f));
                if (R() < 0.35)   // 방 안에서 끌려간 자국
                {
                    float len = Rf(2.5f, Mathf.Max(3f, r.width * 0.6f));
                    GrimeQuad(grime, "BloodTrail", new Vector3(Rf(r.xMin + len * 0.5f + 0.5f, r.xMax - len * 0.5f - 0.5f), FloorY(), Rf(r.yMin + 1f, r.yMax - 1f)),
                        Quaternion.Euler(0f, R() < 0.5 ? 0f : 180f, 0f) * floorRot, new Vector2(len, Rf(0.6f, 1.0f)), GrimeKind.Smear);
                }
            }
        }
    }
}
