using UnityEngine; using System.Linq; using Escape.Core; using Escape.Interaction; using Escape.Player;
public static class SaveTest {
  public static string Save() {
    var inter = Object.FindAnyObjectByType<Interactor>();
    int n = 0;
    foreach (var d in Door.All.Where(x => !x.secret && !x.requiresPower && string.IsNullOrEmpty(x.lockKeyId)).Take(12)) { if (!d.IsOpen) d.Interact(inter); n++; }
    int opened = Door.All.Count(x => x.IsOpen);
    bool ok = GameSave.Save();
    return $"saved={ok} openDoors={opened} containers={Object.FindObjectsByType<Container>(FindObjectsSortMode.None).Length}";
  }
  public static string Load() { return GameSave.BeginLoad().ToString(); }
  public static string Check() { return $"openDoors={Door.All.Count(x => x.IsOpen)} opened containers={Object.FindObjectsByType<Container>(FindObjectsSortMode.None).Count(c => c.IsOpen)}"; }
}
