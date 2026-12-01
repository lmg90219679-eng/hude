using Escape.Items;
using UnityEngine;

namespace Escape.Interaction
{
    /// <summary>전원함. 전선을 가지고 있으면 전원을 복구해서 연결된 조명을 켠다 (전선 + 전원함).</summary>
    public class PowerBox : MonoBehaviour, IInteractable
    {
        [SerializeField] Light[] lightsToEnable;
        bool restored;

        public bool Restored => restored;

        /// <summary>저장한 판을 불러올 때: 이미 복구한 전원함이면 조명을 켠다.</summary>
        public void RestoreState(bool done)
        {
            restored = done;
            if (!done) return;
            foreach (var l in lightsToEnable)
                if (l != null) l.enabled = true;
        }

        public string GetPrompt(Interactor who)
        {
            if (restored) return null;
            return who.Inventory.Has(ItemType.Wire) ? "F: 전선을 연결한다" : "전원이 나갔다";
        }

        public void Interact(Interactor who)
        {
            if (restored) return;
            if (!who.Inventory.Consume(ItemType.Wire))
            {
                who.Inventory.Say("전선이 필요하다");
                return;
            }
            restored = true;
            foreach (var l in lightsToEnable)
                if (l != null) l.enabled = true;
            who.Inventory.Say("전원이 복구되었다");
        }
    }
}
