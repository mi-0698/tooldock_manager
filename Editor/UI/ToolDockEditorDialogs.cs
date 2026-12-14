using System;
using System.Collections.Generic;
using System.Linq;
using ToolDock.Core;
using ToolDock.Data;
using UnityEditor;
using UnityEngine;

namespace ToolDock.UI
{
    /// <summary>
    /// Dialog for editing a tool's display name, developer, tags, main action, settings action, and visibility.
    /// </summary>
    public class ToolEditDialog : EditorWindow
    {
        private DiscoveredTool _tool;
        private ToolDockConfig _config;
        private ScanResult _scan;
        private Action _onChanged;

        private string _displayName;
        private string _author;
        private string _notes;
        private bool _isFavorite;
        private bool _isHidden;
        private List<string> _selectedTags = new List<string>();
        private string _newTagName = string.Empty;

        private ToolActionKind _mainKind;
        private string _mainTarget;
        private string _mainLabel;

        private ToolActionKind _settingsKind;
        private string _settingsTarget;
        private string _settingsLabel;

        private Vector2 _scroll;

        public static void Open(DiscoveredTool tool, ToolDockConfig config, ScanResult scan, Action onChanged)
        {
            var win = CreateInstance<ToolEditDialog>();
            win.titleContent = new GUIContent("ツール編集");
            win.minSize = new Vector2(460f, 500f);
            win.maxSize = new Vector2(680f, 820f);
            win._tool = tool;
            win._config = config;
            win._scan = scan;
            win._onChanged = onChanged;
            win.LoadInitialValues();
            win.ShowUtility();
        }

        private void LoadInitialValues()
        {
            var ov = _config.GetOverride(_tool.Id);
            var manual = _tool.IsManual ? _config.GetManualTool(_tool.Id) : null;

            _displayName = manual != null
                ? manual.DisplayName
                : (!string.IsNullOrEmpty(ov?.CustomDisplayName) ? ov.CustomDisplayName : _tool.DefaultDisplayName);

            _author = manual != null
                ? manual.Author
                : (!string.IsNullOrEmpty(ov?.CustomAuthor) ? ov.CustomAuthor : _tool.DefaultAuthor);

            _notes = manual != null
                ? (manual.Notes ?? string.Empty)
                : (ov?.Notes ?? string.Empty);

            _isFavorite = ov?.IsFavorite ?? false;
            _isHidden = ov?.IsHidden ?? false;

            _selectedTags = new List<string>();
            if (ov?.Tags != null && ov.Tags.Count > 0)
            {
                _selectedTags.AddRange(ov.Tags);
            }
            else if (manual?.Tags != null && manual.Tags.Count > 0)
            {
                _selectedTags.AddRange(manual.Tags);
            }

            if (manual != null)
            {
                _mainKind = manual.MainActionKind;
                _mainTarget = manual.MainActionTarget ?? string.Empty;
                _mainLabel = manual.MainActionLabel ?? string.Empty;
                _settingsKind = manual.SettingsActionKind;
                _settingsTarget = manual.SettingsActionTarget ?? string.Empty;
                _settingsLabel = manual.SettingsActionLabel ?? string.Empty;
            }
            else
            {
                if (ov != null && ov.HasCustomMainAction)
                {
                    _mainKind = ov.CustomMainActionKind;
                    _mainTarget = ov.CustomMainActionTarget;
                    _mainLabel = ov.CustomMainActionLabel;
                }
                else if (_tool.DefaultMainAction != null)
                {
                    _mainKind = _tool.DefaultMainAction.Kind;
                    _mainTarget = _tool.DefaultMainAction.Target;
                    _mainLabel = _tool.DefaultMainAction.Label;
                }

                if (ov != null && ov.HasCustomSettingsAction)
                {
                    _settingsKind = ov.CustomSettingsActionKind;
                    _settingsTarget = ov.CustomSettingsActionTarget;
                    _settingsLabel = ov.CustomSettingsActionLabel;
                }
                else if (_tool.SettingsActions.Count > 0)
                {
                    _settingsKind = _tool.SettingsActions[0].Kind;
                    _settingsTarget = _tool.SettingsActions[0].Target;
                    _settingsLabel = _tool.SettingsActions[0].Label;
                }
            }
        }

