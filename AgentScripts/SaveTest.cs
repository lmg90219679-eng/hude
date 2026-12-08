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
  public static string SaveWithItems() {
    var inv = Object.FindAnyObjectByType<Escape.Items.Inventory>();
    inv.Add(Escape.Items.ItemType.Scalpel); inv.Add(Escape.Items.ItemType.Syringe); inv.Add(Escape.Items.ItemType.Syringe); inv.Add(Escape.Items.ItemType.Battery);
    var conts = Object.FindObjectsByType<Container>(FindObjectsSortMode.None);
    var inter = Object.FindAnyObjectByType<Interactor>();
    var jc = conts.First(c => c.Content != null && c.Content.Type.HasValue && Escape.Items.ItemInfo.IsJunk(c.Content.Type.Value));
    jc.Interact(inter); // 열고 두기
    return Save() + $" junkContainerOpen={jc.IsOpen} 소지: 메스 {inv.Count(Escape.Items.ItemType.Scalpel)} 주사기 {inv.Count(Escape.Items.ItemType.Syringe)} 배터리 {inv.Count(Escape.Items.ItemType.Battery)}";
  }
  public static string CheckItems() {
    var inv = Object.FindAnyObjectByType<Escape.Items.Inventory>();
    return $"소지: 메스 {inv.Count(Escape.Items.ItemType.Scalpel)} 주사기 {inv.Count(Escape.Items.ItemType.Syringe)} 배터리 {inv.Count(Escape.Items.ItemType.Battery)} / " + Check();
  }
  public static string Load() { return GameSave.BeginLoad().ToString(); }
  public static string Check() { return $"openDoors={Door.All.Count(x => x.IsOpen)} opened containers={Object.FindObjectsByType<Container>(FindObjectsSortMode.None).Count(c => c.IsOpen)}"; }
}
