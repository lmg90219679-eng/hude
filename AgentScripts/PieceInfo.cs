using UnityEngine; using System.Linq; using System.Text; using System.Collections.Generic; using System.Reflection;
using Escape.Core; using Escape.Interaction; using Escape.Items;
public static class PieceInfo {
  public static string Go() {
    var sb = new StringBuilder();
    var ts = typeof(TowerSpawner).GetMethod("LockDepth", BindingFlags.NonPublic | BindingFlags.Static);
    var allDoors = Door.All.Where(d => !d.secret && d.roomA != d.roomB).ToList();
    for (int f = 0; f < 5; f++) {
      var doors = allDoors.Where(d => d.floor == f).ToList();
      var depth = (Dictionary<int,int>)ts.Invoke(null, new object[]{ doors });
      var locked = doors.Where(d => !string.IsNullOrEmpty(d.lockKeyId)).ToList();
      var piece = Object.FindObjectsByType<Container>(FindObjectsInactive.Include).FirstOrDefault(c => c.floor == f && c.Content != null && c.Content.Type.HasValue && ItemInfo.IsPiece(c.Content.Type.Value));
      int pd = piece != null && depth.TryGetValue(piece.room, out int x) ? x : -1;
      sb.AppendLine($"floor{f}: doors={doors.Count} locked={locked.Count} rooms with depth={depth.Count} maxDepth={(depth.Count>0?depth.Values.Max():0)} depthHist={string.Join(",", depth.GroupBy(k=>k.Value).OrderBy(g=>g.Key).Select(g=>g.Key+":"+g.Count()))} pieceRoom={piece?.room} pieceDepth={pd}");
    }
    return sb.ToString();
  }
}
