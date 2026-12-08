using UnityEngine; using UnityEditor; using System.Linq;
public static class ApplySettings {
  public static string Go() {
    int n = 0;
    // 입체음으로 한 자리에서 나는 효과음은 모노로 (스테레오 파일은 입체 효과가 어색하다). 긴 배경 루프는 압축 상태로 메모리에 둔다.
    string[] mono = { "Ev_", "DoorCreak", "DoorSlide", "Drawer", "Lever", "Growl", "Key", "MetalClang", "Pickup", "Click" };
    foreach (var g in AssetDatabase.FindAssets("t:AudioClip", new[]{"Assets/Resources/Audio"})) {
      var path = AssetDatabase.GUIDToAssetPath(g); var name = System.IO.Path.GetFileNameWithoutExtension(path);
      var imp = (AudioImporter)AssetImporter.GetAtPath(path); bool dirty = false;
      if (mono.Any(m => name.StartsWith(m)) && !imp.forceToMono) { imp.forceToMono = true; dirty = true; }
      if (name.StartsWith("Amb_")) { var s = imp.defaultSampleSettings; if (s.loadType != AudioClipLoadType.CompressedInMemory) { s.loadType = AudioClipLoadType.CompressedInMemory; s.quality = 0.7f; imp.defaultSampleSettings = s; dirty = true; } }
      if (dirty) { imp.SaveAndReimport(); n++; }
    }
    QualitySettings.vSyncCount = 1;   // 화면 찢김 방지 (PC)
    AssetDatabase.SaveAssets();
    return $"audio importers changed {n}, vsync={QualitySettings.vSyncCount}";
  }
}