        private void OnGUI()
        {
            if (_tool == null || _config == null)
            {
                Close();
                return;
            }

            ToolDockStyles.EnsureInitialized();

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.Space(6);

            EditorGUILayout.LabelField("基本情報", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                _displayName = EditorGUILayout.TextField("表示名", _displayName);
                _author = EditorGUILayout.TextField("開発者 / グループ", _author);
                _notes = EditorGUILayout.TextField("メモ", _notes);

                using (new EditorGUILayout.HorizontalScope())
                {
                    _isFavorite = EditorGUILayout.ToggleLeft("★ お気に入り", _isFavorite, GUILayout.Width(130));
                    _isHidden = EditorGUILayout.ToggleLeft("一覧から非表示", _isHidden, GUILayout.Width(130));
                }

                if (!string.IsNullOrEmpty(_tool.PackageName))
                {
                    EditorGUILayout.LabelField($"Package ID: {_tool.PackageName} (v{_tool.Version})", ToolDockStyles.SubtleLabel);
                }
                else
                {
                    EditorGUILayout.LabelField($"Tool ID: {_tool.Id}", ToolDockStyles.SubtleLabel);
                }
            }

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("タグ（複数選択可）", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawTagCheckboxes();
                EditorGUILayout.Space(4);
                using (new EditorGUILayout.HorizontalScope())
                {
                    _newTagName = EditorGUILayout.TextField("新規タグ追加", _newTagName);
                    if (GUILayout.Button("追加", GUILayout.Width(54)) && !string.IsNullOrWhiteSpace(_newTagName))
                    {
                        string trimmed = _newTagName.Trim();
                        if (_config.GetTag(trimmed) == null)
                        {
                            _config.Tags.Add(new TagDefinition(trimmed, "#4A9EFF"));
                        }
                        if (!_selectedTags.Any(t => string.Equals(t, trimmed, StringComparison.OrdinalIgnoreCase)))
                        {
                            _selectedTags.Add(trimmed);
                        }
                        _newTagName = string.Empty;
                        GUI.FocusControl(null);
                    }
                }
            }

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("メイン起動ボタン [開く] の動作", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                _mainKind = (ToolActionKind)EditorGUILayout.EnumPopup("種別", _mainKind);
                _mainTarget = EditorGUILayout.TextField("パス / 型名", _mainTarget);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("このツールのメニューから選択..."))
                    {
                        ShowActionPickerMenu(_tool.MenuActions, _tool.SettingsActions, action =>
                        {
                            _mainKind = action.Kind;
                            _mainTarget = action.Target;
                            _mainLabel = action.Label;
                        });
                    }
                    if (GUILayout.Button("全メニュー/ウィンドウから選択..."))
                    {
                        ActionCatalogPickerDialog.Open(_scan, false, (kind, target, label) =>
                        {
                            _mainKind = kind;
                            _mainTarget = target;
                            _mainLabel = label;
                            Repaint();
                        });
                    }
                }
            }

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("設定ボタン（歯車）の動作（Preferences / 設定ウィンドウ）", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                _settingsKind = (ToolActionKind)EditorGUILayout.EnumPopup("種別", _settingsKind);
                _settingsTarget = EditorGUILayout.TextField("設定パス / メニュー", _settingsTarget);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Preferences / Project Settings から選択..."))
                    {
                        ActionCatalogPickerDialog.Open(_scan, true, (kind, target, label) =>
                        {
                            _settingsKind = kind;
                            _settingsTarget = target;
                            _settingsLabel = label;
                            Repaint();
                        });
                    }
                    if (GUILayout.Button("クリア", GUILayout.Width(64)))
                    {
                        _settingsKind = ToolActionKind.None;
                        _settingsTarget = string.Empty;
                        _settingsLabel = string.Empty;
                    }
                }
            }

            EditorGUILayout.EndScrollView();

            EditorGUILayout.Space(6);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (_tool.IsManual)
                {
                    GUI.color = new Color(1f, 0.55f, 0.55f);
                    if (GUILayout.Button("この手動ツールを削除", GUILayout.Width(150)))
                    {
                        if (EditorUtility.DisplayDialog("手動ツール削除", $"「{_displayName}」を削除しますか？", "削除", "キャンセル"))
                        {
                            _config.ManualTools.RemoveAll(m => string.Equals(m.Id, _tool.Id, StringComparison.Ordinal));
                            _config.ToolOverrides.RemoveAll(o => string.Equals(o.ToolId, _tool.Id, StringComparison.Ordinal));
                            ToolDockConfigStore.Save(_config);
                            _onChanged?.Invoke();
                            Close();
                            return;
                        }
                    }
                    GUI.color = Color.white;
                }
                else
                {
                    if (GUILayout.Button("カスタマイズをリセット", GUILayout.Width(150)))
                    {
                        _config.ToolOverrides.RemoveAll(o => string.Equals(o.ToolId, _tool.Id, StringComparison.Ordinal));
                        ToolDockConfigStore.Save(_config);
                        _onChanged?.Invoke();
                        Close();
                        return;
                    }
                }

                GUILayout.FlexibleSpace();
                if (GUILayout.Button("キャンセル", GUILayout.Width(84)))
                {
                    Close();
                    return;
                }
                if (GUILayout.Button("保存", GUILayout.Width(84)))
                {
                    ApplyAndSave();
                    Close();
                    return;
                }
            }
            EditorGUILayout.Space(6);
        }

        private void DrawTagCheckboxes()
        {
            if (_config.Tags.Count == 0)
            {
                EditorGUILayout.LabelField("タグがまだありません。", ToolDockStyles.SubtleLabel);
                return;
            }

            int cols = 3;
            for (int i = 0; i < _config.Tags.Count; i += cols)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    for (int c = 0; c < cols && i + c < _config.Tags.Count; c++)
                    {
                        var tag = _config.Tags[i + c];
                        bool has = _selectedTags.Any(t => string.Equals(t, tag.Name, StringComparison.OrdinalIgnoreCase));
                        bool next = EditorGUILayout.ToggleLeft(tag.Name, has, GUILayout.MinWidth(110));
                        if (next != has)
                        {
                            if (next) _selectedTags.Add(tag.Name);
                            else _selectedTags.RemoveAll(t => string.Equals(t, tag.Name, StringComparison.OrdinalIgnoreCase));
                        }
                    }
                }
            }
        }

        private void ShowActionPickerMenu(List<ToolAction> menus, List<ToolAction> settings, Action<ToolAction> onPick)
        {
            var menu = new GenericMenu();
            if (menus != null)
            {
                foreach (var a in menus)
                {
                    var captured = a;
                    string prefix = a.IsContextMenu ? "[Context] " : "";
                    menu.AddItem(new GUIContent(prefix + a.Target.Replace("/", " > ")), false, () =>
                    {
                        onPick(captured);
                        Repaint();
                    });
                }
            }
            if (settings != null && settings.Count > 0)
            {
                menu.AddSeparator(string.Empty);
                foreach (var s in settings)
                {
                    var captured = s;
                    menu.AddItem(new GUIContent("[設定] " + s.Label), false, () =>
                    {
                        onPick(captured);
                        Repaint();
                    });
                }
            }
            if (menu.GetItemCount() == 0)
            {
                menu.AddDisabledItem(new GUIContent("候補がありません"));
            }
            menu.ShowAsContext();
        }

        private void ApplyAndSave()
        {
            var ov = _config.GetOrCreateOverride(_tool.Id, _tool.DefaultDisplayName, _tool.DefaultAuthor);
            ov.IsFavorite = _isFavorite;
            ov.IsHidden = _isHidden;
            ov.Tags = new List<string>(_selectedTags);
            ov.Notes = _notes?.Trim() ?? string.Empty;

            if (_tool.IsManual)
            {
                var manual = _config.GetManualTool(_tool.Id);
                if (manual != null)
                {
                    manual.DisplayName = string.IsNullOrWhiteSpace(_displayName) ? manual.DisplayName : _displayName.Trim();
                    manual.Author = string.IsNullOrWhiteSpace(_author) ? "手動登録" : _author.Trim();
                    manual.Notes = ov.Notes;
                    manual.Tags = new List<string>(_selectedTags);
                    manual.MainActionKind = _mainKind;
                    manual.MainActionTarget = _mainTarget?.Trim() ?? string.Empty;
                    manual.MainActionLabel = _mainLabel ?? string.Empty;
                    manual.SettingsActionKind = _settingsKind;
                    manual.SettingsActionTarget = _settingsTarget?.Trim() ?? string.Empty;
                    manual.SettingsActionLabel = _settingsLabel ?? string.Empty;
                }
            }
            else
            {
                string trimmedName = _displayName?.Trim() ?? string.Empty;
                ov.CustomDisplayName = string.Equals(trimmedName, _tool.DefaultDisplayName, StringComparison.Ordinal) ? string.Empty : trimmedName;

                string trimmedAuthor = _author?.Trim() ?? string.Empty;
                ov.CustomAuthor = string.Equals(trimmedAuthor, _tool.DefaultAuthor, StringComparison.Ordinal) ? string.Empty : trimmedAuthor;

                bool matchesDefaultMain = _tool.DefaultMainAction != null &&
                                          _tool.DefaultMainAction.Kind == _mainKind &&
                                          string.Equals(_tool.DefaultMainAction.Target, _mainTarget?.Trim(), StringComparison.OrdinalIgnoreCase);

                if (matchesDefaultMain)
                {
                    ov.CustomMainActionKind = ToolActionKind.None;
                    ov.CustomMainActionTarget = string.Empty;
                    ov.CustomMainActionLabel = string.Empty;
                }
                else
                {
                    ov.CustomMainActionKind = _mainKind;
                    ov.CustomMainActionTarget = _mainTarget?.Trim() ?? string.Empty;
                    ov.CustomMainActionLabel = _mainLabel ?? string.Empty;
                }

                bool matchesDefaultSettings = _tool.SettingsActions.Count > 0 &&
                                              _tool.SettingsActions[0].Kind == _settingsKind &&
                                              string.Equals(_tool.SettingsActions[0].Target, _settingsTarget?.Trim(), StringComparison.OrdinalIgnoreCase);

                if (matchesDefaultSettings)
                {
                    ov.CustomSettingsActionKind = ToolActionKind.None;
                    ov.CustomSettingsActionTarget = string.Empty;
                    ov.CustomSettingsActionLabel = string.Empty;
                }
                else
                {
                    ov.CustomSettingsActionKind = _settingsKind;
                    ov.CustomSettingsActionTarget = _settingsTarget?.Trim() ?? string.Empty;
                    ov.CustomSettingsActionLabel = _settingsLabel ?? string.Empty;
                }
            }

            ToolDockConfigStore.Save(_config);
            _onChanged?.Invoke();
        }
    }

    /// <summary>
    /// Dialog to manually add a tool from detected Menus, SettingsProviders, EditorWindows, or custom path/URL.
    /// </summary>
    public class ManualToolAddDialog : EditorWindow
    {
        private ToolDockConfig _config;
        private ScanResult _scan;
        private Action _onAdded;

        private string _displayName = string.Empty;
        private string _author = string.Empty;
        private string _notes = string.Empty;
        private ToolActionKind _mainKind = ToolActionKind.MenuItem;
        private string _mainTarget = string.Empty;
        private ToolActionKind _settingsKind = ToolActionKind.None;
        private string _settingsTarget = string.Empty;
        private List<string> _selectedTags = new List<string>();
        private bool _favoriteOnAdd = true;

        public static void Open(ToolDockConfig config, ScanResult scan, Action onAdded)
        {
            var win = CreateInstance<ManualToolAddDialog>();
            win.titleContent = new GUIContent("ツールを手動追加");
            win.minSize = new Vector2(460f, 440f);
            win._config = config;
            win._scan = scan;
            win._onAdded = onAdded;
            win.ShowUtility();
        }

        private void OnGUI()
        {
            if (_config == null || _scan == null)
            {
                Close();
                return;
            }

            ToolDockStyles.EnsureInitialized();
            EditorGUILayout.Space(6);

            EditorGUILayout.HelpBox("自動検出に載らないメニュー・設定画面・EditorWindow・URL・アセットを自由に登録できます。", MessageType.Info);
            EditorGUILayout.Space(4);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("メニュー / ウィンドウから選択...", GUILayout.Height(26)))
                {
                    ActionCatalogPickerDialog.Open(_scan, false, (kind, target, label) =>
                    {
                        _mainKind = kind;
                        _mainTarget = target;
                        if (string.IsNullOrWhiteSpace(_displayName)) _displayName = label;
                        Repaint();
                    });
                }
                if (GUILayout.Button("Preferences / 設定から選択...", GUILayout.Height(26)))
                {
                    ActionCatalogPickerDialog.Open(_scan, true, (kind, target, label) =>
                    {
                        _mainKind = kind;
                        _mainTarget = target;
                        if (string.IsNullOrWhiteSpace(_displayName)) _displayName = label;
                        Repaint();
                    });
                }
            }

            EditorGUILayout.Space(6);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                _displayName = EditorGUILayout.TextField("ツール表示名*", _displayName);
                _author = EditorGUILayout.TextField("開発者 / グループ", _author);
                _notes = EditorGUILayout.TextField("メモ", _notes);
                _favoriteOnAdd = EditorGUILayout.ToggleLeft("追加時にお気に入り登録する", _favoriteOnAdd);
            }

            EditorGUILayout.Space(6);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("メイン起動先*", EditorStyles.boldLabel);
                _mainKind = (ToolActionKind)EditorGUILayout.EnumPopup("種別", _mainKind);
                _mainTarget = EditorGUILayout.TextField("ターゲット", _mainTarget);

                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField("設定ボタン（歯車・任意）", EditorStyles.boldLabel);
                _settingsKind = (ToolActionKind)EditorGUILayout.EnumPopup("設定種別", _settingsKind);
                using (new EditorGUILayout.HorizontalScope())
                {
                    _settingsTarget = EditorGUILayout.TextField("設定ターゲット", _settingsTarget);
                    if (GUILayout.Button("選択", GUILayout.Width(50)))
                    {
                        ActionCatalogPickerDialog.Open(_scan, true, (kind, target, label) =>
                        {
                            _settingsKind = kind;
                            _settingsTarget = target;
                            Repaint();
                        });
                    }
                }
            }

            EditorGUILayout.Space(6);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("タグ", EditorStyles.boldLabel);
                int cols = 3;
                for (int i = 0; i < _config.Tags.Count; i += cols)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        for (int c = 0; c < cols && i + c < _config.Tags.Count; c++)
                        {
                            var tag = _config.Tags[i + c];
                            bool has = _selectedTags.Any(t => string.Equals(t, tag.Name, StringComparison.OrdinalIgnoreCase));
                            bool next = EditorGUILayout.ToggleLeft(tag.Name, has, GUILayout.MinWidth(110));
                            if (next != has)
                            {
                                if (next) _selectedTags.Add(tag.Name);
                                else _selectedTags.RemoveAll(t => string.Equals(t, tag.Name, StringComparison.OrdinalIgnoreCase));
                            }
                        }
                    }
                }
            }

            GUILayout.FlexibleSpace();
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("キャンセル", GUILayout.Width(84)))
                {
                    Close();
                    return;
                }
                using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(_displayName) || string.IsNullOrWhiteSpace(_mainTarget)))
                {
                    if (GUILayout.Button("追加する", GUILayout.Width(92)))
                    {
                        var entry = new ManualToolEntry
                        {
                            Id = "manual:" + Guid.NewGuid().ToString("N"),
                            DisplayName = _displayName.Trim(),
                            Author = string.IsNullOrWhiteSpace(_author) ? "手動登録" : _author.Trim(),
                            Notes = _notes?.Trim() ?? string.Empty,
                            Tags = new List<string>(_selectedTags),
                            MainActionKind = _mainKind,
                            MainActionTarget = _mainTarget.Trim(),
                            MainActionLabel = ToolDockScanner.GetLeafName(_mainTarget.Trim()),
                            SettingsActionKind = _settingsKind,
                            SettingsActionTarget = _settingsTarget?.Trim() ?? string.Empty,
                            SettingsActionLabel = ToolDockScanner.GetLeafName(_settingsTarget?.Trim() ?? string.Empty)
                        };
                        _config.ManualTools.Add(entry);

                        var ov = _config.GetOrCreateOverride(entry.Id, entry.DisplayName, entry.Author);
                        ov.IsFavorite = _favoriteOnAdd;
                        ov.Tags = new List<string>(_selectedTags);
                        ov.Notes = entry.Notes;

                        ToolDockConfigStore.Save(_config);
                        _onAdded?.Invoke();
                        Close();
                        return;
                    }
                }
            }
            EditorGUILayout.Space(6);
        }
    }

    /// <summary>
    /// Searchable picker for MenuItems, SettingsProviders, and EditorWindow types.
    /// </summary>
    public class ActionCatalogPickerDialog : EditorWindow
    {
        private ScanResult _scan;
        private Action<ToolActionKind, string, string> _onPick;
        private int _tab; // 0: Menu, 1: Settings, 2: EditorWindow
        private string _search = string.Empty;
        private bool _includeContext = true;
        private Vector2 _scroll;

        public static void Open(ScanResult scan, bool defaultToSettingsTab, Action<ToolActionKind, string, string> onPick)
        {
            var win = CreateInstance<ActionCatalogPickerDialog>();
            win.titleContent = new GUIContent("起動ターゲットを選択");
            win.minSize = new Vector2(520f, 440f);
            win._scan = scan;
            win._tab = defaultToSettingsTab ? 1 : 0;
            win._onPick = onPick;
            win.ShowUtility();
        }

        private void OnGUI()
        {
            if (_scan == null)
            {
                Close();
                return;
            }

            ToolDockStyles.EnsureInitialized();

            _tab = GUILayout.Toolbar(_tab, new[]
            {
                $"MenuItem ({_scan.MenuCatalog.Count})",
                $"Preferences / Settings ({_scan.SettingsCatalog.Count})",
                $"EditorWindow ({_scan.WindowCatalog.Count})"
            });

            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                _search = EditorGUILayout.TextField(_search, EditorStyles.toolbarSearchField);
                if (GUILayout.Button("×", EditorStyles.toolbarButton, GUILayout.Width(22)))
                {
                    _search = string.Empty;
                    GUI.FocusControl(null);
                }
                if (_tab == 0)
                {
                    _includeContext = GUILayout.Toggle(_includeContext, "Context/Assets含む", EditorStyles.toolbarButton, GUILayout.Width(130));
                }
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            string q = _search?.Trim() ?? string.Empty;

            if (_tab == 0)
            {
                for (int i = 0; i < _scan.MenuCatalog.Count; i++)
                {
                    var item = _scan.MenuCatalog[i];
                    if (!_includeContext && item.IsContextMenu) continue;
                    if (!Matches(q, item.MenuPath, item.SourceName, item.Author)) continue;

                    using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                    {
                        using (new EditorGUILayout.VerticalScope())
                        {
                            EditorGUILayout.LabelField(item.MenuPath, EditorStyles.boldLabel);
                            EditorGUILayout.LabelField($"{item.SourceName}  |  {item.Author}", ToolDockStyles.SubtleLabel);
                        }
                        if (GUILayout.Button("選択", GUILayout.Width(58), GUILayout.Height(30)))
                        {
                            _onPick?.Invoke(ToolActionKind.MenuItem, item.MenuPath, item.DisplayLabel);
                            Close();
                            return;
                        }
                    }
                }
            }
            else if (_tab == 1)
            {
                for (int i = 0; i < _scan.SettingsCatalog.Count; i++)
                {
                    var item = _scan.SettingsCatalog[i];
                    if (!Matches(q, item.Path, item.Label, item.SourceName, item.Author)) continue;

                    using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                    {
                        using (new EditorGUILayout.VerticalScope())
                        {
                            string scopeName = item.Scope == SettingsScope.User ? "Preferences" : "Project Settings";
                            EditorGUILayout.LabelField($"[{scopeName}] {item.Path}", EditorStyles.boldLabel);
                            EditorGUILayout.LabelField($"{item.SourceName}  |  {item.Author}", ToolDockStyles.SubtleLabel);
                        }
                        if (GUILayout.Button("選択", GUILayout.Width(58), GUILayout.Height(30)))
                        {
                            var kind = item.Scope == SettingsScope.User
                                ? ToolActionKind.UserPreferences
                                : ToolActionKind.ProjectSettings;
                            _onPick?.Invoke(kind, item.Path, item.Label);
                            Close();
                            return;
                        }
                    }
                }
            }
            else
            {
                for (int i = 0; i < _scan.WindowCatalog.Count; i++)
                {
                    var item = _scan.WindowCatalog[i];
                    if (!Matches(q, item.FullTypeName, item.DisplayName, item.SourceName, item.Author)) continue;

                    using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                    {
                        using (new EditorGUILayout.VerticalScope())
                        {
                            EditorGUILayout.LabelField(item.DisplayName, EditorStyles.boldLabel);
                            EditorGUILayout.LabelField($"{item.FullTypeName}  ({item.SourceName})", ToolDockStyles.SubtleLabel);
                        }
                        if (GUILayout.Button("選択", GUILayout.Width(58), GUILayout.Height(30)))
                        {
                            _onPick?.Invoke(ToolActionKind.EditorWindowType, item.FullTypeName, item.DisplayName);
                            Close();
                            return;
                        }
                    }
                }
            }

            EditorGUILayout.EndScrollView();
        }

        private static bool Matches(string query, params string[] fields)
        {
            if (string.IsNullOrEmpty(query)) return true;
            for (int i = 0; i < fields.Length; i++)
            {
                if (!string.IsNullOrEmpty(fields[i]) &&
                    fields[i].IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }
    }

    /// <summary>
    /// Dialog for managing Tags and Author Aliases (merging same-developer names globally).
    /// </summary>
    public class TagAndAuthorManagerDialog : EditorWindow
    {
        private ToolDockConfig _config;
        private List<string> _detectedAuthors;
        private Action _onChanged;
        private int _tab;
        private Vector2 _scroll;

        private string _newTagName = string.Empty;
        private Color _newTagColor = new Color(0.29f, 0.62f, 1f, 1f);

        private string _newAliasFrom = string.Empty;
        private string _newAliasTo = string.Empty;

        public static void Open(
            ToolDockConfig config,
            List<string> detectedAuthors,
            int initialTab,
            Action onChanged,
            string prefillAliasFrom = null)
        {
            var win = CreateInstance<TagAndAuthorManagerDialog>();
            win.titleContent = new GUIContent("タグ・開発者グループ管理");
            win.minSize = new Vector2(460f, 420f);
            win._config = config;
            win._detectedAuthors = detectedAuthors ?? new List<string>();
            win._tab = initialTab;
            win._onChanged = onChanged;
            if (!string.IsNullOrEmpty(prefillAliasFrom))
            {
                win._newAliasFrom = prefillAliasFrom;
            }
            win.ShowUtility();
        }

        private void OnGUI()
        {
            if (_config == null)
            {
                Close();
                return;
            }

            ToolDockStyles.EnsureInitialized();
            _tab = GUILayout.Toolbar(_tab, new[] { "タグ管理", "開発者の名寄せ（統合）" });
            EditorGUILayout.Space(6);

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            if (_tab == 0)
            {
                DrawTagsTab();
            }
            else
            {
                DrawAuthorAliasesTab();
            }
            EditorGUILayout.EndScrollView();
        }

        private void DrawTagsTab()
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
                            ToolDockConfigStore.Save(_config);
                            _onChanged?.Invoke();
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
                        ToolDockConfigStore.Save(_config);
                        _onChanged?.Invoke();
                    }

                    string oldName = tag.Name;
                    string nextName = EditorGUILayout.DelayedTextField(tag.Name);
                    if (!string.IsNullOrWhiteSpace(nextName) && !string.Equals(oldName, nextName.Trim(), StringComparison.Ordinal))
                    {
                        string trimmed = nextName.Trim();
                        tag.Name = trimmed;
                        RenameTagEverywhere(oldName, trimmed);
                        ToolDockConfigStore.Save(_config);
                        _onChanged?.Invoke();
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
                ToolDockConfigStore.Save(_config);
                _onChanged?.Invoke();
            }
        }

        private void DrawAuthorAliasesTab()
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
                            ToolDockConfigStore.Save(_config);
                            _onChanged?.Invoke();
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
                ToolDockConfigStore.Save(_config);
                _onChanged?.Invoke();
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
}
