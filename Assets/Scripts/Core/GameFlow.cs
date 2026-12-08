using System.Collections;
using Escape.Audio;
using Escape.Enemy;
using Escape.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Escape.Core
{
    public enum GameState { Playing, Cleared, Caught }

    /// <summary>
    /// 게임 흐름. 플레이 시간을 재고, 클리어(열쇠 3개로 탈출)와 게임오버(잡힘)를 처리한다.
    /// 잡히면: 추적자 얼굴이 화면 앞에 확 다가오고 + 비명 + 화면 흔들림 → 암전 → 재시작.
    /// </summary>
    public class GameFlow : MonoBehaviour
    {
        public const string MenuSceneName = "MainMenu";

        public static GameFlow Instance { get; private set; }

        [Header("Catch sequence")]
        [SerializeField] float faceStartDistance = 1.5f;   // 컷 직후 얼굴과의 거리
        [SerializeField] float faceEndDistance = 0.62f;    // 펀치 후 얼굴과의 거리 (얼굴 전체가 화면을 꽉 채운다)
        [SerializeField] float faceFov = 30f;              // 좁은 화각으로 얼굴을 크게 확대
        [SerializeField] float aimDown = 0.06f;            // 눈이 아니라 입과 이빨까지 담도록 조준점을 내린다
        [SerializeField] float faceDuration = 2.6f;
        [SerializeField] float shakeAmount = 0.16f;
        [SerializeField] float punchTime = 0.05f;          // 들이미는 데 걸리는 시간 (짧을수록 갑작스럽다)
        [SerializeField] float tiltDegrees = 9f;           // 카메라가 기울어지는 각도 (불안정한 시야)
        [SerializeField] float fadeDuration = 0.6f;
        [SerializeField] float blackHold = 1.2f;

        PlayerController player;
        ChaserAI chaser;

        public GameState State { get; private set; } = GameState.Playing;
        public float Elapsed { get; private set; }
        public float ClearTime { get; private set; }

        /// <summary>0이면 투명, 1이면 완전 암전. HUD가 그린다.</summary>
        public float FadeAlpha { get; private set; }

        /// <summary>점프 스케어 순간의 섬광. 1에서 0으로 빠르게 사라진다.</summary>
        public float FlashAlpha { get; private set; }

        /// <summary>붉은 색조. 잡힌 동안 맥동한다.</summary>
        public float TintAlpha { get; private set; }

        void Awake()
        {
            Instance = this;
            player = FindFirstObjectByType<PlayerController>();
        }

        void OnEnable() => ChaserAI.PlayerCaught += OnCaught;
        void OnDisable() => ChaserAI.PlayerCaught -= OnCaught;

        void OnApplicationQuit()
        {
            if (State == GameState.Playing && !GameSession.Suspended) GameSave.Save();   // 창을 닫아도 이어서 할 수 있다
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (GameSession.Suspended) return;   // 메인 화면에 나가 있는 동안

            if (State == GameState.Playing) Elapsed += Time.deltaTime;

            var kb = Keyboard.current;
            if (kb == null) return;

            // Esc: 플레이 중이면 판을 멈추고 메인 화면으로 (이어서 하기로 돌아올 수 있다). 끝난 판은 그냥 나간다.
            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (State == GameState.Playing) GameSession.Suspend(); else GoToMenu();
                return;
            }

            if (State == GameState.Cleared)
            {
                if (kb.rKey.wasPressedThisFrame) Reload();
                if (kb.mKey.wasPressedThisFrame) GoToMenu();
            }
        }

        public void RestoreElapsed(float seconds) => Elapsed = seconds;

        public void Clear()
        {
            if (State != GameState.Playing) return;
            GameSave.Delete();   // 끝난 판은 이어서 할 수 없다
            State = GameState.Cleared;
            ClearTime = Elapsed;
            LockPlayer();
        }

        void OnCaught(ChaserAI who)
        {
            if (State != GameState.Playing) return;
            Debug.Log($"[GameFlow] 잡힘: {who.name} 상태={who.Current} 시간={Elapsed:F1}");
            State = GameState.Caught;
            GameSave.Delete();
            chaser = who;

            // 평소에는 꺼 둔 얼굴 조명을 잡힌 순간에만 켠다 (평소에 켜 두면 어둠 속에서 위치가 드러난다)
            foreach (var l in who.GetComponentsInChildren<Light>(true)) l.enabled = true;

            LockPlayer();
            StartCoroutine(CatchSequence());
        }

        static void FaceTuning(string chaserName, out float distScale, out float extraDown)
        {
            distScale = 1f; extraDown = 0f;
            if (chaserName.StartsWith("Chaser_B1")) { distScale = 1.65f; extraDown = -0.12f; }        // 집도의 (마스크 없는 새 얼굴: 눈까지 담도록 위를 본다)
            else if (chaserName.StartsWith("Chaser_B2")) { distScale = 1.35f; extraDown = -0.08f; }  // 익사체 (코·눈 위가 잘려서)
            else if (chaserName.StartsWith("Chaser_2F")) { distScale = 1.55f; extraDown = -0.1f; }  // 구속복 환자 (눈 위가 잘려서)
            else if (chaserName.StartsWith("Chaser_3F")) { distScale = 1.6f; extraDown = 0.12f; }     // 불탄 자
            else if (chaserName.StartsWith("Chaser_1F")) { distScale = 1.6f; extraDown = -0.06f; }      // 살덩이
        }

        void LockPlayer()
        {
            if (player != null) player.InputLocked = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        IEnumerator CatchSequence()
        {
            var cam = Camera.main;
            Transform face = chaser != null ? chaser.FaceCamPoint : null;

            if (GameAudio.Instance != null) GameAudio.Instance.PlayScream();

            if (cam != null && face != null)
            {
                // 추적자가 플레이어를 바라보게 한다 (얼굴이 정면으로 오도록)
                Vector3 look = player.transform.position - chaser.transform.position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f) chaser.transform.rotation = Quaternion.LookRotation(look);

                // 달리던 자세 대신 기본 자세로 돌려서 얼굴 앞면이 정확히 카메라를 향하게 한다
                var chaserAnim = chaser.GetComponent<ChaserAnimator>();
                if (chaserAnim != null) chaserAnim.ShowFacePose();

                cam.transform.SetParent(null, true);
                float baseFov = cam.fieldOfView;
                // 얼굴이 작은 모델(마스크·두건)은 머리 윗부분만 화면에 가득 차서 얼굴이 안 보인다: 조금 떨어져서 얼굴 쪽을 조준한다
                FaceTuning(chaser.name, out float distScale, out float extraDown);

                // 점프 스케어: 아무 예고 없이 한 프레임에 얼굴 코앞으로 컷. 번쩍이는 섬광 + 화면 꽉 찬 얼굴.
                FlashAlpha = 0.35f;

                float t = 0f;
                while (t < faceDuration)
                {
                    t += Time.deltaTime;
                    float k = Mathf.Clamp01(t / faceDuration);

                    // 처음 0.12초에 확 들이미는 펀치, 그 뒤로는 천천히 더 다가온다
                    float punch = Mathf.Clamp01(t / punchTime);
                    float dist = (Mathf.Lerp(faceStartDistance, faceEndDistance, punch * punch) - 0.12f * k) * distScale;
                    cam.fieldOfView = Mathf.Lerp(baseFov, faceFov, punch) - 4f * k;

                    // 섬광은 빠르게 사라지고, 중간에 두 번 더 번쩍인다 (스트로브)
                    // 눈이 아프지 않도록 섬광은 약하고 느리게: 컷 순간에 한 번, 이후 두 번만 은은하게
                    FlashAlpha = Mathf.MoveTowards(FlashAlpha, 0f, Time.deltaTime * 2.5f);
                    if ((t > 0.5f && t < 0.56f) || (t > 1.1f && t < 1.16f))
                        FlashAlpha = Mathf.Max(FlashAlpha, 0.18f);

                    // 붉은 기운은 느리고 약하게 맥동한다
                    TintAlpha = 0.14f + 0.06f * Mathf.Sin(t * 6f);

                    Vector3 center = face.position + Vector3.down * (aimDown + extraDown);
                    Vector3 dir = chaser.transform.forward;
                    float shake = shakeAmount * (1.6f - k) * (punch < 1f ? 0.3f : 1f);
                    Vector3 pos = center + dir * dist + Random.insideUnitSphere * shake;
                    cam.transform.position = pos;
                    var aim = Quaternion.LookRotation((center - pos).normalized);
                    // 시야를 기울이고 떨어서 방향 감각을 무너뜨린다
                    float roll = tiltDegrees * (punch >= 1f ? 1f : 0.3f) + Random.Range(-3f, 3f) * (1.4f - k);
                    cam.transform.rotation = aim * Quaternion.Euler(0f, 0f, roll);
                    yield return null;
                }
            }
            else
            {
                yield return new WaitForSeconds(faceDuration);
            }

            // 암전
            TintAlpha = 0f;
            float f = 0f;
            while (f < fadeDuration)
            {
                f += Time.deltaTime;
                FadeAlpha = Mathf.Clamp01(f / fadeDuration);
                yield return null;
            }
            FadeAlpha = 1f;

            yield return new WaitForSeconds(blackHold);
            Reload();
        }

        static void Reload()
        {
            Debug.Log("[GameFlow] 씬 다시 불러오기");
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        static void GoToMenu()
        {
            GameSession.Discard();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            SceneManager.LoadScene(MenuSceneName);
        }
    }
}
