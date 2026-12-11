using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// Steam 방에 있을 때만 "F1: 친구 초대" 안내를 보인다. 문구는 자식의 Localize String Event가 띄운다.
    /// </summary>
    public class InviteHintView : MonoBehaviour
    {
        #region Hint

        [SerializeField, Required, LabelText("안내 오브젝트")]
        private GameObject _hint;

        private void Update()
        {
            bool isVisible = NetworkSession.Instance != null && NetworkSession.Instance.HasLobby;
            if (_hint.activeSelf != isVisible)
            {
                _hint.SetActive(isVisible);
            }
        }

        #endregion
    }
}
