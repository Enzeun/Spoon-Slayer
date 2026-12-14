using System;
using System.Collections.Generic;
using System.IO;
using Enzeun.SO;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 저장 파일 형식(JSON). 필드 이름을 바꾸면 기존 저장이 사라지므로 바꾸지 않는다.
    /// </summary>
    [Serializable]
    public class ProgressSaveData
    {
        public int version = 1;
        public int currency;
        public List<string> nodeIds = new List<string>();
        public List<int> nodeLevels = new List<int>();
        public List<string> clearedBosses = new List<string>();
    }

    /// <summary>
    /// 칸을 열 수 있는지 결과. 0번은 런타임 상태 규칙에 따라 Normal(열 수 있음).
    /// </summary>
    public enum SkillUpgradeCheck
    {
        Normal = 0,
        MaxLevel = 1,
        TierLocked = 2,
        NeedPrevious = 3,
        NotEnoughCurrency = 4,
    }

    /// <summary>
    /// 내 영구 성장 기록: 보상 재화, 스킬 트리에서 연 칸, 처음 깬 보스(= Tier·보스 해금).
    /// GDD(확정 2026-12-11): 강화·보스 해금·Tier는 영구 저장되는 개인 기록이다.
    /// 저장 위치: Application.persistentDataPath/progress[_프로필].json. 실행 인자 "-profile 이름"으로 파일을 나눈다
    /// (같은 PC에서 두 창을 띄워 시험할 때 서로 덮어쓰지 않게).
    /// 런타임 상태라 SO가 아니라 정적 클래스다. 처음 쓸 때 자동으로 불러온다.
    /// </summary>
    public static class PlayerProgress
    {
        #region Data

        /// <summary>보상 재화가 바뀔 때만 발생한다(이전, 다음).</summary>
        public static event Action<int, int> CurrencyChanged;

        /// <summary>칸 단계가 바뀔 때만 발생한다(칸 ID, 새 단계).</summary>
        public static event Action<string, int> NodeLevelChanged;

        /// <summary>보스를 처음 깼을 때만 발생한다(보스 ID, 깬 보스 수).</summary>
        public static event Action<string, int> BossCleared;

        private static ProgressSaveData _data;
        private static readonly Dictionary<string, int> Levels = new Dictionary<string, int>();

        /// <summary>트리의 시작 칸. 처음부터 열려 있다(2026-12-14 사용자 결정).</summary>
        private const string StartNodeId = "grip";

        public static int Currency
        {
            get
            {
                EnsureLoaded();
                return _data.currency;
            }
        }

        /// <summary>연 칸의 단계 합(총 강화 횟수). 숟가락 외형을 정한다.</summary>
        public static int TotalUpgrades
        {
            get
            {
                EnsureLoaded();
                int total = 0;
                foreach (int level in Levels.Values)
                {
                    total += level;
                }

                return total;
            }
        }

        /// <summary>처음 깬 보스 수. Tier 해금 수와 같다.</summary>
        public static int ClearedBossCount
        {
            get
            {
                EnsureLoaded();
                return _data.clearedBosses.Count;
            }
        }

        public static int GetLevel(string nodeId)
        {
            EnsureLoaded();
            return Levels.TryGetValue(nodeId, out int level) ? level : 0;
        }

        public static bool IsBossCleared(string bossId)
        {
            EnsureLoaded();
            return _data.clearedBosses.Contains(bossId);
        }

        /// <summary>
        /// 지금 열 수 있는 가장 뒤 Tier 번호. Tier 수 5, 보스 0마리면 5(= 5T만), 1마리면 4(= 4T까지).
        /// </summary>
        public static int GetOpenTier(SkillTreeData tree)
        {
            return Mathf.Max(1, tree.TierCount - ClearedBossCount);
        }

        #endregion

        #region Change

        public static void AddCurrency(int amount)
        {
            EnsureLoaded();
            if (amount == 0)
            {
                return;
            }

            int prev = _data.currency;
            _data.currency = Mathf.Max(0, prev + amount);
            Save();
            if (prev != _data.currency)
            {
                CurrencyChanged?.Invoke(prev, _data.currency);
            }
        }

        /// <summary>
        /// 보스를 깼다고 기록한다. 처음 깬 보스면 true(새 Tier가 열린다).
        /// </summary>
        public static bool MarkBossCleared(string bossId)
        {
            EnsureLoaded();
            if (string.IsNullOrEmpty(bossId) || _data.clearedBosses.Contains(bossId))
            {
                return false;
            }

            _data.clearedBosses.Add(bossId);
            Save();
            BossCleared?.Invoke(bossId, _data.clearedBosses.Count);
            return true;
        }

        public static SkillUpgradeCheck CheckUpgrade(SkillTreeData tree, SkillNode node)
        {
            int level = GetLevel(node.Id);
            if (level >= node.MaxLevel)
            {
                return SkillUpgradeCheck.MaxLevel;
            }

            SkillLevel next = node.Levels[level];
            if (next.Tier < GetOpenTier(tree))
            {
                return SkillUpgradeCheck.TierLocked;
            }

            if (!string.IsNullOrEmpty(node.RequiredNodeId) && GetLevel(node.RequiredNodeId) < node.RequiredLevel)
            {
                return SkillUpgradeCheck.NeedPrevious;
            }

            if (Currency < next.Cost)
            {
                return SkillUpgradeCheck.NotEnoughCurrency;
            }

            return SkillUpgradeCheck.Normal;
        }

        /// <summary>칸을 한 단계 연다. 열면 true.</summary>
        public static bool TryUpgrade(SkillTreeData tree, SkillNode node)
        {
            if (CheckUpgrade(tree, node) != SkillUpgradeCheck.Normal)
            {
                return false;
            }

            int level = GetLevel(node.Id);
            int cost = node.Levels[level].Cost;
            int prevCurrency = _data.currency;
            _data.currency -= cost;
            Levels[node.Id] = level + 1;
            Save();

            if (cost != 0)
            {
                CurrencyChanged?.Invoke(prevCurrency, _data.currency);
            }

            NodeLevelChanged?.Invoke(node.Id, level + 1);
            return true;
        }

        /// <summary>
        /// 모두 지우고 처음 상태로(테스트용). 되돌릴 수 없다.
        /// GDD 미결정: 강화 되돌리기(초기화)를 플레이어에게 줄지. 지금은 테스트 버튼으로만 쓴다.
        /// </summary>
        public static void ResetAll()
        {
            _data = new ProgressSaveData();
            Levels.Clear();
            OpenStartNode();
            Save();
            CurrencyChanged?.Invoke(0, 0);
            NodeLevelChanged?.Invoke(string.Empty, 0);
        }

        #endregion

        #region SaveLoad

        private static string _path;

        private static string SavePath
        {
            get
            {
                if (_path == null)
                {
                    _path = Path.Combine(Application.persistentDataPath, "progress" + ReadProfileSuffix() + ".json");
                }

                return _path;
            }
        }

        private static string ReadProfileSuffix()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-profile")
                {
                    return "_" + args[i + 1];
                }
            }

            return string.Empty;
        }

        private static void EnsureLoaded()
        {
            if (_data != null)
            {
                return;
            }

            _data = new ProgressSaveData();
            try
            {
                if (File.Exists(SavePath))
                {
                    ProgressSaveData loaded = JsonUtility.FromJson<ProgressSaveData>(File.ReadAllText(SavePath));
                    if (loaded != null)
                    {
                        _data = loaded;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[PlayerProgress] : 저장 파일을 읽지 못해 처음부터 시작한다. {e.Message}");
            }

            Levels.Clear();
            int count = Mathf.Min(_data.nodeIds.Count, _data.nodeLevels.Count);
            for (int i = 0; i < count; i++)
            {
                Levels[_data.nodeIds[i]] = _data.nodeLevels[i];
            }

            OpenStartNode();
        }

        /// <summary>시작 칸(숟가락 쥐기)이 닫혀 있으면 1단계로 연다. 저장은 다음 변경 때 함께 된다.</summary>
        private static void OpenStartNode()
        {
            if (!Levels.TryGetValue(StartNodeId, out int level) || level < 1)
            {
                Levels[StartNodeId] = 1;
            }
        }

        private static void Save()
        {
            _data.nodeIds.Clear();
            _data.nodeLevels.Clear();
            foreach (KeyValuePair<string, int> pair in Levels)
            {
                _data.nodeIds.Add(pair.Key);
                _data.nodeLevels.Add(pair.Value);
            }

            try
            {
                File.WriteAllText(SavePath, JsonUtility.ToJson(_data, true));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[PlayerProgress] : 저장하지 못했다. {e.Message}");
            }
        }

        /// <summary>도메인 리로드를 끈 Play 모드에서도 실행마다 파일에서 다시 읽게 비운다.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _data = null;
            _path = null;
            Levels.Clear();
            CurrencyChanged = null;
            NodeLevelChanged = null;
            BossCleared = null;
        }

        #endregion
    }
}
