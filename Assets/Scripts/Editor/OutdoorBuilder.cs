using System.Collections.Generic;
using Escape.Core;
using UnityEditor;
using UnityEngine;

namespace Escape.EditorTools
{
    /// <summary>
    /// 창밖 풍경: 별이 가득한 밤하늘에 푸른 달과 붉은 달이 함께 떠 있고, 건물 둘레는 눈 덮인 땅과 눈을 이고 선 소나무·마른 나무 숲이다.
    /// 하늘은 코드로 그린 위경도 텍스처(스카이박스)이고, 땅과 나무는 코드로 만든 메시다 (모델 필요 없음).
    /// 실내 안개가 바깥을 까맣게 지우지 않도록 안개를 받지 않는 전용 셰이더(Escape/OutdoorUnlit)를 쓰고, 멀수록 하늘빛으로 옅어진다.
    /// 길찾기 굽기에서는 통째로 뺀다 (NavMeshModifier.ignoreFromBuild).
    /// </summary>
    public static partial class Week1SceneBuilder
    {
        const string SkyTexPath = "Assets/Textures/Hospital/NightSky.png";
        const string SnowTexPath = "Assets/Textures/Hospital/SnowGround.png";
        static readonly Color HazeColor = new Color(0.05f, 0.09f, 0.17f);

        class MeshAcc
        {
            public List<Vector3> v = new List<Vector3>();
            public List<int> t = new List<int>();
            public List<Color> c = new List<Color>();
            public List<Vector2> uv = new List<Vector2>();
        }

        static void BuildOutdoors()
        {
            var root = new GameObject("Outdoors");
            root.AddComponent<Unity.AI.Navigation.NavMeshModifier>().ignoreFromBuild = true;

            RenderSettings.skybox = BuildSkyMaterial();

            var shader = Shader.Find("Escape/OutdoorUnlit");
            if (shader == null) { Debug.LogError("[OutdoorBuilder] Escape/OutdoorUnlit 셰이더를 찾을 수 없다"); return; }
            var snowMat = OutdoorMat("OutdoorSnow", shader, EnsureSnowTexture(), new Color(0.3f, 0.38f, 0.54f));
            var treeMat = OutdoorMat("OutdoorTree", shader, null, Color.white);

            BuildSnowGround(root.transform, snowMat);
            int trees = BuildForest(root.transform, treeMat);
            Debug.Log($"[OutdoorBuilder] 나무 {trees}그루, 하늘 {SkyTexPath}");
        }

