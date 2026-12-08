using System.Threading.Tasks; using UnityEngine; using System.Linq; using System.Text; using Escape.Player;
public static class Verify2 {
  public static async Task<string> Run(string tag, int floor) {
    var sb = new StringBuilder();
    var fl = Object.FindFirstObjectByType<Flashlight>();
    var p = Object.FindAnyObjectByType<PlayerController>();
    if (floor == 4) { // 3층 복도 한가운데로
      var c = Object.FindObjectsByType<Escape.Enemy.ChaserAI>(FindObjectsInactive.Include).First(x => x.name == "Chaser_3F_0");
      var q = c.transform.position + Vector3.forward * 3f;
      UnityEngine.AI.NavMesh.SamplePosition(q, out var h, 2f, UnityEngine.AI.NavMesh.AllAreas);
      p.SetState(h.position, 0f, 0f, false);
      await Task.Delay(6000);
    } else await Task.Delay(1500);
    ScreenCapture.CaptureScreenshot($"C:/Projects/Escape/devscripts/shots/Ver_{tag}_on.png");
    await Task.Delay(500);
    fl.SetState(fl.Battery, false);
    await Task.Delay(3500);
    ScreenCapture.CaptureScreenshot($"C:/Projects/Escape/devscripts/shots/Ver_{tag}_off.png");
    await Task.Delay(300);
    sb.AppendLine($"flashlight on={fl.IsOn}");
    foreach (var s in Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude).Where(s => s.isPlaying && s.clip != null).OrderBy(s => s.clip.name))
      sb.AppendLine($"playing {s.clip.name} vol={s.volume:F2}");
    return sb.ToString();
  }
}
