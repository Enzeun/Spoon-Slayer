using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UI;

namespace Enzeun.Runtime
{
    /// <summary>
    /// "게임 종료" 버튼. 첫 화면과 ESC 메뉴에 있다. 네트워크 정리는 종료 과정에서 NGO가 한다.
    /// </summary>
    public class QuitGameButton : MonoBehaviour
    {
        #region Quit

        [SerializeField, Required, LabelText("버튼")]
        private Button _button;

        private void OnEnable()
        {
            _button.onClick.AddListener(OnClicked);
        }

        private void OnDisable()
        {
            _button.onClick.RemoveListener(OnClicked);
        }

        private void OnClicked()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        #endregion
    }
}