        static Material OutdoorMat(string name, Shader shader, Texture2D tex, Color tint)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            if (tex != null) m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", tint);
            m.SetColor("_Haze", HazeColor);
            m.SetFloat("_HazeStart", 40f);
            m.SetFloat("_HazeEnd", 300f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---------- 하늘 ----------

        static Material BuildSkyMaterial()
        {
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(SkyTexPath) == null) WriteSkyTexture(SkyTexPath);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(SkyTexPath);
            string path = $"{MatDir}/NightSky.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Skybox/Panoramic")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_MainTex", tex);
            m.SetFloat("_Exposure", 1f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void WriteSkyTexture(string path)
        {
            const int W = 4096, H = 2048;
            var px = new Color[W * H];
            var rng = new System.Random(5150);
            float Rnd() => (float)rng.NextDouble();

            float[] lon = new float[W], sinL = new float[W], cosL = new float[W];
            for (int x = 0; x < W; x++) { lon[x] = (x + 0.5f) / W * Mathf.PI * 2f; sinL[x] = Mathf.Sin(lon[x]); cosL[x] = Mathf.Cos(lon[x]); }

            // 바탕: 천정은 거의 검은 남색, 지평선 쪽은 옅은 푸른 기운. 은하수 띠를 은은하게
            var zen = new Color(0.006f, 0.01f, 0.036f);
            var mid = new Color(0.02f, 0.034f, 0.09f);
            var hor = HazeColor;
            var mwN = new Vector3(0.35f, 0.8f, 0.5f).normalized;
            for (int y = 0; y < H; y++)
            {
                float e = ((y + 0.5f) / H - 0.5f) * Mathf.PI;   // 위가 +90도
                float se = Mathf.Sin(e), ce = Mathf.Cos(e);
                Color baseC;
                if (e >= 0f)
                {
                    float t = Mathf.Pow(e / (Mathf.PI * 0.5f), 0.6f);
                    baseC = t < 0.5f ? Color.Lerp(hor, mid, t * 2f) : Color.Lerp(mid, zen, (t - 0.5f) * 2f);
                }
                else baseC = hor;
                for (int x = 0; x < W; x++)
                {
                    var c = baseC;
                    if (e > -0.05f)
                    {
                        var d = new Vector3(ce * cosL[x], se, ce * sinL[x]);
                        float dist = Mathf.Abs(Vector3.Dot(d, mwN));
                        float band = Mathf.Exp(-(dist * dist) / 0.025f);
                        if (band > 0.02f)
                        {
                            float n = Mathf.PerlinNoise(lon[x] * 3.5f, e * 3.5f + 10f) * 0.65f + Mathf.PerlinNoise(lon[x] * 11f, e * 11f) * 0.35f;
                            float k = band * Mathf.Clamp01(n * 1.4f - 0.15f) * 0.14f;
                            c += new Color(0.5f, 0.6f, 0.95f) * k;
                        }
                    }
                    px[y * W + x] = c;
                }
            }

            void AddPx(int x, int y, Color add)
            {
                if (y < 0 || y >= H) return;
                x = ((x % W) + W) % W;
                var c = px[y * W + x];
                px[y * W + x] = new Color(c.r + add.r, c.g + add.g, c.b + add.b, 1f);
            }

            // 별: 아주 많이, 작고 흐린 별부터 크고 밝은 별까지. 색은 푸른 흰색·흰색·노란색·붉은 기운
            Color[] tints = { new Color(0.75f, 0.85f, 1f), Color.white, new Color(1f, 0.93f, 0.75f), new Color(1f, 0.7f, 0.6f), new Color(0.7f, 0.8f, 1f) };
            int starCount = 14000;
            for (int i = 0; i < starCount; i++)
            {
                float se = Mathf.Lerp(-0.1f, 1f, Rnd());
                float e = Mathf.Asin(se), ce = Mathf.Max(0.12f, Mathf.Cos(e));
                int sx = (int)(Rnd() * W), sy = (int)((e / Mathf.PI + 0.5f) * H);
                float b = Mathf.Pow(Rnd(), 3.2f);
                bool bright = b > 0.82f;
                float rad = 0.55f + b * 1.1f;
                var tint = tints[rng.Next(tints.Length)];
                int span = bright ? 6 : 2;
                for (int dy = -span; dy <= span; dy++)
                    for (int dx = -span * 3; dx <= span * 3; dx++)
                    {
                        float ex = dx * ce;   // 극 쪽에서 가로로 늘어나는 것을 보정
                        float r2 = ex * ex + dy * dy;
                        float core = Mathf.Exp(-r2 / (rad * rad)) * (0.35f + b * 1.1f);
                        float glow = bright ? Mathf.Exp(-r2 / 14f) * 0.22f * b : 0f;
                        float k = core + glow;
                        if (k > 0.01f) AddPx(sx + dx, sy + dy, tint * k);
                    }
            }

            // 달: 푸른 달과 붉은 달이 한 쌍으로 하늘에 함께 떠 있다. 어느 방향 창으로 보아도 한 쌍이 보이도록 네 방향에 놓는다
            for (int k = 0; k < 4; k++)
            {
                float cx = (k + 0.5f) / 4f * Mathf.PI * 2f + (Rnd() - 0.5f) * 0.5f;
                float side = (k % 2 == 0) ? 1f : -1f;
                float eb = 0.46f + (Rnd() - 0.5f) * 0.16f;
                DrawMoon(px, W, H, cx, eb, 0.085f + Rnd() * 0.012f, new Color(0.66f, 0.82f, 1f), new Color(0.35f, 0.55f, 1f), 11 + k);
                DrawMoon(px, W, H, cx + side * (0.27f + Rnd() * 0.05f) / Mathf.Cos(eb), eb - 0.07f + (Rnd() - 0.5f) * 0.05f, 0.052f + Rnd() * 0.012f, new Color(0.95f, 0.26f, 0.18f), new Color(1f, 0.22f, 0.12f), 31 + k);
            }

            var t2 = new Texture2D(W, H, TextureFormat.RGBA32, false);
            t2.SetPixels(px);
            System.IO.File.WriteAllBytes(path, t2.EncodeToPNG());
            Object.DestroyImmediate(t2);
            AssetDatabase.ImportAsset(path);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                imp.textureShape = TextureImporterShape.Texture2D;
                imp.mipmapEnabled = false;
                imp.wrapModeU = TextureWrapMode.Repeat;
                imp.wrapModeV = TextureWrapMode.Clamp;
                imp.maxTextureSize = 4096;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }
        }

