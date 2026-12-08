using System.Threading.Tasks; using UnityEngine; using UnityEngine.AI; using System.Linq; using System.Text; using Escape.Player; using Escape.Core;
public static class CatchOne {
  public static async Task<string> Run(int floor, string tag) {
    var sb = new StringBuilder();
    float fy = (floor - 2) * 4f;
    var c = Object.FindObjectsByType<Escape.Enemy.ChaserAI>(FindObjectsInactive.Include)
      .Where(x => Mathf.Abs(x.transform.position.y - fy) < 2f).OrderBy(x => x.name).First();
    var p = Object.FindAnyObjectByType<PlayerController>();
    // 추적자 앞 3m의 걸을 수 있는 자리에 플레이어를 세운다
    Vector3 spot = default; bool ok = false;
    for (float r = 3f; r <= 5f && !ok; r += 1f) for (int a = 0; a < 360 && !ok; a += 30) {
      var q = c.transform.position + Quaternion.Euler(0, a, 0) * Vector3.forward * r;
      if (!NavMesh.SamplePosition(q, out var h, 0.6f, NavMesh.AllAreas)) continue;
      if (Physics.Linecast(h.position + Vector3.up * 1.4f, c.transform.position + Vector3.up * 1.4f)) continue;
      spot = h.position; ok = true;
    }
    if (!ok) return "no spot " + c.name;
    var look = c.transform.position - spot; look.y = 0;
    p.SetState(spot, Quaternion.LookRotation(look).eulerAngles.y, 0f, false);
    await Task.Delay(800);
    sb.AppendLine($"chaser={c.name} floor={floor} pos={c.transform.position}");
    var toP = p.transform.position - c.transform.position; toP.y = 0;
    Escape.Enemy.ChaserAI.ForceCatch(c, c.transform.position, Quaternion.LookRotation(toP));
    float[] times = { 0.15f, 0.4f, 0.8f, 1.3f, 1.9f };
    float last = 0;
    for (int i = 0; i < times.Length; i++) {
      await Task.Delay((int)((times[i] - last) * 1000)); last = times[i];
      ScreenCapture.CaptureScreenshot($"C:/Projects/Escape/devscripts/shots/Catch_{tag}_{i}.png");
    }
    sb.AppendLine("flow=" + GameFlow.Instance.State);
    return sb.ToString();
  }
}
