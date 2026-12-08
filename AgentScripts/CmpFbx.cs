using UnityEngine; using UnityEditor; using System.Text; using System.Linq;
public static class CmpFbx {
  static string Describe(string path) {
    var go = AssetDatabase.LoadAssetAtPath<GameObject>(path); var sb = new StringBuilder();
    foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true)) {
      var m = mf.sharedMesh; var t = mf.transform;
      var r = mf.GetComponent<Renderer>();
      sb.Append($"[{mf.name} tris={m.triangles.Length/3} uv={(m.uv.Length>0)} meshBounds c={m.bounds.center:F2} s={m.bounds.size:F2} rot={t.localEulerAngles:F0} scale={t.lossyScale:F2} mats={r.sharedMaterials.Length}]");
    }
    var rs = go.GetComponentsInChildren<Renderer>(true); var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
    sb.Append($" TOTAL worldBounds size={b.size:F3} center={b.center:F3}");
    return sb.ToString();
  }
  public static string Go(string a, string b) => "ORIG " + Describe(a) + "\nNEW  " + Describe(b);
}