        /// <summary>위경도 하늘 텍스처에 달 하나를 그린다: 원반(얼룩·분화구·가장자리 어두움)과 바깥 번짐.</summary>
        static void DrawMoon(Color[] px, int W, int H, float lon0, float e0, float angR, Color body, Color glowCol, int seed)
        {
            float ce0 = Mathf.Cos(e0);
            float reach = angR * 3.6f;
            int halfY = Mathf.CeilToInt(reach / Mathf.PI * H) + 2;
            int halfX = Mathf.CeilToInt(reach / ce0 / (Mathf.PI * 2f) * W) + 2;
            int cxp = Mathf.RoundToInt(lon0 / (Mathf.PI * 2f) * W), cyp = Mathf.RoundToInt((e0 / Mathf.PI + 0.5f) * H);
            var m0 = new Vector3(ce0 * Mathf.Cos(lon0), Mathf.Sin(e0), ce0 * Mathf.Sin(lon0));
            var crat = new List<(Vector2 p, float r)>();
            var rr = new System.Random(seed * 7);
            for (int i = 0; i < 9; i++) crat.Add((new Vector2((float)rr.NextDouble() * 1.6f - 0.8f, (float)rr.NextDouble() * 1.6f - 0.8f), 0.06f + (float)rr.NextDouble() * 0.12f));
            float s0 = seed * 3.7f;

            for (int dy = -halfY; dy <= halfY; dy++)
            {
                int y = cyp + dy;
                if (y < 0 || y >= H) continue;
                float e = ((y + 0.5f) / H - 0.5f) * Mathf.PI;
                float se = Mathf.Sin(e), ce = Mathf.Cos(e);
                for (int dx = -halfX; dx <= halfX; dx++)
                {
                    int x = ((cxp + dx) % W + W) % W;
                    float lon = (x + 0.5f) / W * Mathf.PI * 2f;
                    var d = new Vector3(ce * Mathf.Cos(lon), se, ce * Mathf.Sin(lon));
                    float ang = Mathf.Acos(Mathf.Clamp(Vector3.Dot(d, m0), -1f, 1f));
                    if (ang > reach) continue;
                    var c = px[y * W + x];
                    // 바깥 번짐 (후광)
                    float glow = Mathf.Exp(-Mathf.Max(0f, ang - angR) / (angR * 0.85f)) * 0.42f;
                    c += glowCol * glow * 0.55f;
                    if (ang < angR * 1.02f)
                    {
                        float dlon = Mathf.DeltaAngle(lon * Mathf.Rad2Deg, lon0 * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                        float u = -dlon * ce0 / angR, v = (e - e0) / angR;   // 원반 안 좌표 -1..1
                        float r = Mathf.Sqrt(u * u + v * v);
                        float n = Mathf.PerlinNoise(u * 2.4f + s0, v * 2.4f + s0) * 0.55f + Mathf.PerlinNoise(u * 9f + s0, v * 9f + s0) * 0.3f + Mathf.PerlinNoise(u * 30f + s0, v * 30f + s0) * 0.15f;
                        float maria = Mathf.Clamp01((Mathf.PerlinNoise(u * 1.5f + s0 + 5f, v * 1.5f + s0) - 0.5f) * 3f);
                        float shade = 0.62f + 0.55f * n - maria * 0.28f;
                        foreach (var cr in crat)
                        {
                            float cd = Vector2.Distance(new Vector2(u, v), cr.p);
                            if (cd < cr.r) shade -= 0.1f * (1f - cd / cr.r);
                            else if (cd < cr.r * 1.25f) shade += 0.08f;   // 분화구 테두리
                        }
                        float limb = Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Min(1f, r) * Mathf.Min(1f, r)));
                        shade *= 0.55f + 0.45f * limb;
                        var moon = body * Mathf.Clamp(shade, 0.15f, 1.15f);
                        float cover = Mathf.Clamp01((angR - ang) / (angR * 0.035f));
                        c = Color.Lerp(c, new Color(moon.r, moon.g, moon.b, 1f), cover);
                    }
                    px[y * W + x] = new Color(c.r, c.g, c.b, 1f);
                }
            }
        }

