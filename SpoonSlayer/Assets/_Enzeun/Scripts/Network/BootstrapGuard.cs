using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 전투 씬을 에디터에서 바로 Play하면 NetworkManager가 없다. 그럴 때 첫 화면(빌드 0번 씬)으로 보낸다.
    /// 전투 씬의 다른 컴포넌트보다 먼저 확인한다.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class BootstrapGuard : MonoBehaviour
    {
        #region Guard

        private void Awake()
        {
            if (NetworkManager.Singleton != null)
            {
                return;
            }

#if UNITY_EDITOR
            Debug.Log("[BootstrapGuard] : NetworkManager가 없어 첫 화면으로 이동한다.");
#endif
            SceneManager.LoadScene(0);
        }

        #endregion
    }
}
