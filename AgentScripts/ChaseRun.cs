using System.Threading.Tasks; using UnityEngine; using UnityEngine.AI; using System.Linq; using System.Text; using Escape.Player; using Escape.Core;
public static class ChaseRun {
  public static async Task<string> Run(string name, string tag) {
    var sb = new StringBuilder();
    var c = Object.FindObjectsByType<Escape.Enemy.ChaserAI>(FindObjectsInactive.Include).First(x => x.name == name);
    var p = Object.FindAnyObjectByType<PlayerController>();
    { // 추적자가 있는 층의 걸을 수 있는 자리로 플레이어를 옮기고 추적자 쪽을 보게 한다
      bool ok = false;
      for (float r = 9f; r >= 5f && !ok; r -= 1f) for (int a = 0; a < 360 && !ok; a += 30) {
        var q = c.transform.position + Quaternion.Euler(0, a, 0) * Vector3.forward * r;
        if (!NavMesh.SamplePosition(q, out var h, 0.6f, NavMesh.AllAreas)) continue;
        if (Physics.Linecast(h.position + Vector3.up * 1.4f, c.transform.position + Vector3.up * 1.4f)) continue;
        var look = c.transform.position - h.position; look.y = 0;
        p.SetState(h.position, Quaternion.LookRotation(look).eulerAngles.y, 0f, false); ok = true;
      }
      if (!ok) return "no player spot";
      await Task.Delay(1500);
    }
    var cam = Camera.main; var o = cam.transform.position; var f = cam.transform.forward; f.y = 0; f.Normalize();
    bool placed = false;
    for (float d = 10f; d >= 5f && !placed; d -= 1f) for (float yo = 0; yo <= 40 && !placed; yo += 10) foreach (float s in new[]{1f,-1f}) {
      var dir = Quaternion.Euler(0, yo * s, 0) * f; var q = o + dir * d; q.y = c.transform.position.y;
      if (!NavMesh.SamplePosition(q, out var hit, 0.6f, NavMesh.AllAreas)) continue;
      if (Physics.Linecast(o, hit.position + Vector3.up * 1.4f)) continue;
      var ag = c.GetComponent<NavMeshAgent>(); ag.Warp(hit.position);
      var l = o - hit.position; l.y = 0; c.transform.rotation = Quaternion.LookRotation(l);
      placed = true; sb.AppendLine($"placed d={d} yaw={yo*s}"); break;
    }
    if (!placed) return "no spot"; c.Alert(p.transform.position, 1f);
    for (int i = 0; i < 14; i++) {
      await Task.Delay(450);
      ScreenCapture.CaptureScreenshot($"C:/Projects/Escape/devscripts/shots/{tag}_{i}.png");
      var gf = GameFlow.Instance;
      sb.AppendLine($"{i} state={c.Current} dist={Vector3.Distance(c.transform.position, p.transform.position):F1} flow={gf.State} fade={gf.FadeAlpha:F2}");
      if (gf.State == GameState.Caught && i > 6) break;
    }
    return sb.ToString();
  }
}