        // ---------- 눈 덮인 땅 ----------

        static Texture2D EnsureSnowTexture()
        {
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(SnowTexPath) == null)
            {
                const int N = 512;
                var px = new Color[N * N];
                var rng = new System.Random(909);
                float Tile(float x, float y, float f, float s)   // 이음매 없이 이어지는 잡음
                {
                    float fx = x / N, fy = y / N;
                    float a = Mathf.PerlinNoise(fx * f + s, fy * f + s), b = Mathf.PerlinNoise((fx - 1f) * f + s, fy * f + s);
                    float c = Mathf.PerlinNoise(fx * f + s, (fy - 1f) * f + s), d = Mathf.PerlinNoise((fx - 1f) * f + s, (fy - 1f) * f + s);
                    return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
                }
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float low = Tile(x, y, 4f, 3f), mid = Tile(x, y, 12f, 9f), fine = Tile(x, y, 48f, 21f);
                        float v = 0.84f + (low - 0.5f) * 0.16f + (mid - 0.5f) * 0.1f + (fine - 0.5f) * 0.07f;
                        var c = new Color(v * 0.95f, v * 0.99f, Mathf.Min(1f, v * 1.06f));
                        if (rng.NextDouble() < 0.0016) c += new Color(0.18f, 0.18f, 0.2f);   // 반짝이는 눈 알갱이
                        px[y * N + x] = c;
                    }
                var t = new Texture2D(N, N, TextureFormat.RGBA32, false);
                t.SetPixels(px);
                System.IO.File.WriteAllBytes(SnowTexPath, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(SnowTexPath);
                var imp = AssetImporter.GetAtPath(SnowTexPath) as TextureImporter;
                if (imp != null) { imp.wrapMode = TextureWrapMode.Repeat; imp.mipmapEnabled = true; imp.SaveAndReimport(); }
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(SnowTexPath);
        }

