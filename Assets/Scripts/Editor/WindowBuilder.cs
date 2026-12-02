using System.Collections.Generic;
using Escape.Core;
using UnityEditor;
using UnityEngine;

namespace Escape.EditorTools
{
    /// <summary>
    /// 바깥벽의 진짜 창. 벽에 구멍(턱 0.9m ~ 윗머리 2.5m)을 내고, 철제 창틀과 군데군데 깨진 유리를 끼운다.
    /// 가까이 가서 들여다보면 밖의 하늘·달·눈 덮인 숲이 보인다 (OutdoorBuilder). 유리 자리에는 보이지 않는 충돌체가 있어 밖으로 나갈 수 없다.
    /// </summary>
    public static partial class Week1SceneBuilder
    {
        const float WindowW = 1.3f, WindowSill = 0.9f, WindowTop = 2.5f;

        /// <summary>바깥벽에 닿은 방마다 창 자리. 문(정문, 승강기, 전기실) 자리는 피한다.</summary>
        static List<(int room, char wall, float at)> WindowSpotList()
        {
            var spots = new List<(int room, char wall, float at)>();
            for (int room = 0; room < TowerLayout.RoomsPerFloor; room++)
            {
                if (TowerLayout.IsCorridorRoom(room) || TowerLayout.IsVoidRoom(room)) continue;
                Rect r = TowerLayout.RoomRect(room);
                if (r.yMin <= 0.01f)
                    foreach (float t in new[] { 0.25f, 0.75f }) if (!(room == TowerLayout.ExitRoom && Mathf.Abs(r.xMin + r.width * t - r.center.x) < 2.6f)) spots.Add((room, 'S', r.xMin + r.width * t));
                if (r.yMax >= TowerLayout.SpanZ - 0.01f)
                    foreach (float t in new[] { 0.25f, 0.75f }) if (!(room == TowerLayout.StartRoom && Mathf.Abs(r.xMin + r.width * t - r.center.x) < 2.6f)) spots.Add((room, 'N', r.xMin + r.width * t));
                if (r.xMin <= 0.01f) spots.Add((room, 'W', r.center.y + (room == 0 ? 3.2f : 0f)));   // 3층 전기실 문(z=4) 자리를 피한다
                if (r.xMax >= TowerLayout.SpanX - 0.01f) spots.Add((room, 'E', r.center.y));
            }
            return spots;
        }

        /// <summary>한 층의 바깥벽 줄에 창 구멍을 낸다 (벽 줄 만들기 전에 부른다).</summary>
        static void AddWindowGaps(int floor, System.Action<bool, float, float, float> addGap)
        {
            if (floor < TowerLayout.GroundFloor) return;
            foreach (var s in WindowSpotList())
            {
                if (!RoomThemes.Get(floor, s.room).windowed) continue;
                switch (s.wall)
                {
                    case 'S': addGap(false, 0f, s.at, WindowW); break;
                    case 'N': addGap(false, TowerLayout.SpanZ, s.at, WindowW); break;
                    case 'W': addGap(true, 0f, s.at, WindowW); break;
                    default: addGap(true, TowerLayout.SpanX, s.at, WindowW); break;
                }
            }
        }

        static bool IsWindowGap(float w) => Mathf.Abs(w - WindowW) < 0.001f;

        /// <summary>창 구멍 아래(턱)와 위(윗머리) 벽을 채운다.</summary>
        static void WindowWallBand(Transform root, float y, bool vertical, float line, float c, float w, float h0, float h1)
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Wall";
            wall.transform.SetParent(root);
            float h = h1 - h0;
            wall.transform.position = vertical ? new Vector3(line, y + h0 + h * 0.5f, c) : new Vector3(c, y + h0 + h * 0.5f, line);
            wall.transform.localScale = vertical ? new Vector3(WallThick, h, w) : new Vector3(w, h, WallThick);
            wall.GetComponent<Renderer>().sharedMaterial = WallMaterialFor(w);
            AddWallSkins(y, vertical, line, c - w * 0.5f, c + w * 0.5f, h0, h1);
        }

