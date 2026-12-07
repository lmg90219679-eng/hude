using UnityEngine;
public static class GlossCheck {
  public static string Go() {
    var pg = Object.FindFirstObjectByType<Escape.Core.PowerGloss>();
    if (pg == null) return "no PowerGloss";
    var f = typeof(Escape.Core.PowerGloss).GetField("mats", System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
    var mats = (Material[])f.GetValue(pg);
    float a = mats[0].GetFloat("_Smoothness");
    var grid = Escape.Core.PowerGrid.Instance;
    for (int i=0;i<3;i++) grid.TryRaise(i);
    return "mats="+mats.Length+" before="+a+" complete="+grid.Complete;
  }
  public static string After() {
    var pg = Object.FindFirstObjectByType<Escape.Core.PowerGloss>();
    var f = typeof(Escape.Core.PowerGloss).GetField("mats", System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
    var mats = (Material[])f.GetValue(pg);
    return "after="+mats[0].GetFloat("_Smoothness")+" "+mats[mats.Length-1].GetFloat("_Smoothness");
  }
}
