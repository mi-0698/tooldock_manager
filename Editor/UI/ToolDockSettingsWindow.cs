using System;
using System.Collections.Generic;
using ToolDock.Data;
using UnityEditor;
using UnityEngine;

namespace ToolDock.UI
{
    /// <summary>
    /// Dedicated settings window for ToolDock Manager (also shared with Unity Preferences).
    /// </summary>
    public class ToolDockSettingsWindow : EditorWindow
    {
        private ToolDockConfig _config;
        private List<string> _detectedAuthors;
        private Action _onChanged;
        private int _tab; // 0: 一般, 1: タグ, 2: 開発者名寄せ, 3: データ管理
        private Vector2 _scroll;

        private string _newTagName = string.Empty;
        private Color _newTagColor = new Color(0.29f, 0.62f, 1f, 1f);
        private string _newAliasFrom = string.Empty;
        private string _newAliasTo = string.Empty;

        public static void Open(
            ToolDockConfig config,
            List<string> detectedAuthors,
            int initialTab = 0,
            Action onChanged = null,
            string prefillAliasFrom = null)
        {
            var win = GetWindow<ToolDockSettingsWindow>(true, "ToolDock Manager 設定");
            win.minSize = new Vector2(480f, 440f);
            win._config = config ?? ToolDockConfigStore.Load();
            win._detectedAuthors = detectedAuthors ?? new List<string>();
            win._tab = Mathf.Clamp(initialTab, 0, 3);
            win._onChanged = onChanged;
            if (!string.IsNullOrEmpty(prefillAliasFrom))
            {
                win._newAliasFrom = prefillAliasFrom;
            }
            win.ShowUtility();
            win.Focus();
        }

        private void OnEnable()
        {
            if (_config == null)
            {
                _config = ToolDockConfigStore.Load();
            }
            if (_detectedAuthors == null)
            {
                _detectedAuthors = new List<string>();
            }
        }

        private void OnGUI()
        {
            if (_config == null) _config = ToolDockConfigStore.Load();
            ToolDockStyles.EnsureInitialized();

            _tab = GUILayout.Toolbar(_tab, new[]
            {
                "一般設定",
                "タグ管理",
                "開発者名寄せ",
                "データ管理"
            });

            EditorGUILayout.Space(6);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            switch (_tab)
            {
                case 0:
                    DrawGeneralSettings(_config, NotifyChanged);
                    break;
                case 1:
                    DrawTagsSettings();
                    break;
                case 2:
                    DrawAuthorAliasSettings();
                    break;
                case 3:
                    DrawDataManagementSettings(_config, loaded =>
                    {
                        _config = loaded;
                        NotifyChanged();
                    });
                    break;
            }

            EditorGUILayout.EndScrollView();
        }

        private void NotifyChanged()
        {
            ToolDockConfigStore.Save(_config);
            _onChanged?.Invoke();
            ToolDockWindow.RefreshOpenWindows();
        }

        internal static void DrawGeneralSettings(ToolDockConfig config, Action onChanged)
        {
            EditorGUILayout.LabelField("表示・レイアウト", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUI.BeginChangeCheck();

                config.GroupByAuthor = EditorGUILayout.ToggleLeft("同じ開発者のツールをグループ化して表示", config.GroupByAuthor);
                config.ShowVersionBadge = EditorGUILayout.ToggleLeft("カードにパッケージバージョン (vX.Y.Z) を表示", config.ShowVersionBadge);

                EditorGUILayout.Space(4);
                string[] sortLabels = { "名前順", "最近使った順", "お気に入り優先" };
                config.SortMode = (ToolSortMode)EditorGUILayout.Popup("デフォルトの並び順", (int)config.SortMode, sortLabels);

                EditorGUILayout.Space(4);
                config.TwoPaneBreakpointWidth = EditorGUILayout.Slider(
                    new GUIContent("2ペイン切替幅 (px)", "ウィンドウ幅がこの値以上のとき左サイドバー付きの2ペイン、未満のとき1カラム表示になります"),
                    config.TwoPaneBreakpointWidth,
                    400f,
                    900f);

                if (EditorGUI.EndChangeCheck())
                {
                    onChanged?.Invoke();
                }
            }

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("検出・フィルタ表示", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUI.BeginChangeCheck();

                config.ShowHiddenTools = EditorGUILayout.ToggleLeft("非表示にしたツールも一覧に表示する", config.ShowHiddenTools);
                config.ShowUninstalledGlobalTools = EditorGUILayout.ToggleLeft(
                    "他プロジェクトで登録した未導入ツール（お気に入り・タグ付き）も表示する",
                    config.ShowUninstalledGlobalTools);
                config.IncludeContextMenusInSublist = EditorGUILayout.ToggleLeft(
                    "各ツールのサブメニューに Assets / GameObject / CONTEXT メニューも含める",
                    config.IncludeContextMenusInSublist);

                if (EditorGUI.EndChangeCheck())
                {
                    onChanged?.Invoke();
                }
            }
        }