        static Material GlassMaterial(bool cracked)
        {
            string name = cracked ? "WindowGlassCracked" : "WindowGlassDirty";
            string texPath = $"{DecayTexDir}/{name}.png";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(texPath) == null) WriteGlassTexture(cracked, texPath);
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
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", 5f);
            mat.SetFloat("_DstBlend", 10f);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetShaderPassEnabled("ShadowCaster", false);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", 0.85f);
            mat.SetFloat("_EnvironmentReflections", 0f);
            mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>때 낀 유리 (아주 옅게 뿌옇다) / 금 간 유리 (방사형 금이 하얗게 비친다).</summary>
        static void WriteGlassTexture(bool cracked, string path)
        {
            const int N = 256;
            var px = new Color[N * N];
            var rng = new System.Random(cracked ? 4242 : 2424);
            float seed = (float)rng.NextDouble() * 50f;
            // 금: 충격점에서 뻗는 가는 선들과 그 사이를 잇는 거미줄 고리
            var lines = new List<(Vector2 a, Vector2 b)>();
            if (cracked)
            {
                var hit = new Vector2(0.25f + (float)rng.NextDouble() * 0.5f, 0.25f + (float)rng.NextDouble() * 0.5f);
                int rays = 9 + rng.Next(4);
                for (int i = 0; i < rays; i++)
                {
                    float ang = (float)(i / (float)rays * Mathf.PI * 2f + rng.NextDouble() * 0.4f);
                    var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                    Vector2 p = hit; float len = 0.35f + (float)rng.NextDouble() * 0.8f;
                    for (float d = 0f; d < len; d += 0.06f)
                    {
                        var q = p + dir * 0.06f + new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 0.02f;
                        lines.Add((p, q)); p = q;
                    }
                }
                for (int ring = 1; ring <= 3; ring++)
                    for (int i = 0; i < 14; i++)
                    {
                        float a0 = i / 14f * Mathf.PI * 2f, a1 = (i + 1) / 14f * Mathf.PI * 2f;
                        float r0 = ring * 0.1f + (float)rng.NextDouble() * 0.015f, r1 = ring * 0.1f + (float)rng.NextDouble() * 0.015f;
                        if (rng.NextDouble() < 0.7) lines.Add((hit + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r0, hit + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r1));
                    }
            }
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    var uv = new Vector2(x / (float)N, y / (float)N);
                    float dirt = Mathf.PerlinNoise(uv.x * 5f + seed, uv.y * 5f + seed) * 0.6f + Mathf.PerlinNoise(uv.x * 22f + seed, uv.y * 22f + seed) * 0.4f;
                    float al = 0.05f + Mathf.Pow(dirt, 2.2f) * 0.38f;      // 가장자리와 군데군데 더 뿌옇다
                    al += Mathf.Max(0f, 0.55f - Mathf.Min(Mathf.Min(uv.x, 1f - uv.x), Mathf.Min(uv.y, 1f - uv.y)) * 5f) * 0.25f;
                    Color col = new Color(0.5f, 0.58f, 0.62f);
                    if (cracked)
                    {
                        float md = 1f;
                        foreach (var l in lines)
                        {
                            Vector2 ab = l.b - l.a; float t = Mathf.Clamp01(Vector2.Dot(uv - l.a, ab) / Mathf.Max(1e-5f, ab.sqrMagnitude));
                            md = Mathf.Min(md, Vector2.Distance(uv, l.a + ab * t));
                        }
                        float crack = Mathf.Clamp01(1f - md / 0.0075f);
                        al = Mathf.Max(al, crack * 0.8f);
                        col = Color.Lerp(col, new Color(0.85f, 0.92f, 1f), crack);
                    }
                    col.a = Mathf.Clamp01(al);
                    px[y * N + x] = col;
                }
            var t2 = new Texture2D(N, N, TextureFormat.RGBA32, false);
            t2.SetPixels(px);
            System.IO.File.WriteAllBytes(path, t2.EncodeToPNG());
            Object.DestroyImmediate(t2);
            AssetDatabase.ImportAsset(path);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null) { imp.alphaIsTransparency = true; imp.wrapMode = TextureWrapMode.Clamp; imp.SaveAndReimport(); }
        }

        /// <summary>창틀·유리·달빛을 단다.</summary>
        static int BuildWindows(Transform root)
        {
            var frameMat = GetOrCreateMat("WindowFrame", new Color(0.2f, 0.22f, 0.25f));
            frameMat.SetColor("_BaseColor", new Color(0.2f, 0.22f, 0.25f));
            frameMat.SetFloat("_Metallic", 0.4f);
            frameMat.SetFloat("_Smoothness", 0.3f);
            frameMat.SetFloat("_EnvironmentReflections", 0f);
            frameMat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            EditorUtility.SetDirty(frameMat);
            var glassCracked = GlassMaterial(true);
            var glassDirty = GlassMaterial(false);

            var spots = WindowSpotList();
            var rng = new System.Random(8800);
            int count = 0;
            for (int f = TowerLayout.GroundFloor; f < TowerLayout.Floors; f++)
            {
                float y = TowerLayout.FloorY(f) + (WindowSill + WindowTop) * 0.5f;
                float hh = WindowTop - WindowSill;
                foreach (var s in spots)
                {
                    if (!RoomThemes.Get(f, s.room).windowed) continue;
                    Vector3 c, inward;
                    switch (s.wall)
                    {
                        case 'S': c = new Vector3(s.at, y, 0f); inward = Vector3.forward; break;
                        case 'N': c = new Vector3(s.at, y, TowerLayout.SpanZ); inward = Vector3.back; break;
                        case 'W': c = new Vector3(0f, y, s.at); inward = Vector3.right; break;
                        default: c = new Vector3(TowerLayout.SpanX, y, s.at); inward = Vector3.left; break;
                    }
                    bool alongX = s.wall == 'S' || s.wall == 'N';
                    Vector3 along = alongX ? Vector3.right : Vector3.forward;
                    var win = new GameObject("Window").transform;
                    win.SetParent(root);

                    void Bar(float a, float v, float sa, float sv, float depth, float off)
                    {
                        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        go.name = "Frame";
                        go.transform.SetParent(win);
                        go.transform.position = c + along * a + Vector3.up * v + inward * off;
                        go.transform.localScale = alongX ? new Vector3(sa, sv, depth) : new Vector3(depth, sv, sa);
                        go.GetComponent<Renderer>().sharedMaterial = frameMat;
                        Object.DestroyImmediate(go.GetComponent<Collider>());
                    }
                    const float th = 0.07f, dp = 0.12f;
                    Bar(-(WindowW - th) * 0.5f, 0f, th, hh, dp, 0f);      // 좌우 틀
                    Bar((WindowW - th) * 0.5f, 0f, th, hh, dp, 0f);
                    Bar(0f, (hh - th) * 0.5f, WindowW, th, dp, 0f);       // 위아래 틀
                    Bar(0f, -(hh - th) * 0.5f, WindowW, th, dp, 0f);
                    Bar(0f, 0f, th, hh, dp * 0.8f, 0f);                   // 가운데 세로살
                    Bar(0f, -0.255f, WindowW, th * 0.8f, dp * 0.8f, 0f);  // 가로살 두 개
                    Bar(0f, 0.255f, WindowW, th * 0.8f, dp * 0.8f, 0f);
                    // 안쪽 창턱
                    Bar(0f, -(hh * 0.5f) - 0.02f, WindowW + 0.2f, 0.05f, 0.34f, 0.08f);

                    // 유리 6장: 일부는 깨져 없고, 일부는 금이 갔고, 나머지는 때가 꼈다
                    for (int col = -1; col <= 1; col += 2)
                        for (int row = -1; row <= 1; row++)
                        {
                            double roll = rng.NextDouble();
                            if (roll < 0.34) continue;   // 깨져 나간 칸: 밖이 그대로 보인다
                            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                            q.name = "Glass";
                            q.transform.SetParent(win);
                            q.transform.position = c + along * (col * 0.3075f) + Vector3.up * (row * 0.51f) + inward * 0.01f;
                            q.transform.rotation = Quaternion.LookRotation(-inward, Vector3.up);   // 쿼드의 보이는 면이 방 안쪽을 향하게
                            q.transform.localScale = new Vector3(0.545f, 0.44f, 1f);
                            q.GetComponent<Renderer>().sharedMaterial = roll < 0.7 ? glassCracked : glassDirty;
                            Object.DestroyImmediate(q.GetComponent<Collider>());
                        }

                    // 밖으로 나갈 수 없게 보이지 않는 막이
                    var blocker = new GameObject("WindowBlocker");
                    blocker.transform.SetParent(win);
                    blocker.transform.position = c;
                    var bc = blocker.AddComponent<BoxCollider>();
                    bc.size = alongX ? new Vector3(WindowW, hh, 0.3f) : new Vector3(0.3f, hh, WindowW);

                    // 달빛: 대부분 푸른 달, 일부는 붉은 달빛
                    var lg = new GameObject("Moonlight").AddComponent<Light>();
                    lg.transform.SetParent(win);
                    lg.transform.position = c + inward * 1.0f + Vector3.down * 0.2f;
                    lg.type = LightType.Point;
                    lg.range = 7f;
                    bool red = rng.NextDouble() < 0.3;
                    lg.intensity = red ? 0.6f : 0.8f;
                    lg.color = red ? new Color(1f, 0.36f, 0.3f) : new Color(0.55f, 0.7f, 1f);
                    lg.shadows = LightShadows.None;
                    count++;
                }
            }
            return count;
        }
    }
}
