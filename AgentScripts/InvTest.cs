using System.Threading.Tasks; using UnityEngine; using System.Linq; using System.Text; using System.Reflection;
using Escape.Core; using Escape.Interaction; using Escape.Items; using Escape.Player; using Escape.UI;
public static class InvTest {
  public static async Task<string> Run(string tag, int diff) {
    var sb = new StringBuilder();
    GameSettings.Difficulty = (Difficulty)diff;
    var inv = Object.FindAnyObjectByType<Inventory>(); var hud = Object.FindAnyObjectByType<HUD>();
    var inter = Object.FindAnyObjectByType<Interactor>();
    // 1) 서랍에서 잡동사니 줍기
    var conts = Object.FindObjectsByType<Container>(FindObjectsInactive.Include).ToList();
    int junkN = conts.Count(c => c.Content != null && c.Content.Type.HasValue && ItemInfo.IsJunk(c.Content.Type.Value));
    int filled = conts.Count(c => c.Content != null);
    var jc = conts.First(c => c.Content != null && c.Content.Type.HasValue && ItemInfo.IsJunk(c.Content.Type.Value));
    var jt = jc.Content.Type.Value;
    jc.Interact(inter); // 열기
    string prompt1 = jc.GetPrompt(inter);
    jc.Interact(inter); // 줍기
    sb.AppendLine($"서랍 {conts.Count}개 중 채워진 {filled}, 잡동사니 {junkN}. 잡동사니 서랍 프롬프트 '{prompt1}' → 줍기 후 {ItemInfo.Label(jt)} 개수 {inv.Count(jt)}, 서랍 비었나 {jc.Content == null}");
    // 2) 조합 규칙표
    var all = System.Enum.GetValues(typeof(ItemType)).Cast<ItemType>().ToList();
    var combos = new System.Collections.Generic.List<string>(); int junkCombos = 0;
    foreach (var a in all) foreach (var b in all) if (a < b && Inventory.CanCombine(a, b)) { if (ItemInfo.IsJunk(a) || ItemInfo.IsJunk(b)) junkCombos++; if (!(ItemInfo.IsPiece(a) && ItemInfo.IsPiece(b))) combos.Add($"{ItemInfo.Label(a)}+{ItemInfo.Label(b)}"); }
    sb.AppendLine("조합 가능한 짝(조각끼리 제외): " + string.Join(", ", combos) + $" / 잡동사니가 낀 조합 {junkCombos}개");
    bool bad = inv.TryCombine(ItemType.PillBottle, ItemType.Battery); sb.AppendLine($"약병+배터리 조합 시도 → {bad}, 메시지 '{inv.LastMessage}'");
    // 3) 소지품 창 (여러 아이템 + 잡동사니)
    inv.Add(ItemType.Battery); inv.Add(ItemType.Battery); inv.Add(ItemType.Cloth); inv.Add(ItemType.Lighter); inv.Add(ItemType.Crowbar); inv.Add(ItemType.Wire);
    foreach (var t in ItemInfo.JunkTypes) inv.Add(t);
    inv.Add(ItemType.Piece0); inv.Add(ItemType.Piece1);
    typeof(HUD).GetMethod("SetInventory", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(hud, new object[]{ true });
    await Task.Delay(800);
    ScreenCapture.CaptureScreenshot($"C:/Projects/Escape/devscripts/shots/Inv_{tag}_a.png");
    await Task.Delay(500);
    // 배터리를 골라 조합 불가 칸이 흐려지는지
    typeof(HUD).GetField("selected", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(hud, (ItemType?)ItemType.Battery);
    await Task.Delay(500);
    ScreenCapture.CaptureScreenshot($"C:/Projects/Escape/devscripts/shots/Inv_{tag}_b.png");
    await Task.Delay(400);
    typeof(HUD).GetMethod("SetInventory", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(hud, new object[]{ false });
    GameSettings.Difficulty = Difficulty.Normal;
    return sb.ToString();
  }
}
