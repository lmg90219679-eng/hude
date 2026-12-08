using UnityEngine; using System.Linq; using System.Text; using Escape.Interaction; using Escape.Items; using Escape.Core;
public static class PieceFar {
  public static string Go() {
    var sb = new StringBuilder(); var conts = Object.FindObjectsByType<Container>(FindObjectsInactive.Include);
    for (int f = 0; f < 5; f++) {
      var stairs = StairPortal.All.Where(s => s.floor == f).Select(s => s.transform.position).ToList();
      var cs = conts.Where(c => c.floor == f).ToList();
      System.Func<Container,float> far = c => stairs.Min(s => Vector2.Distance(new Vector2(s.x, s.z), new Vector2(c.transform.position.x, c.transform.position.z)));
      var piece = cs.First(c => c.Content != null && c.Content.Type.HasValue && ItemInfo.IsPiece(c.Content.Type.Value));
      var sorted = cs.Select(far).OrderBy(x => x).ToList(); float pf = far(piece);
      int rank = sorted.Count(x => x <= pf);
      sb.AppendLine($"floor{f}: stairs={stairs.Count} piece far={pf:F0}m max={sorted.Last():F0}m 서랍 {rank}/{cs.Count}번째로 멂(상위 {(100f*(cs.Count-rank)/cs.Count):F0}%)");
    }
    return sb.ToString();
  }
}
