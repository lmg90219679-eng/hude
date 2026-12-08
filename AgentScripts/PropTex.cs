using UnityEditor; using UnityEngine; using System.IO; using System.Linq;
public static class PropTex {
  public static string Go() {
    var tiny = new[]{"BandageRoll","Battery","ClothRag","Crowbar","KeyPiece","Lighter","MasterKey","Notebook","PillBottle","RoomKey","Scalpel","SecurityCard","SpareFlashlight","Syringe","WireCoil","CeilingLight","CeilingPanel","BreakerLever","ElevatorCallPanel"};
    int n = 0; long before = 0;
    AssetDatabase.StartAssetEditing();
    try {
      foreach (var png in Directory.GetFiles("Assets/Models/Props", "*.png", SearchOption.AllDirectories)) {
        var p = png.Replace("\\", "/"); var imp = AssetImporter.GetAtPath(p) as TextureImporter; if (imp == null) continue;
        var prop = p.Split('/')[3];
        int max = tiny.Contains(prop) ? 512 : 1024;
        if (imp.maxTextureSize != max) { imp.maxTextureSize = max; imp.SaveAndReimport(); n++; }
      }
    } finally { AssetDatabase.StopAssetEditing(); }
    AssetDatabase.Refresh();
    return $"textures capped: {n}";
  }
}