        static float DistToBuilding(float x, float z)
        {
            float dx = Mathf.Max(0f, Mathf.Max(-x, x - TowerLayout.SpanX));
            float dz = Mathf.Max(0f, Mathf.Max(-z, z - TowerLayout.SpanZ));
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>눈 덮인 땅의 높이: 건물 가까이는 평평하고(창 아래 눈더미), 멀어지면 완만한 눈 언덕이 진다.</summary>
        static float SnowHeight(float x, float z)
        {
            float d = DistToBuilding(x, z);
            float amp = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5f, 22f, d)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(30f, 40f, d)));
            float h = (Mathf.PerlinNoise(x * 0.045f + 40f, z * 0.045f + 40f) - 0.5f) * 1.8f + (Mathf.PerlinNoise(x * 0.16f, z * 0.16f) - 0.5f) * 0.4f;
            return -0.03f + h * amp;
        }

        static void BuildSnowGround(Transform parent, Material mat)
        {
            var m = new MeshAcc();
            const float cell = 2f, ext = 40f;
            float x0 = -ext, x1 = TowerLayout.SpanX + ext, z0 = -ext, z1 = TowerLayout.SpanZ + ext;
            for (float x = x0; x < x1 - 0.01f; x += cell)
                for (float z = z0; z < z1 - 0.01f; z += cell)
                {
                    // 건물 자리(지하층이 있다)는 비운다
                    if (x >= -0.01f && x + cell <= TowerLayout.SpanX + 0.01f && z >= -0.01f && z + cell <= TowerLayout.SpanZ + 0.01f) continue;
                    int i = m.v.Count;
                    m.v.Add(new Vector3(x, SnowHeight(x, z), z));
                    m.v.Add(new Vector3(x, SnowHeight(x, z + cell), z + cell));
                    m.v.Add(new Vector3(x + cell, SnowHeight(x + cell, z + cell), z + cell));
                    m.v.Add(new Vector3(x + cell, SnowHeight(x + cell, z), z));
                    foreach (var v in new[] { m.v[i], m.v[i + 1], m.v[i + 2], m.v[i + 3] }) { m.uv.Add(new Vector2(v.x / 7f, v.z / 7f)); m.c.Add(Color.white); }
                    m.t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
                }
            // 먼 땅: 평평한 큰 판 네 장
            float yFar = -0.03f, lo = -400f, hi = 400f;
            void Far(float ax, float az, float bx, float bz)
            {
                int i = m.v.Count;
                m.v.Add(new Vector3(ax, yFar, az)); m.v.Add(new Vector3(ax, yFar, bz)); m.v.Add(new Vector3(bx, yFar, bz)); m.v.Add(new Vector3(bx, yFar, az));
                for (int k = 0; k < 4; k++) { m.uv.Add(new Vector2(m.v[i + k].x / 7f, m.v[i + k].z / 7f)); m.c.Add(Color.white); }
                m.t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            Far(lo, lo, x0, hi); Far(x1, lo, hi, hi); Far(x0, lo, x1, z0); Far(x0, z1, x1, hi);
            MakeMeshObject(parent, "SnowGround", m, mat);
        }

        static GameObject MakeMeshObject(Transform parent, string name, MeshAcc m, Material mat)
        {
            var mesh = new Mesh { name = name };
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(m.v);
            mesh.SetUVs(0, m.uv);
            mesh.SetColors(m.c);
            mesh.SetTriangles(m.t, 0);
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        // ---------- 숲 ----------

        /// <summary>나뭇가지·줄기·솔잎 한 층 (밑이 넓고 위가 좁은 뿔대). 양면 그리기라 감는 방향은 상관없다.</summary>
        static void AddFrustum(MeshAcc m, Vector3 baseC, Vector3 axis, float h, float r0, float r1, int seg, Color c0, Color c1)
        {
            axis = axis.normalized;
            var u = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.95f ? Vector3.right : Vector3.up).normalized;
            var w = Vector3.Cross(axis, u);
            int i = m.v.Count;
            for (int k = 0; k < seg; k++)
            {
                float a = k / (float)seg * Mathf.PI * 2f;
                var dir = u * Mathf.Cos(a) + w * Mathf.Sin(a);
                m.v.Add(baseC + dir * r0); m.c.Add(c0); m.uv.Add(Vector2.zero);
                m.v.Add(baseC + axis * h + dir * r1); m.c.Add(c1); m.uv.Add(Vector2.zero);
            }
            for (int k = 0; k < seg; k++)
            {
                int a0 = i + k * 2, a1 = i + k * 2 + 1, b0 = i + ((k + 1) % seg) * 2, b1 = i + ((k + 1) % seg) * 2 + 1;
                m.t.AddRange(new[] { a0, a1, b1, a0, b1, b0 });
            }
        }

        static void AddPine(MeshAcc m, Vector3 p, float H, float R, System.Random rng)
        {
            var bark = new Color(0.01f, 0.008f, 0.008f);
            var needle = new Color(0.003f + (float)rng.NextDouble() * 0.003f, 0.009f, 0.01f);
            var snow = new Color(0.075f, 0.1f, 0.17f);   // 달빛 받은 눈 (밤이라 어둡고 푸르다)
            AddFrustum(m, p, Vector3.up, H * 0.3f, 0.3f * R * 0.35f, 0.16f * R * 0.35f, 6, bark, bark);
            for (int i = 0; i < 5; i++)
            {
                float y0 = H * 0.12f + i * H * 0.16f, hh = H * (0.36f - i * 0.025f), rr = R * (1f - i * 0.17f);
                var lowTop = Color.Lerp(needle, snow, 0.55f);
                AddFrustum(m, p + Vector3.up * y0, Vector3.up, hh * 0.5f, rr, rr * 0.5f, 8, needle, lowTop);
                AddFrustum(m, p + Vector3.up * (y0 + hh * 0.5f), Vector3.up, hh * 0.5f, rr * 0.5f, 0f, 8, lowTop, snow);
            }
        }

        static void AddDeadTree(MeshAcc m, Vector3 p, float H, System.Random rng)
        {
            float Rn() => (float)rng.NextDouble();
            var bark = new Color(0.05f, 0.04f, 0.04f);
            var dust = new Color(0.05f, 0.065f, 0.1f);
            float lean = (Rn() - 0.5f) * 0.18f;
            var axis = new Vector3(lean, 1f, (Rn() - 0.5f) * 0.18f);
            AddFrustum(m, p, axis, H, 0.3f, 0.05f, 6, bark, dust);
            int branches = 6 + rng.Next(4);
            for (int i = 0; i < branches; i++)
            {
                float t = 0.3f + Rn() * 0.65f;
                var bp = p + axis.normalized * (H * t);
                float az = Rn() * Mathf.PI * 2f, pitch = (25f + Rn() * 35f) * Mathf.Deg2Rad;
                var bd = new Vector3(Mathf.Cos(az) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Sin(az) * Mathf.Cos(pitch));
                float len = H * (0.45f - t * 0.3f) * (0.7f + Rn() * 0.5f);
                AddFrustum(m, bp, bd, len, 0.07f * (1.1f - t), 0.012f, 4, bark, dust);
                // 잔가지 둘
                for (int k = 0; k < 2; k++)
                {
                    var sp = bp + bd * (len * (0.45f + 0.3f * k));
                    float az2 = az + (k == 0 ? 0.7f : -0.8f);
                    var sd = new Vector3(Mathf.Cos(az2) * 0.6f, 0.8f, Mathf.Sin(az2) * 0.6f);
                    AddFrustum(m, sp, sd, len * 0.45f, 0.03f, 0.006f, 3, bark, dust);
                }
            }
        }

        static int BuildForest(Transform parent, Material mat)
        {
            var rng = new System.Random(7070);
            var chunks = new Dictionary<(int, int), MeshAcc>();
            const float spacing = 8f, minDist = 12f;
            float x0 = -170f, x1 = TowerLayout.SpanX + 170f, z0 = -170f, z1 = TowerLayout.SpanZ + 170f;
            int count = 0;
            for (float x = x0; x < x1; x += spacing)
                for (float z = z0; z < z1; z += spacing)
                {
                    float px = x + ((float)rng.NextDouble() - 0.5f) * spacing * 0.9f, pz = z + ((float)rng.NextDouble() - 0.5f) * spacing * 0.9f;
                    if (DistToBuilding(px, pz) < minDist) continue;
                    // 숲이 짙은 곳과 트인 곳
                    float keep = 0.18f + 0.75f * Mathf.PerlinNoise(px * 0.022f + 5f, pz * 0.022f + 5f);
                    if (rng.NextDouble() > keep) continue;
                    var key = (Mathf.FloorToInt(px / 70f), Mathf.FloorToInt(pz / 70f));
                    if (!chunks.TryGetValue(key, out var m)) chunks[key] = m = new MeshAcc();
                    var pos = new Vector3(px, SnowHeight(px, pz) - 0.05f, pz);
                    if (rng.NextDouble() < 0.7) AddPine(m, pos, 7f + (float)rng.NextDouble() * 10f, 1.8f + (float)rng.NextDouble() * 1.6f, rng);
                    else AddDeadTree(m, pos, 6f + (float)rng.NextDouble() * 6f, rng);
                    count++;
                }
            foreach (var kv in chunks) MakeMeshObject(parent, $"Forest_{kv.Key.Item1}_{kv.Key.Item2}", kv.Value, mat);
            return count;
        }
    }
}