        private void DrawTagsSettings()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("新しいタグを追加", EditorStyles.boldLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    _newTagName = EditorGUILayout.TextField(_newTagName);
                    _newTagColor = EditorGUILayout.ColorField(GUIContent.none, _newTagColor, false, false, false, GUILayout.Width(44));
                    if (GUILayout.Button("追加", GUILayout.Width(58)) && !string.IsNullOrWhiteSpace(_newTagName))
                    {
                        string trimmed = _newTagName.Trim();
                        if (_config.GetTag(trimmed) == null)
                        {
                            _config.Tags.Add(new TagDefinition(trimmed, "#" + ColorUtility.ToHtmlStringRGB(_newTagColor)));
                            NotifyChanged();
                        }
                        _newTagName = string.Empty;
                        GUI.FocusControl(null);
                    }
                }
            }

            EditorGUILayout.Space(6);
            int removeIdx = -1;
            for (int i = 0; i < _config.Tags.Count; i++)
            {
                var tag = _config.Tags[i];
                using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                {
                    Color col = tag.GetColor();
                    Color nextCol = EditorGUILayout.ColorField(GUIContent.none, col, false, false, false, GUILayout.Width(40));
                    if (nextCol != col)
                    {
                        tag.ColorHex = "#" + ColorUtility.ToHtmlStringRGB(nextCol);
                        NotifyChanged();
                    }

                    string oldName = tag.Name;
                    string nextName = EditorGUILayout.DelayedTextField(tag.Name);
                    if (!string.IsNullOrWhiteSpace(nextName) && !string.Equals(oldName, nextName.Trim(), StringComparison.Ordinal))
                    {
                        string trimmed = nextName.Trim();
                        tag.Name = trimmed;
                        RenameTagEverywhere(oldName, trimmed);
                        NotifyChanged();
                    }

                    if (GUILayout.Button("削除", GUILayout.Width(48)))
                    {
                        removeIdx = i;
                    }
                }
            }

