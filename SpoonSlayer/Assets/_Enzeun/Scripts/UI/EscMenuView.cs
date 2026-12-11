using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;

namespace Enzeun.Runtime
{
    /// <summary>
    /// ESC 메뉴: 마우스 감도·볼륨·첫 화면으로. 멀티플레이라 시간은 멈추지 않는다.
    /// 열려 있는 동안 내 플레이어 입력을 끈다(끄면 PlayerInputReader가 커서를 풀어 준다).
    /// 닫을 때는 메뉴가 끈 입력만, 판이 진행 중일 때만 다시 켠다(결과 화면은 MatchManager가 입력을 끈다).
    /// 설정 값은 <see cref="GameSettings"/>가 저장한다.
    /// </summary>
    public class EscMenuView : MonoBehaviour
    {
        #region Menu

        [BoxGroup("대상"), SerializeField, Required, LabelText("판")]
        private MatchManager _match;

        [BoxGroup("대상"), SerializeField, Required, LabelText("오디오 믹서")]
        private AudioMixer _mixer;

        [BoxGroup("화면"), SerializeField, Required, LabelText("메뉴 루트")]
        private GameObject _root;

        [BoxGroup("화면"), SerializeField, Required, LabelText("마우스 감도")]
        private Slider _sensitivity;

        [BoxGroup("화면"), SerializeField, Required, LabelText("마우스 감도 숫자")]
        private TMP_Text _sensitivityValue;

        [BoxGroup("화면"), SerializeField, Required, LabelText("전체 볼륨")]
        private Slider _master;

        [BoxGroup("화면"), SerializeField, Required, LabelText("음악 볼륨")]
        private Slider _music;

        [BoxGroup("화면"), SerializeField, Required, LabelText("효과음 볼륨")]
        private Slider _sfx;

        [BoxGroup("화면"), SerializeField, Required, LabelText("계속하기 버튼")]
        private Button _resumeButton;

        [BoxGroup("화면"), SerializeField, Required, LabelText("첫 화면으로 버튼")]
        private Button _leaveButton;

        [ShowInInspector, ReadOnly, LabelText("열림")]
        public bool IsOpen { get; private set; }

        private SpoonSlayerInput _input;
        private PlayerInputReader _disabledReader;

        private void Awake()
        {
            _input = new SpoonSlayerInput();
            GameSettings.Load();
            _root.SetActive(false);

            // 범위는 리스너를 붙이기(OnEnable) 전에 정한다. 범위를 바꾸면 슬라이더가 값을 고치며 변경 이벤트를 보내,
            // 리스너가 있으면 그 값(예: 감도 최솟값)이 설정으로 저장돼 버린다.
            _sensitivity.minValue = GameSettings.MinSensitivity;
            _sensitivity.maxValue = GameSettings.MaxSensitivity;
            _master.minValue = 0f;
            _master.maxValue = 1f;
            _music.minValue = 0f;
            _music.maxValue = 1f;
            _sfx.minValue = 0f;
            _sfx.maxValue = 1f;
        }

        private void OnEnable()
        {
            _input.UI.Enable();
            _sensitivity.onValueChanged.AddListener(OnSensitivityChanged);
            _master.onValueChanged.AddListener(OnMasterChanged);
            _music.onValueChanged.AddListener(OnMusicChanged);
            _sfx.onValueChanged.AddListener(OnSfxChanged);
            _resumeButton.onClick.AddListener(Close);
            _leaveButton.onClick.AddListener(OnLeaveClicked);
        }

        private void OnDisable()
        {
            _input.UI.Disable();
            _sensitivity.onValueChanged.RemoveListener(OnSensitivityChanged);
            _master.onValueChanged.RemoveListener(OnMasterChanged);
            _music.onValueChanged.RemoveListener(OnMusicChanged);
            _sfx.onValueChanged.RemoveListener(OnSfxChanged);
            _resumeButton.onClick.RemoveListener(Close);
            _leaveButton.onClick.RemoveListener(OnLeaveClicked);
        }

        private void OnDestroy()
        {
            _input.Dispose();
        }

        private void Start()
        {
            // MMSoundManager가 시작할 때 믹서를 자기 설정값으로 맞추므로, 전투 씬이 열릴 때마다 내 설정을 다시 넣는다.
            GameSettings.ApplyAudio(_mixer);
        }

        private void Update()
        {
            if (!_input.UI.Pause.WasPressedThisFrame())
            {
                return;
            }

            if (IsOpen)
            {
                Close();
            }
            else
            {
                Open();
            }
        }

        public void Open()
        {
            if (IsOpen)
            {
                return;
            }

            IsOpen = true;
            RefreshValues();
            _root.SetActive(true);

            PlayerCombatant local = PlayerCombatant.Local;
            if (local == null)
            {
                return;
            }

            PlayerInputReader reader = local.GetComponent<PlayerInputReader>();
            if (reader != null && reader.enabled)
            {
                reader.enabled = false;
                _disabledReader = reader;
            }
        }

        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            IsOpen = false;
            _root.SetActive(false);

            // 메뉴가 끈 입력만, 판이 아직 진행 중일 때만 다시 켠다.
            if (_disabledReader != null && _match.State == MatchState.Normal)
            {
                _disabledReader.enabled = true;
            }

            _disabledReader = null;
        }

        private void RefreshValues()
        {
            _sensitivity.SetValueWithoutNotify(GameSettings.MouseSensitivity);
            _master.SetValueWithoutNotify(GameSettings.GetVolume(VolumeType.Master));
            _music.SetValueWithoutNotify(GameSettings.GetVolume(VolumeType.Music));
            _sfx.SetValueWithoutNotify(GameSettings.GetVolume(VolumeType.Sfx));
            RefreshSensitivityText();
        }

        private void RefreshSensitivityText()
        {
            _sensitivityValue.text = GameSettings.MouseSensitivity.ToString("0.0");
        }

        private void OnSensitivityChanged(float value)
        {
            GameSettings.SetMouseSensitivity(value);
            RefreshSensitivityText();
        }

        private void OnMasterChanged(float value)
        {
            GameSettings.SetVolume(VolumeType.Master, value);
            GameSettings.ApplyAudio(_mixer);
        }

        private void OnMusicChanged(float value)
        {
            GameSettings.SetVolume(VolumeType.Music, value);
            GameSettings.ApplyAudio(_mixer);
        }

        private void OnSfxChanged(float value)
        {
            GameSettings.SetVolume(VolumeType.Sfx, value);
            GameSettings.ApplyAudio(_mixer);
        }

        private void OnLeaveClicked()
        {
            if (NetworkSession.Instance != null)
            {
                NetworkSession.Instance.ReturnToMenu();
            }
        }

        #endregion
    }
}
