using System.Threading.Tasks; using UnityEngine; using System.Linq; using System.Text; using Escape.Player; using UnityEditor;
public static class Perf {
  public static async Task<string> Run() {
    var sb = new StringBuilder();
    var p = Object.FindAnyObjectByType<PlayerController>();
    var chasers = Object.FindObjectsByType<Escape.Enemy.ChaserAI>(FindObjectsInactive.Include);
    await Task.Delay(2000);
    var spots = new System.Collections.Generic.List<(string, Vector3)>();
    spots.Add(("1F start room", p.transform.position));
    foreach (var f in new[]{0,1,2,3,4}) {
      float fy = (f-2)*4f; var c = chasers.Where(x => Mathf.Abs(x.transform.position.y - fy) < 2f).OrderBy(x => x.name).First();
      UnityEngine.AI.NavMesh.SamplePosition(c.transform.position + Vector3.forward * 4f, out var h, 3f, UnityEngine.AI.NavMesh.AllAreas);
      spots.Add(($"floor{f} corridor", h.position));
    }
    foreach (var (name, pos) in spots) {
      p.SetState(pos, 90f, 0f, false);
      await Task.Delay(2500);
      int f0 = Time.frameCount; float t0 = Time.realtimeSinceStartup;
      await Task.Delay(4000);
      float dt = Time.realtimeSinceStartup - t0; int fr = Time.frameCount - f0;
      sb.AppendLine($"{name,-16} fps={fr/dt,6:F1} ({1000f*dt/fr:F1} ms) tris={UnityStats.triangles/1000f:F0}k draws={UnityStats.drawCalls} setPass={UnityStats.setPassCalls} shadowCasters={UnityStats.shadowCasters}");
    }
    return sb.ToString();
  }
}
