using System.Threading.Tasks; using UnityEngine; using System.Linq; using System.Text; using Escape.Player;
// 손전등을 켰을 때와 껐을 때 화면 밝기를 같은 자리에서 찍는다. 결과 사진은 devscripts/shots/Br_<tag>_<자리>_<on|off>.png
public static class BrightTest {
  public static async Task<string> Run(string tag, float inten = 0f) {
    var sb = new StringBuilder();
    var p = Object.FindAnyObjectByType<PlayerController>();
    var fl = Object.FindFirstObjectByType<Flashlight>();
    if (inten > 0f) typeof(Flashlight).GetField("intensity", System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(fl, inten);
    var chasers = Object.FindObjectsByType<Escape.Enemy.ChaserAI>(FindObjectsInactive.Include);
    foreach (var c in chasers) { c.enabled = false; var ag = c.GetComponent<UnityEngine.AI.NavMeshAgent>(); if (ag) ag.isStopped = true; }
    await Task.Delay(2000);
    var spots = new System.Collections.Generic.List<(string, Vector3)>();
    spots.Add(("start", p.transform.position));
    foreach (var f in new[]{0,1,2,3,4}) {
      float fy = (f-2)*4f; var c = chasers.Where(x => Mathf.Abs(x.transform.position.y - fy) < 2f).OrderBy(x => x.name).First();
      UnityEngine.AI.NavMesh.SamplePosition(c.transform.position + Vector3.forward * 4f, out var h, 3f, UnityEngine.AI.NavMesh.AllAreas);
      spots.Add(($"f{f}", h.position));
    }
    foreach (var (name, pos) in spots) {
      foreach (var on in new[]{true, false}) {
        p.SetState(pos, 90f, 0f, false);
        fl.SetState(500f, on);
        await Task.Delay(2500);
        ScreenCapture.CaptureScreenshot($"C:/Projects/Escape/devscripts/shots/Br_{tag}_{name}_{(on ? "on" : "off")}.png");
        await Task.Delay(700);
      }
    }
    fl.SetState(500f, true);
    sb.AppendLine("done " + tag);
    return sb.ToString();
  }
}
