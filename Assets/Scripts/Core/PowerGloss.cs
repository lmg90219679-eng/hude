using UnityEngine;

namespace Escape.Core
{
    /// <summary>
    /// 복도의 바닥·벽·천장 광택. 평소엔 광택이 거의 없어 조명 반사점이 안 보이고,
    /// 발전기를 복구하면(차단기 3개) 광택이 올라가 복도 조명이 반사점으로 맺혀 복도가 조금 밝아진다.
    /// 복도 전용 재질(_c)만 건드리므로 방은 그대로다. 에디터에서 재질 에셋이 바뀐 채로 남지 않게 끝날 때 되돌린다.
    /// </summary>
    public class PowerGloss : MonoBehaviour
    {
        [SerializeField] Material[] mats;
        [SerializeField] float[] powered;
        [SerializeField] float baseGloss = 0.18f;

        const float FadeSeconds = 4f;
        float t;
        static readonly int Smooth = Shader.PropertyToID("_Smoothness");

        public void Setup(Material[] m, float[] target, float baseline)
        {
            mats = m; powered = target; baseGloss = baseline;
        }

        void Start() => Apply(0f);

        void Update()
        {
            var grid = PowerGrid.Instance;
            bool on = grid != null && grid.Complete;
            if (on && t < 1f) { t = Mathf.Min(1f, t + Time.deltaTime / FadeSeconds); Apply(t); }
            else if (!on && t > 0f) { t = 0f; Apply(0f); }
        }

        void Apply(float k)
        {
            if (mats == null) return;
            for (int i = 0; i < mats.Length; i++)
                if (mats[i] != null) mats[i].SetFloat(Smooth, Mathf.Lerp(baseGloss, powered[i], k));
        }

        void OnDestroy() => Apply(0f);
    }
}