            if (removeIdx >= 0)
            {
                string removedName = _config.Tags[removeIdx].Name;
                _config.Tags.RemoveAt(removeIdx);
                RemoveTagEverywhere(removedName);
                NotifyChanged();
            }
        }

        private void DrawAuthorAliasSettings()
        {
            EditorGUILayout.HelpBox(
                "同じ開発者のツールが別名で検出される場合（例: Assets版とVPM版、別名義など）、\n「元の開発者名 → 統合先の名前」を登録すると1つの開発者グループにまとまります。",
                MessageType.Info);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("名寄せルールを追加", EditorStyles.boldLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    _newAliasFrom = EditorGUILayout.TextField("元の名前", _newAliasFrom);
                    if (GUILayout.Button("▼", GUILayout.Width(26)))
                    {
                        ShowAuthorDropdown(a => _newAliasFrom = a);
                    }
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    _newAliasTo = EditorGUILayout.TextField("統合先の名前", _newAliasTo);
                    if (GUILayout.Button("▼", GUILayout.Width(26)))
                    {
                        ShowAuthorDropdown(a => _newAliasTo = a);
                    }
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.FlexibleSpace();
                    using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(_newAliasFrom) || string.IsNullOrWhiteSpace(_newAliasTo)))
                    {
                        if (GUILayout.Button("ルールを追加", GUILayout.Width(100)))
                        {
                            _config.AuthorAliases.Add(new AuthorAlias
                            {
                                FromAuthor = _newAliasFrom.Trim(),
                                ToAuthor = _newAliasTo.Trim()
                            });
                            _newAliasFrom = string.Empty;
                            _newAliasTo = string.Empty;
                            NotifyChanged();
                        }
                    }
                }
            }

            EditorGUILayout.Space(6);
            int removeIdx = -1;
            for (int i = 0; i < _config.AuthorAliases.Count; i++)
            {
                var alias = _config.AuthorAliases[i];
                using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField($"{alias.FromAuthor}  →  {alias.ToAuthor}", EditorStyles.boldLabel);
                    if (GUILayout.Button("削除", GUILayout.Width(48)))
                    {
                        removeIdx = i;
                    }
                }
            }

            if (removeIdx >= 0)
            {
                _config.AuthorAliases.RemoveAt(removeIdx);
                NotifyChanged();
            }
        }

        internal static void DrawDataManagementSettings(ToolDockConfig config, Action<ToolDockConfig> onConfigReplaced)
        {
            EditorGUILayout.LabelField("グローバル設定ファイル（全プロジェクト共通）", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("保存先パス:", EditorStyles.miniBoldLabel);
                EditorGUILayout.SelectableLabel(ToolDockConfigStore.ConfigFilePath, EditorStyles.textField, GUILayout.Height(20f));

                EditorGUILayout.Space(4);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("保存フォルダを開く", GUILayout.Height(24)))
                    {
                        ToolDockConfigStore.RevealConfigFolder();
                    }
                    if (GUILayout.Button("JSONエクスポート...", GUILayout.Height(24)))
                    {
                        string path = EditorUtility.SaveFilePanel("ToolDock設定をエクスポート", "", "tooldock_config.json", "json");
                        if (!string.IsNullOrEmpty(path))
                        {
                            ToolDockConfigStore.ExportToFile(config, path);
                        }
                    }
                    if (GUILayout.Button("JSONインポート...", GUILayout.Height(24)))
                    {
                        string path = EditorUtility.OpenFilePanel("ToolDock設定をインポート", "", "json");
                        if (!string.IsNullOrEmpty(path) && ToolDockConfigStore.ImportFromFile(path, out var imported))
                        {
                            onConfigReplaced?.Invoke(imported);
                        }
                    }
                }
            }

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("初期化", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("お気に入り・タグ・手動登録・名寄せをすべて初期状態に戻します。", EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.Space(4);
                Color prev = GUI.color;
                GUI.color = new Color(1f, 0.6f, 0.6f);
                if (GUILayout.Button("グローバル設定をリセット...", GUILayout.Width(180), GUILayout.Height(24)))
                {
                    if (EditorUtility.DisplayDialog(
                        "設定のリセット",
                        "ToolDock Manager のグローバル設定（お気に入り・タグ・手動登録・名寄せ）をすべて初期化しますか？",
                        "初期化する",
                        "キャンセル"))
                    {
                        var reset = ToolDockConfig.CreateDefault();
                        ToolDockConfigStore.Save(reset);
                        onConfigReplaced?.Invoke(reset);
                    }
                }
                GUI.color = prev;
            }
        }

        private void ShowAuthorDropdown(Action<string> onPick)
        {
            var menu = new GenericMenu();
            foreach (var author in _detectedAuthors)
            {
                var captured = author;
                menu.AddItem(new GUIContent(captured), false, () =>
                {
                    onPick(captured);
                    Repaint();
                });
            }
            if (menu.GetItemCount() == 0)
            {
                menu.AddDisabledItem(new GUIContent("検出された開発者がありません"));
            }
            menu.ShowAsContext();
        }

        private void RenameTagEverywhere(string oldName, string newName)
        {
            foreach (var ov in _config.ToolOverrides)
            {
                if (ov.Tags == null) continue;
                for (int i = 0; i < ov.Tags.Count; i++)
                {
                    if (string.Equals(ov.Tags[i], oldName, StringComparison.OrdinalIgnoreCase))
                        ov.Tags[i] = newName;
                }
            }
            foreach (var m in _config.ManualTools)
            {
                if (m.Tags == null) continue;
                for (int i = 0; i < m.Tags.Count; i++)
                {
                    if (string.Equals(m.Tags[i], oldName, StringComparison.OrdinalIgnoreCase))
                        m.Tags[i] = newName;
                }
            }
        }

        private void RemoveTagEverywhere(string tagName)
        {
            foreach (var ov in _config.ToolOverrides)
            {
                ov.Tags?.RemoveAll(t => string.Equals(t, tagName, StringComparison.OrdinalIgnoreCase));
            }
            foreach (var m in _config.ManualTools)
            {
                m.Tags?.RemoveAll(t => string.Equals(t, tagName, StringComparison.OrdinalIgnoreCase));
            }
        }
    }

    /// <summary>
    /// Also exposes ToolDock Manager settings inside Unity's Edit > Preferences > ToolDock Manager.
    /// </summary>
    public static class ToolDockPreferencesProvider
    {
        [SettingsProvider]
        public static SettingsProvider CreateProvider()
        {
            return new SettingsProvider("Preferences/ToolDock Manager", SettingsScope.User)
            {
                label = "ToolDock Manager",
                keywords = new HashSet<string>(new[] { "ToolDock", "Launcher", "Manager", "ツール", "ランチャー" }),
                guiHandler = _ =>
                {
                    var config = ToolDockConfigStore.Load();
                    EditorGUILayout.Space(6);
                    ToolDockSettingsWindow.DrawGeneralSettings(config, () =>
                    {
                        ToolDockConfigStore.Save(config);
                        ToolDockWindow.RefreshOpenWindows();
                    });
                    EditorGUILayout.Space(10);
                    ToolDockSettingsWindow.DrawDataManagementSettings(config, _ =>
                    {
                        ToolDockWindow.RefreshOpenWindows();
                    });
                    EditorGUILayout.Space(10);
                    if (GUILayout.Button("タグ管理・開発者名寄せウィンドウを開く...", GUILayout.Width(260), GUILayout.Height(26)))
                    {
                        ToolDockSettingsWindow.Open(config, null, 1, ToolDockWindow.RefreshOpenWindows);
                    }
                }
            };
        }
    }
}
