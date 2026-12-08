using UnityEngine; using UnityEngine.Rendering; using UnityEngine.Rendering.Universal; using UnityEditor; using System.Text; using System.Linq;
public static class Settings {
  public static string Go() {
    var sb = new StringBuilder();
    sb.AppendLine($"colorSpace={PlayerSettings.colorSpace} quality={QualitySettings.names[QualitySettings.GetQualityLevel()]} levels={string.Join("|",QualitySettings.names)}");
    sb.AppendLine($"targetFps={Application.targetFrameRate} vsync={QualitySettings.vSyncCount} aa={QualitySettings.antiAliasing}");
    var rp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
    if (rp != null) {
      var so = new SerializedObject(rp);
      foreach (var n in new[]{"m_SupportsHDR","m_MSAA","m_RenderScale","m_MainLightShadowmapResolution","m_ShadowDistance","m_AdditionalLightsPerObjectLimit","m_AdditionalLightsRenderingMode","m_SupportsSoftShadows","m_AdditionalLightShadowmapResolution","m_SupportsAdditionalLightShadows","m_ColorGradingMode","m_ColorGradingLutSize","m_SupportsDynamicBatching","m_UseSRPBatcher","m_UpscalingFilter"}) { var p = so.FindProperty(n); if (p != null) sb.AppendLine($"urp.{n}={(p.propertyType==SerializedPropertyType.Float?p.floatValue.ToString():p.propertyType==SerializedPropertyType.Boolean?p.boolValue.ToString():p.intValue.ToString())}"); }
      sb.AppendLine("asset=" + AssetDatabase.GetAssetPath(rp));
    }
    int n2=0; foreach (var g in AssetDatabase.FindAssets("t:AudioClip", new[]{"Assets/Resources/Audio"})) {
      var path = AssetDatabase.GUIDToAssetPath(g); var imp = (AudioImporter)AssetImporter.GetAtPath(path); var s = imp.defaultSampleSettings; var f = new System.IO.FileInfo(path);
      if (n2++ < 40) sb.AppendLine($"{System.IO.Path.GetFileName(path)} {f.Length/1024}KB load={s.loadType} fmt={s.compressionFormat} q={s.quality} mono={imp.forceToMono} preload={s.preloadAudioData}");
    }
    return sb.ToString();
  }
}
