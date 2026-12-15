using TMPro;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// [임시] 기본 TMP 폰트(LiberationSans)에는 한글이 없어서, 실행할 때 Windows의 "맑은 고딕"으로 대체 폰트를 만든다.
    /// 폰트 파일을 프로젝트에 넣지 않으므로 저장소에도 포함되지 않는다.
    /// 출시 전에는 재배포 가능한 폰트(예: Noto Sans KR, OFL)로 TMP 폰트 에셋을 만들어 교체해야 한다.
    /// 맑은 고딕은 게임에 포함해 배포할 수 없고, Windows가 아닌 PC에서는 한글이 안 보인다.
    /// </summary>
    public static class KoreanFontFallback
    {
        #region Fallback

        private const string FamilyName = "Malgun Gothic";
        private const string StyleName = "Regular";

        private static TMP_FontAsset _fontAsset;

        // [사용 안 함 2026-12-15] Noto Sans KR(Fonts/NotoSansKR-VariableFont_wght SDF)로 교체했다. 파일 삭제는 사용자 컨펌 후.
        private static void Install()
        {
            if (_fontAsset == null)
            {
                _fontAsset = TMP_FontAsset.CreateFontAsset(FamilyName, StyleName);
            }

            if (_fontAsset == null)
            {
                Debug.LogWarning("[KoreanFontFallback] : 맑은 고딕을 찾지 못해 한글이 표시되지 않을 수 있습니다.");
                return;
            }

            var fallbacks = TMP_Settings.fallbackFontAssets;
            if (fallbacks != null && !fallbacks.Contains(_fontAsset))
            {
                fallbacks.Add(_fontAsset);
            }

            // 에디터에서 TMP Settings 에셋에 런타임 폰트가 저장되지 않도록 끝날 때 뺀다.
            Application.quitting -= Uninstall;
            Application.quitting += Uninstall;
        }

        private static void Uninstall()
        {
            var fallbacks = TMP_Settings.fallbackFontAssets;
            if (fallbacks != null && _fontAsset != null)
            {
                fallbacks.Remove(_fontAsset);
            }
        }

        #endregion
    }
}
