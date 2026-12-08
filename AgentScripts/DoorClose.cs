using System.Threading.Tasks; using UnityEngine; using System.Linq; using System.Text; using Escape.Interaction; using Escape.Player; using Escape.Enemy;
public static class DoorClose {
  public static async Task<string> Run() {
    var sb = new StringBuilder();
    var p = Object.FindAnyObjectByType<PlayerController>();
    foreach (var c in Object.FindObjectsByType<ChaserAI>(FindObjectsInactive.Include)) c.gameObject.SetActive(false); // 추적자는 치워서 문 근처에 아무도 없게 한다
    var doors = Door.All.Where(d => string.IsNullOrEmpty(d.lockKeyId) && !d.secret && !d.requiresPower).ToList();
    int opened = 0; foreach (var d in doors) if (d.TryOpenByChaser()) opened++;
    sb.AppendLine($"문 {doors.Count}개 중 추적자 방식으로 연 문 {opened}");
    int openNow = doors.Count(d => d.IsOpen);
    float t0 = Time.time; await Task.Delay(12000); sb.AppendLine($"게임 시간 {Time.time - t0:F1}초 경과, timeScale {Time.timeScale}"); await Task.Delay(13000);
    var still = doors.Where(d => d.IsOpen).ToList();
    var near = still.Where(d => { var q = p.transform.position - d.transform.position; q.y = 0; return q.magnitude < 2.8f && Mathf.Abs(p.transform.position.y - d.transform.position.y) < 2f; }).ToList();
    sb.AppendLine($"25초 뒤 열려 있는 문 {still.Count}개 (열었던 {openNow}개), 그중 플레이어가 2.8m 안에 있는 문 {near.Count}개, 아무도 없는데 열려 있는 문 {still.Count - near.Count}개");
    var chs = Object.FindObjectsByType<ChaserAI>(FindObjectsInactive.Include);
    int nearChaser = 0; int far = 0; int inactive = 0;
    foreach (var d in still) { float m = chs.Min(c => { var q = c.transform.position - d.transform.position; q.y = 0; return Mathf.Abs(c.transform.position.y - d.transform.position.y) < 2f ? q.magnitude : 999f; }); if (m < 2.8f) nearChaser++; else { far++; if (d.gameObject.activeInHierarchy) sb.AppendLine($"  활성인데 열림: {d.name}"); inactive += d.gameObject.activeInHierarchy ? 0 : 1; if (far <= 0) sb.AppendLine($"  추적자와 먼데 열림: {d.name} @ {d.transform.position:F1} 가장 가까운 추적자 {m:F1}m"); } }
    sb.AppendLine($"열린 채 남은 {still.Count}개 중 추적자(꺼진 것 포함)가 2.8m 안에 있는 문 {nearChaser}개, 아무도 없는 문 {far}개 (그중 층이 꺼져 있어 Update가 안 도는 문 {inactive}개)");
    return sb.ToString();
  }
}
