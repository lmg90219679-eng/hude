using UnityEngine; using UnityEngine.Rendering; using UnityEngine.Rendering.Universal; using System.Linq; using System.Text; using System.Collections.Generic;
public static class GfxAudit {
  public static string Go() {
    var sb = new StringBuilder();
    var mfs = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include);
    long tris = 0, verts = 0; var meshes = new HashSet<Mesh>(); int noMesh = 0;
    foreach (var m in mfs) { if (m.sharedMesh == null) { noMesh++; continue; } meshes.Add(m.sharedMesh); }
    foreach (var m in mfs) if (m.sharedMesh != null && m.GetComponent<Renderer>() is Renderer r && r.enabled) { tris += m.sharedMesh.triangles.Length / 3; }
    var smr = Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include);
    long smrTris = smr.Where(s => s.sharedMesh != null).Sum(s => (long)s.sharedMesh.triangles.Length / 3);
    sb.AppendLine($"MeshFilters={mfs.Length} uniqueMeshes={meshes.Count} nullMesh={noMesh} sceneTris(all)={tris:N0} skinnedRenderers={smr.Length} skinnedTrisTotal={smrTris:N0} (skinned per type ~{(smr.Length>0?smrTris/smr.Length:0):N0})");
    // 메시별 최대 삼각형
    var big = meshes.OrderByDescending(m => m.triangles.Length).Take(8).Select(m => $"{m.name}:{m.triangles.Length/3}");
    sb.AppendLine("top meshes tris: " + string.Join(", ", big));
    // 소품 프리팹당 삼각형 (이름별)
    var byName = new Dictionary<string,(int n,int tri)>();
    foreach (var m in mfs) if (m.sharedMesh != null && m.sharedMesh.name.Length > 0) { var k = m.sharedMesh.name; var tc = m.sharedMesh.triangles.Length/3; byName[k] = byName.TryGetValue(k, out var v) ? (v.n+1, tc) : (1, tc); }
    var heavy = byName.Where(kv => kv.Value.tri >= 20000).OrderByDescending(kv => kv.Value.n * (long)kv.Value.tri).Take(8).Select(kv => $"{kv.Key} x{kv.Value.n} @{kv.Value.tri}");
    sb.AppendLine("heavy (>=20k tri) by total: " + string.Join(" | ", heavy));
    // 재질/텍스처
    var rs = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include);
    var mats = new HashSet<Material>(); foreach (var r in rs) foreach (var m in r.sharedMaterials) if (m != null) mats.Add(m);
    var texs = new HashSet<Texture>(); foreach (var m in mats) foreach (var n in m.GetTexturePropertyNames()) { var t = m.GetTexture(n); if (t != null) texs.Add(t); }
    long texBytes = 0; int over2k = 0, over4k = 0;
    foreach (var t in texs) { texBytes += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(t); if (t.width >= 4096 || t.height >= 4096) over4k++; else if (t.width >= 2048 || t.height >= 2048) over2k++; }
    sb.AppendLine($"renderers={rs.Length} materials={mats.Count} textures={texs.Count} texMem={texBytes/1048576f:F0}MB tex4096={over4k} tex2048={over2k}");
    var shaders = mats.GroupBy(m => m.shader.name).OrderByDescending(g => g.Count()).Take(6).Select(g => $"{g.Key}:{g.Count()}");
    sb.AppendLine("shaders: " + string.Join(", ", shaders));
    var pinkMats = mats.Where(m => m.shader.name.Contains("Error") || m.shader.name == "Hidden/InternalErrorShader").Select(m => m.name).ToArray();
    sb.AppendLine("error-shader materials: " + pinkMats.Length + " " + string.Join(",", pinkMats.Take(5)));
    var missing = rs.Count(r => r.sharedMaterials.Any(m => m == null)); sb.AppendLine("renderers with missing material: " + missing);
    // 라이트
    var ls = Object.FindObjectsByType<Light>(FindObjectsInactive.Include);
    foreach (var g in ls.GroupBy(l => l.type)) sb.AppendLine($"lights {g.Key}: total={g.Count()} enabled={g.Count(l=>l.enabled && l.gameObject.activeInHierarchy)} shadows={g.Count(l=>l.shadows!=LightShadows.None)}");
    sb.AppendLine($"lightRange avg={ls.Where(l=>l.type==LightType.Point).Select(l=>l.range).DefaultIfEmpty(0).Average():F1} intensity max={ls.Max(l=>l.intensity):F1} lightmapped(static) count={ls.Count(l=>l.lightmapBakeType!=LightmapBakeType.Realtime)}");
    sb.AppendLine($"ambientMode={RenderSettings.ambientMode} ambient={RenderSettings.ambientLight} reflectionIntensity={RenderSettings.reflectionIntensity} fog={RenderSettings.fog} fogMode={RenderSettings.fogMode} fogDensity={RenderSettings.fogDensity} fogColor={RenderSettings.fogColor}");
    var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
    sb.AppendLine($"URP asset={urp?.name} additionalLightsLimit={urp?.maxAdditionalLightsCount} shadowDistance={urp?.shadowDistance} mainLightShadows={urp?.supportsMainLightShadows} addShadows={urp?.supportsAdditionalLightShadows} hdr={urp?.supportsHDR} msaa={urp?.msaaSampleCount} renderScale={urp?.renderScale}");
    sb.AppendLine($"colorSpace={QualitySettings.activeColorSpace} vsync={QualitySettings.vSyncCount} quality={QualitySettings.names[QualitySettings.GetQualityLevel()]} lightmaps={LightmapSettings.lightmaps.Length}");
    return sb.ToString();
  }
}
