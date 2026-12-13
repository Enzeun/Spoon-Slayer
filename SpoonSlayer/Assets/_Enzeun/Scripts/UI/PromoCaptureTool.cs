using System;
using System.IO;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 홍보 자료(스팀 캡슐·스크린샷·트레일러) 촬영용 도구. 첫 화면(Bootstrap)에 하나 두고 씬이 바뀌어도 유지한다.
    /// F12 = 스크린샷(배율 저장), F10 = 화면의 UI 모두 숨기기/보이기.
    /// 개발·촬영용 키라서 입력 에셋(SpoonSlayerInput)에 넣지 않고 Keyboard.current를 직접 읽는다(2026-12-12 판단, 출시 전 정리 대상).
    /// </summary>
    public class PromoCaptureTool : MonoBehaviour
    {
        #region Settings

        [BoxGroup("설정"), SerializeField, LabelText("빌드에서도 켜기")]
        private bool _enableInBuild = true;

        [BoxGroup("설정"), SerializeField, LabelText("스크린샷 배율"), Range(1, 4)]
        private int _superSize = 2;

        [BoxGroup("설정"), SerializeField, LabelText("저장 폴더 이름 (persistentDataPath 아래)")]
        private string _folderName = "Screenshots";

        #endregion

        #region State

        [ShowInInspector, ReadOnly, LabelText("UI 숨김 중")]
        public bool IsUiHidden { get; private set; }

        [ShowInInspector, ReadOnly, LabelText("마지막 저장 경로")]
        public string LastPath { get; private set; }

        private static PromoCaptureTool _instance;

        #endregion

        #region Lifecycle

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            DontDestroyOnLoad(gameObject);
            if (!Application.isEditor && !_enableInBuild)
            {
                enabled = false;
            }
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.f12Key.wasPressedThisFrame)
            {
                TakeScreenshot();
            }

            if (keyboard.f10Key.wasPressedThisFrame)
            {
                SetUiHidden(!IsUiHidden);
            }
        }

        #endregion

        #region Capture

        /// <summary>
        /// 화면을 배율대로 PNG로 저장한다. 파일 이름은 시각이라 겹치지 않는다.
        /// </summary>
        [Button("스크린샷")]
        public void TakeScreenshot()
        {
            string folder = Path.Combine(Application.persistentDataPath, _folderName);
            Directory.CreateDirectory(folder);
            LastPath = Path.Combine(folder, $"SpoonSlayer_{DateTime.Now:yyyyMMdd_HHmmss_fff}.png");
            ScreenCapture.CaptureScreenshot(LastPath, _superSize);
#if UNITY_EDITOR
            Debug.Log($"[PromoCaptureTool] : 스크린샷 저장 {LastPath}");
#endif
        }

        /// <summary>
        /// 열린 씬의 최상위 캔버스를 모두 끄거나 켠다. 숨긴 뒤 새로 열린 씬의 UI는 다음에 누를 때 같이 숨겨진다.
        /// </summary>
        [Button("UI 숨기기 토글")]
        public void SetUiHidden(bool hidden)
        {
            IsUiHidden = hidden;
            Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i].isRootCanvas)
                {
                    canvases[i].enabled = !hidden;
                }
            }
        }

        #endregion
    }
}
