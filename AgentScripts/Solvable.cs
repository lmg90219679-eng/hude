using UnityEngine; using System.Linq; using System.Text; using System.Collections.Generic;
using Escape.Core; using Escape.Interaction; using Escape.Items;
public static class Solvable {
  // 논리 검사: 복도에서 출발해, 열쇠를 줍는 대로 잠긴 문을 열어 모든 방에 닿는지, 조각이 든 서랍이 닿는지
  public static string Go() {
    var sb = new StringBuilder();
    var allDoors = Door.All.Where(d => !d.secret && d.roomA != d.roomB).ToList();
    var conts = Object.FindObjectsByType<Container>(FindObjectsInactive.Include);
    for (int f = 0; f < 5; f++) {
      var doors = allDoors.Where(d => d.floor == f).ToList();
      var cs = conts.Where(c => c.floor == f).ToList();
      var reach = new HashSet<int>(); for (int r = 0; r < TowerLayout.RoomsPerFloor; r++) if (TowerLayout.IsCorridorRoom(r)) reach.Add(r);
      var keys = new HashSet<string>(); bool grew = true; var taken = new HashSet<Container>();
      while (grew) {
        grew = false;
        foreach (var d in doors) { bool open = string.IsNullOrEmpty(d.lockKeyId) || keys.Contains(d.lockKeyId); if (!open) continue; bool a = reach.Contains(d.roomA), b = reach.Contains(d.roomB); if (a == b) continue; reach.Add(a ? d.roomB : d.roomA); grew = true; }
        foreach (var c in cs) if (!taken.Contains(c) && reach.Contains(c.room)) { taken.Add(c); grew = true; if (c.Content != null && !c.Content.Type.HasValue && c.Content.KeyId != null) keys.Add(c.Content.KeyId); }
      }
      var piece = cs.FirstOrDefault(c => c.Content != null && c.Content.Type.HasValue && ItemInfo.IsPiece(c.Content.Type.Value));
      int lockedN = doors.Count(d => !string.IsNullOrEmpty(d.lockKeyId)); int keysFound = keys.Count;
      sb.AppendLine($"floor{f}: 잠긴 문 {lockedN}, 모은 열쇠 {keysFound}, 닿는 서랍 {taken.Count}/{cs.Count}, 조각 {(piece != null && taken.Contains(piece) ? "닿음" : "못 닿음")}");
    }
    return sb.ToString();
  }
}
