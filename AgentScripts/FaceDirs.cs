using System.Threading.Tasks; using UnityEngine; using System.Linq; using System.Text; using Escape.Player; using Escape.Core;
public static class FaceDirs {
  public static async Task<string> Run(int floor, string tag) {
    var sb = new StringBuilder();
    float fy = (floor - 2) * 4f;
    var c = Object.FindObjectsByType<Escape.Enemy.ChaserAI>(FindObjectsInactive.Include)
      .Where(x => Mathf.Abs(x.transform.position.y - fy) < 2f).OrderBy(x => x.name).First();
    c.gameObject.SetActive(true); c.enabled = false;
    var pl = Object.FindAnyObjectByType<PlayerController>();
    pl.SetState(c.transform.position + Vector3.forward * 4f, 0f, 0f, false);
    await Task.Delay(1500);
    var ag = c.GetComponent<UnityEngine.AI.NavMeshAgent>(); if (ag) ag.enabled = false;
    c.transform.rotation = Quaternion.identity;
    c.GetComponent<Escape.Enemy.ChaserAnimator>().ShowFacePose();
    foreach (var l in c.GetComponentsInChildren<Light>(true)) l.enabled = true;
    var cam = Camera.main; cam.transform.SetParent(null, true);
    var face = c.FaceCamPoint;
    sb.AppendLine($"{c.name} face={face.position} bone={face.parent.name}");
    for (int i = 0; i < 4; i++) {
      var dir = Quaternion.Euler(0, i * 90, 0) * Vector3.forward;
      cam.transform.position = face.position + dir * 0.9f;
      cam.transform.rotation = Quaternion.LookRotation(-dir);
      await Task.Delay(500);
      ScreenCapture.CaptureScreenshot($"C:/Projects/Escape/devscripts/shots/Dir_{tag}_{i * 90}.png");
      await Task.Delay(300);
    }
    return sb.ToString();
  }
}
