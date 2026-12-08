using Escape.Core;
using Escape.Items;
using Escape.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Escape.Interaction
{
    public interface IInteractable
    {
        /// <summary>화면에 띄울 안내 문구. null이면 상호작용 불가.</summary>
        string GetPrompt(Interactor who);
        void Interact(Interactor who);
    }

    /// <summary>
    /// 플레이어 시선 앞의 물체와 F키로 상호작용한다. G키로 연막을 던진다.
    /// </summary>
    public class Interactor : MonoBehaviour
    {
        [SerializeField] Transform cameraTransform;
        [SerializeField] float reach = 2.5f;
        [SerializeField] Inventory inventory;
        [SerializeField] PlayerController player;

        [Header("Smoke")]
        [SerializeField] float smokeThrowDistance = 9f;
        [SerializeField] float smokeNoiseRadius = 22f;
        [SerializeField] float smokeDuration = 4f;

        public float SmokeDuration => smokeDuration;
        public float SmokeNoiseRadius => smokeNoiseRadius;

        public Inventory Inventory => inventory;
        public PlayerController Player => player;
        public string CurrentPrompt { get; private set; }

        IInteractable current;

        void Awake()
        {
            if (inventory == null) inventory = GetComponent<Inventory>();
            if (player == null) player = GetComponent<PlayerController>();
            if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || cameraTransform == null) return;

            if (player.InputLocked) { CurrentPrompt = null; return; }

            if (player.IsHidden)
            {
                CurrentPrompt = "F: 나오기";
                if (kb.fKey.wasPressedThisFrame) player.ExitHiding();
                return;
            }

            current = Find();
            CurrentPrompt = current?.GetPrompt(this);

            if (current != null && CurrentPrompt != null && kb.fKey.wasPressedThisFrame)
                current.Interact(this);

            if (kb.gKey.wasPressedThisFrame) ThrowSmoke();
        }

        IInteractable Find()
        {
            // 시선은 플레이어 몸 안에서 출발하므로, 자기 자신의 충돌체는 건너뛰고 가장 가까운 물체를 본다.
            // (벽 같은 물체가 먼저 맞으면 그 너머는 볼 수 없다)
            var ray = new Ray(cameraTransform.position, cameraTransform.forward);
            var hits = Physics.RaycastAll(ray, reach, ~0, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(transform)) continue;
                if (h.collider.GetComponent<InteractPassThrough>() != null) continue;
                return h.collider.GetComponentInParent<IInteractable>();
            }
            return null;
        }

        void ThrowSmoke()
        {
            if (!inventory.Consume(ItemType.Smoke))
            {
                inventory.Say("연막이 없다");
                return;
            }

            Vector3 forward = cameraTransform.forward;
            forward.y = 0f;
            Vector3 target = cameraTransform.position + forward.normalized * smokeThrowDistance;
            target.y = 0f;
            inventory.Say("연막을 던졌다");
            StartCoroutine(SmokeRoutine(target, smokeDuration));
        }

        // 던져서 아직 연기가 나는 연막 (자리, 끝나는 시각). 저장할 때 쓴다.
        readonly System.Collections.Generic.List<(Vector3 point, float endsAt)> smokes = new System.Collections.Generic.List<(Vector3, float)>();

        public void ExportSmokes(System.Collections.Generic.List<SmokeSave> list)
        {
            foreach (var (point, endsAt) in smokes)
                if (endsAt > Time.time) list.Add(new SmokeSave { x = point.x, y = point.y, z = point.z, left = endsAt - Time.time });
        }

        /// <summary>저장한 연막을 남은 시간만큼 다시 피운다.</summary>
        public void RestoreSmoke(Vector3 point, float secondsLeft)
        {
            if (secondsLeft > 0.1f) StartCoroutine(SmokeRoutine(point, secondsLeft));
        }

        System.Collections.IEnumerator SmokeRoutine(Vector3 point, float duration)
        {
            var entry = (point, endsAt: Time.time + duration);
            smokes.Add(entry);
            float t = 0f;
            while (t < duration)
            {
                NoiseSystem.Emit(point, smokeNoiseRadius);
                t += 0.5f;
                yield return new WaitForSeconds(0.5f);
            }
            smokes.Remove(entry);
        }
    }
}
