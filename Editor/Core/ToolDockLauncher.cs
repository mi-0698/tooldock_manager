using System;
using ToolDock.Data;
using UnityEditor;
using UnityEngine;

namespace ToolDock.Core
{
    public static class ToolDockLauncher
    {
        public static bool Execute(
            ToolAction action,
            DiscoveredTool tool,
            ToolDockConfig config,
            out string statusMessage)
        {
            statusMessage = string.Empty;

            if (action == null || !action.IsValid)
            {
                statusMessage = "実行先が設定されていません。編集ボタンから起動先を設定してください。";
                return false;
            }

            try
            {
                bool ok = false;
                switch (action.Kind)
                {
                    case ToolActionKind.MenuItem:
                        ok = EditorApplication.ExecuteMenuItem(action.Target);
                        if (!ok)
                        {
                            statusMessage = $"メニューを実行できませんでした: {action.Target}（未導入または現在の選択状態では無効です）";
                        }
                        break;

                    case ToolActionKind.UserPreferences:
                        SettingsService.OpenUserPreferences(action.Target);
                        ok = true;
                        break;

                    case ToolActionKind.ProjectSettings:
                        SettingsService.OpenProjectSettings(action.Target);
                        ok = true;
                        break;

                    case ToolActionKind.EditorWindowType:
                        ok = OpenEditorWindowByTypeName(action.Target, out statusMessage);
                        break;

                    case ToolActionKind.AssetPath:
                        var asset = AssetDatabase.LoadMainAssetAtPath(action.Target);
                        if (asset != null)
                        {
                            EditorGUIUtility.PingObject(asset);
                            Selection.activeObject = asset;
                            ok = true;
                        }
                        else
                        {
                            statusMessage = $"アセットが見つかりません: {action.Target}";
                        }
                        break;

                    case ToolActionKind.Url:
                        Application.OpenURL(action.Target);
                        ok = true;
                        break;
                }

                if (ok && tool != null && config != null)
                {
                    var ov = config.GetOrCreateOverride(tool.Id, tool.DefaultDisplayName, tool.DefaultAuthor);
                    ov.LastUsedUtcTicks = DateTime.UtcNow.Ticks;
                    ov.UseCount++;
                    ToolDockConfigStore.Save(config);
                }

                return ok;
            }
            catch (Exception ex)
            {
                statusMessage = $"ツールの起動中にエラーが発生しました: {ex.Message}";
                Debug.LogException(ex);
                return false;
            }
        }

        private static bool OpenEditorWindowByTypeName(string fullTypeName, out string error)
        {
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(fullTypeName))
            {
                error = "ウィンドウ型名が空です。";
                return false;
            }

            Type targetType = null;
            var windowTypes = TypeCache.GetTypesDerivedFrom<EditorWindow>();
            for (int i = 0; i < windowTypes.Count; i++)
            {
                if (string.Equals(windowTypes[i].FullName, fullTypeName, StringComparison.Ordinal))
                {
                    targetType = windowTypes[i];
                    break;
                }
            }

            if (targetType == null)
            {
                error = $"EditorWindow型が見つかりません: {fullTypeName}";
                return false;
            }

            var window = EditorWindow.GetWindow(targetType);
            if (window != null)
            {
                window.Show();
                window.Focus();
                return true;
            }

            error = $"ウィンドウを開けませんでした: {fullTypeName}";
            return false;
        }
    }
}
