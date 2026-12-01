using System.Collections.Generic;
using Escape.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Escape.Core
{
    /// <summary>
    /// 진행 중인 판을 멈춰 두고 메인 화면으로 나갔다가 "이어서 하기"로 그대로 돌아오는 기능.
    /// 게임 씬은 지우지 않고 그대로 둔다: 시간을 멈추고(timeScale 0), 소리를 멈추고, 카메라·소리 수신기·HUD를 끄고,
    /// 메인 메뉴 씬을 위에 겹쳐 불러온다. 이어서 하기는 겹친 메뉴를 내리고 다시 켜기만 한다.
    /// 저장 파일은 만들지 않는다. 프로그램을 끄면 이어서 할 판은 사라진다.
    /// </summary>
    public static class GameSession
    {
        /// <summary>멈춰 둔 판이 있으면 true. 메인 메뉴의 "이어서 하기"가 이걸 본다.</summary>
        public static bool Suspended { get; private set; }

        static readonly List<Behaviour> turnedOff = new List<Behaviour>();
        static PlayerController player;
        static bool wasInputLocked;
        static CursorLockMode prevLock;
        static bool prevVisible;

        /// <summary>플레이 중인 판을 멈추고 메인 메뉴를 겹쳐 띄운다.</summary>
        public static void Suspend()
        {
            if (Suspended) return;
            var scene = SceneManager.GetActiveScene();

            GameSave.Save();   // 껐다 켜도 이어서 할 수 있게 파일로도 남긴다

            turnedOff.Clear();
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var c in root.GetComponentsInChildren<Camera>(true)) Off(c);
                foreach (var l in root.GetComponentsInChildren<AudioListener>(true)) Off(l);
                foreach (var h in root.GetComponentsInChildren<Escape.UI.HUD>(true)) Off(h);
            }

            player = Object.FindFirstObjectByType<PlayerController>();
            if (player != null) { wasInputLocked = player.InputLocked; player.InputLocked = true; }
            prevLock = Cursor.lockState; prevVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            Time.timeScale = 0f;
            AudioListener.pause = true;
            Suspended = true;
            SceneManager.LoadScene(GameFlow.MenuSceneName, LoadSceneMode.Additive);
        }

        static void Off(Behaviour b)
        {
            if (b == null || !b.enabled) return;
            b.enabled = false;
            turnedOff.Add(b);
        }

        /// <summary>멈춰 둔 판으로 그대로 돌아간다.</summary>
        public static void Resume()
        {
            if (!Suspended) return;
            Suspended = false;

            var menu = SceneManager.GetSceneByName(GameFlow.MenuSceneName);
            if (menu.isLoaded) SceneManager.UnloadSceneAsync(menu);

            foreach (var b in turnedOff) if (b != null) b.enabled = true;
            turnedOff.Clear();

            if (player != null) player.InputLocked = wasInputLocked;
            Cursor.lockState = prevLock;
            Cursor.visible = prevVisible;

            AudioListener.pause = false;
            Time.timeScale = 1f;
        }

        /// <summary>멈춰 둔 판을 버린다 (처음부터 하기 직전, 또는 판이 끝났을 때).</summary>
        public static void Discard()
        {
            Suspended = false;
            turnedOff.Clear();
            player = null;
            AudioListener.pause = false;
            Time.timeScale = 1f;
        }
    }
}
