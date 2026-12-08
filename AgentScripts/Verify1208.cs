using UnityEngine; using UnityEngine.Rendering; using UnityEngine.Rendering.Universal; using System.Reflection; using System.Text;
public static class Verify1208 {
  public static string Go() {
    var sb = new StringBuilder();
    var vol = Object.FindFirstObjectByType<Volume>(); var pr = vol.profile;
    if (pr.TryGet(out Vignette v)) sb.AppendLine($"vignette {v.intensity.value} {v.smoothness.value}");
    if (pr.TryGet(out ColorAdjustments c)) sb.AppendLine($"color sat={c.saturation.value} contrast={c.contrast.value} exp={c.postExposure.value} filter={c.colorFilter.value}");
    if (pr.TryGet(out WhiteBalance w)) sb.AppendLine($"wb {w.temperature.value}");
    if (pr.TryGet(out FilmGrain g)) sb.AppendLine($"grain {g.type.value} {g.intensity.value}");
    if (pr.TryGet(out Bloom b)) sb.AppendLine($"bloom thr={b.threshold.value} int={b.intensity.value}");
    if (pr.TryGet(out ChromaticAberration ca)) sb.AppendLine($"ca {ca.intensity.value}");
    var fl = Object.FindFirstObjectByType<Escape.Player.Flashlight>(); var l = fl.GetComponent<Light>();
    sb.AppendLine($"flashlight on={fl.IsOn} intensity={l.intensity} range={l.range} angle={l.spotAngle}");
    sb.AppendLine($"ambient={RenderSettings.ambientLight}");
    var ga = Escape.Audio.GameAudio.Instance;
    var f = typeof(Escape.Audio.GameAudio).GetField("EventClips", BindingFlags.NonPublic|BindingFlags.Static);
    var ev = (string[][])f.GetValue(null);
    sb.AppendLine("3F events: " + string.Join(",", ev[4]));
    var a = Resources.Load<AudioClip>("Audio/Amb_F4"); var e = Resources.Load<AudioClip>("Audio/Ev_Creak");
    sb.AppendLine($"Amb_F4 {(a?a.length:0):F1}s Ev_Creak {(e?e.length:0):F1}s");
    return sb.ToString();
  }
}
