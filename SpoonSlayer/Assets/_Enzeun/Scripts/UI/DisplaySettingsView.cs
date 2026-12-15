using System.Collections.Generic;
using System.Globalization;
using Cysharp.Threading.Tasks;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 데모용 설정 묶음: 언어·화면 모드·해상도. 버튼을 누를 때마다 다음 값으로 넘어간다.
    /// 첫 화면과 ESC 메뉴에 같은 프리팹(Prefabs/UI/SettingsExtras)으로 들어간다.
    /// 저장: 언어는 Localization의 PlayerPrefLocaleSelector, 화면 모드·해상도는 Unity가 스스로 PlayerPrefs에 기억한다.
    /// </summary>
    public class DisplaySettingsView : MonoBehaviour
    {
        #region DisplaySettings

        [BoxGroup("버튼"), SerializeField, Required, LabelText("언어 버튼")]
        private Button _languageButton;

        [BoxGroup("버튼"), SerializeField, Required, LabelText("언어 문구")]
        private TMP_Text _languageText;

        [BoxGroup("버튼"), SerializeField, Required, LabelText("화면 모드 버튼")]
        private Button _displayModeButton;

        [BoxGroup("버튼"), SerializeField, Required, LabelText("화면 모드 문구")]
        private TMP_Text _displayModeText;

        [BoxGroup("버튼"), SerializeField, Required, LabelText("해상도 버튼")]
        private Button _resolutionButton;

        [BoxGroup("버튼"), SerializeField, Required, LabelText("해상도 문구")]
        private TMP_Text _resolutionText;

        [BoxGroup("문구"), SerializeField, LabelText("언어 ({0} = 언어 이름)")]
        private LocalizedString _languageFormat = new LocalizedString("UI", "ui.settings.language");

        [BoxGroup("문구"), SerializeField, LabelText("전체 화면")]
        private LocalizedString _fullScreenString = new LocalizedString("UI", "ui.settings.display.fullscreen");

        [BoxGroup("문구"), SerializeField, LabelText("창 모드")]
        private LocalizedString _windowedString = new LocalizedString("UI", "ui.settings.display.windowed");

        [BoxGroup("문구"), SerializeField, LabelText("해상도 ({0} = 가로x세로)")]
        private LocalizedString _resolutionFormat = new LocalizedString("UI", "ui.settings.resolution");

        private readonly List<Vector2Int> _resolutions = new List<Vector2Int>();

        private void OnEnable()
        {
            _languageButton.onClick.AddListener(OnLanguageClicked);
            _displayModeButton.onClick.AddListener(OnDisplayModeClicked);
            _resolutionButton.onClick.AddListener(OnResolutionClicked);
            LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
            BuildResolutionList();
            Refresh();
        }

        private void OnDisable()
        {
            _languageButton.onClick.RemoveListener(OnLanguageClicked);
            _displayModeButton.onClick.RemoveListener(OnDisplayModeClicked);
            _resolutionButton.onClick.RemoveListener(OnResolutionClicked);
            LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        }

        private void OnLocaleChanged(Locale locale)
        {
            Refresh();
        }

        private void BuildResolutionList()
        {
            _resolutions.Clear();
            foreach (Resolution r in Screen.resolutions)
            {
                var size = new Vector2Int(r.width, r.height);
                if (!_resolutions.Contains(size))
                {
                    _resolutions.Add(size);
                }
            }

            if (_resolutions.Count == 0)
            {
                _resolutions.Add(new Vector2Int(Screen.width, Screen.height));
            }
        }

        private void Refresh()
        {
            Locale locale = LocalizationSettings.SelectedLocale;
            _languageFormat.Arguments = new object[] { GetLanguageName(locale) };
            _languageText.text = _languageFormat.GetLocalizedString();

            bool isWindowed = Screen.fullScreenMode == FullScreenMode.Windowed;
            if (isWindowed)
            {
                _displayModeText.text = _windowedString.GetLocalizedString();
            }
            else
            {
                _displayModeText.text = _fullScreenString.GetLocalizedString();
            }

            Vector2Int current = GetCurrentSize();
            _resolutionFormat.Arguments = new object[] { $"{current.x} x {current.y}" };
            _resolutionText.text = _resolutionFormat.GetLocalizedString();
        }

        private static string GetLanguageName(Locale locale)
        {
            if (locale == null)
            {
                return "-";
            }

            CultureInfo culture = locale.Identifier.CultureInfo;
            if (culture == null)
            {
                return locale.Identifier.Code;
            }

            return culture.NativeName;
        }

        private static Vector2Int GetCurrentSize()
        {
            // 창 모드에서는 Screen.width/height가 실제 창 크기다. 전체 화면에서도 렌더 해상도와 같다.
            return new Vector2Int(Screen.width, Screen.height);
        }

        private void OnLanguageClicked()
        {
            List<Locale> locales = LocalizationSettings.AvailableLocales.Locales;
            if (locales == null || locales.Count == 0)
            {
                return;
            }

            int index = locales.IndexOf(LocalizationSettings.SelectedLocale);
            int next = (index + 1) % locales.Count;
            LocalizationSettings.SelectedLocale = locales[next];
        }

        private void OnDisplayModeClicked()
        {
            Vector2Int size = GetCurrentSize();
            if (Screen.fullScreenMode == FullScreenMode.Windowed)
            {
                Screen.SetResolution(size.x, size.y, FullScreenMode.FullScreenWindow);
            }
            else
            {
                Screen.SetResolution(size.x, size.y, FullScreenMode.Windowed);
            }

            // 화면 모드는 다음 프레임에 바뀌므로, 문구는 바꿀 값으로 바로 그린다.
            RefreshAfterChangeAsync().Forget();
        }

        private void OnResolutionClicked()
        {
            Vector2Int current = GetCurrentSize();
            int index = _resolutions.IndexOf(current);
            int next = (index + 1) % _resolutions.Count;
            Vector2Int size = _resolutions[next];
            Screen.SetResolution(size.x, size.y, Screen.fullScreenMode);
            RefreshAfterChangeAsync().Forget();
        }

        private async UniTaskVoid RefreshAfterChangeAsync()
        {
            // Screen 값은 바꾼 다음 프레임에 반영된다.
            await UniTask.Yield();
            await UniTask.Yield();
            if (this == null || !isActiveAndEnabled)
            {
                return;
            }

            Refresh();
        }

        #endregion
    }
}
