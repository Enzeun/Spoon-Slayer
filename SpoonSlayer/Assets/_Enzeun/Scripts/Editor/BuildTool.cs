using System;
using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Enzeun.Editor
{
    /// <summary>
    /// 테스트용 Windows 빌드. 메뉴 또는 배치 모드(-executeMethod Enzeun.Editor.BuildTool.BuildWindows)로 실행한다.
    /// Localization이 쓰는 Addressables 콘텐츠를 먼저 빌드해서, 빌드 중 확인 대화상자를 피한다.
    /// 출력: 저장소 루트 Builds/SpoonSlayer_Proto_yyyy-MM-dd/SpoonSlayer.exe
    /// </summary>
    public static class BuildTool
    {
        #region Build

        [MenuItem("Enzeun/Build/Windows (테스트)")]
        public static void BuildWindows()
        {
            Build(false);
        }

        /// <summary>개발 빌드. 화면 왼쪽 아래에 에러가 뜨고 Player.log에 호출 위치가 남는다. 친구 테스트 원인 찾기용.</summary>
        [MenuItem("Enzeun/Build/Windows (개발 빌드)")]
        public static void BuildWindowsDevelopment()
        {
            Build(true);
        }

        private static void Build(bool isDevelopment)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string repoRoot = Directory.GetParent(projectRoot).FullName;
            string folder = Path.Combine(repoRoot, "Builds", "SpoonSlayer_Proto_" + DateTime.Now.ToString("yyyy-MM-dd") + (isDevelopment ? "_dev" : string.Empty));
            string exePath = Path.Combine(folder, "SpoonSlayer.exe");

            AddressableAssetSettings.BuildPlayerContent(out var addressablesResult);
            if (!string.IsNullOrEmpty(addressablesResult.Error))
            {
                Debug.LogError($"[BuildTool] : Addressables 빌드 실패 {addressablesResult.Error}");
                ExitIfBatch(1);
                return;
            }

            var sceneList = new System.Collections.Generic.List<string>();
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (scene.enabled)
                {
                    sceneList.Add(scene.path);
                }
            }

            string[] scenes = sceneList.ToArray();
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = isDevelopment ? BuildOptions.Development : BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            Debug.Log($"[BuildTool] : {summary.result}, 에러 {summary.totalErrors}, {summary.totalSize / (1024 * 1024)}MB, {summary.totalTime}, {exePath}");
            ExitIfBatch(summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        private static void ExitIfBatch(int code)
        {
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(code);
            }
        }

        #endregion
    }
}
