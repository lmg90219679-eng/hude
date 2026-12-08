using UnityEngine; using UnityEditor; using System.Text; using System.Linq;
public static class CmpChaser {
  static string D(string path) {
    var go = AssetDatabase.LoadAssetAtPath<GameObject>(path); var sb = new StringBuilder();
    var smr = go.GetComponentInChildren<SkinnedMeshRenderer>();
    sb.Append($"tris={smr.sharedMesh.triangles.Length/3} bones={smr.bones.Length} meshBounds={smr.sharedMesh.bounds.size:F2} rootRot={go.transform.GetChild(0).localEulerAngles:F0} ");
    var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));
    sb.Append($"clip={clip?.name} len={clip?.length:F2}s frameRate={clip?.frameRate} humanoid={clip?.isHumanMotion}");
    // 첫 프레임 자세에서 렌더러 높이
    var inst = Object.Instantiate(go); clip?.SampleAnimation(inst, clip.length * 0.3f);
    var r = inst.GetComponentInChildren<SkinnedMeshRenderer>(); var m = new Mesh(); r.BakeMesh(m);
    sb.Append($" bakedBounds={m.bounds.size:F2}"); Object.DestroyImmediate(inst);
    return sb.ToString();
  }
  public static string Go(string a, string b) => "ORIG " + D(a) + "\nNEW  " + D(b);
}
