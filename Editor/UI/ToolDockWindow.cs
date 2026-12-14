using System;
using System.Collections.Generic;
using System.Linq;
using ToolDock.Core;
using ToolDock.Data;
using UnityEditor;
using UnityEngine;

namespace ToolDock.UI
{
    public class ToolDockWindow : EditorWindow
    {
        private const float SidebarWidth = 196f;

        private enum ViewFilter
        {
            All = 0,
            Favorites = 1,
            Recent = 2
        }

        private ToolDockConfig _config;
        private ScanResult _scan;

        private ViewFilter _viewFilter = ViewFilter.All;
        private string _selectedTag = string.Empty;
        private string _selectedAuthor = string.Empty;
        private string _searchQuery = string.Empty;

        private Vector2 _sidebarScroll;
        private Vector2 _mainScroll;

        private readonly HashSet<string> _expandedToolIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _collapsedAuthors = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private string _statusMessage = string.Empty;
        private bool _statusIsError;
        private Action _pendingAction;

        [MenuItem("Tools/ToolDock Manager", false, 0)]
        public static void OpenWindow()
        {
            var window = GetWindow<ToolDockWindow>();
            window.titleContent = new GUIContent("ToolDock Manager");
            window.minSize = new Vector2(300f, 340f);
            window.Show();
        }

        public static void RefreshOpenWindows()
        {
            var windows = Resources.FindObjectsOfTypeAll<ToolDockWindow>();
            for (int i = 0; i < windows.Length; i++)
            {
                if (windows[i] != null)
                {
                    windows[i].ReloadAll();
                }
            }
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("ToolDock Manager");
            ReloadAll();
        }

        private void OnFocus()
        {
            // Pick up changes saved from another Unity Editor instance automatically
            var reloaded = ToolDockConfigStore.Load(false);
            if (_config == null || !ReferenceEquals(_config, reloaded))
            {
                _config = reloaded;
                RescanTools();
            }
        }

        private void ReloadAll()
        {
            _config = ToolDockConfigStore.Load(true);
            RescanTools();
        }

        private void RescanTools()
        {
            if (_config == null) _config = ToolDockConfigStore.Load();
            _scan = ToolDockScanner.Scan(_config);
            Repaint();
        }

        private void OnGUI()
        {
            ToolDockStyles.EnsureInitialized();

            if (_config == null || _scan == null)
            {
                ReloadAll();
            }

            _pendingAction = null;
            float breakpoint = _config.TwoPaneBreakpointWidth > 0f ? _config.TwoPaneBreakpointWidth : 600f;
            bool isWide = position.width >= breakpoint;

            DrawTopToolbar(isWide);

            if (!isWide)
            {
                DrawCompactFilterBar();
            }

            using (new EditorGUILayout.HorizontalScope(GUILayout.ExpandHeight(true)))
            {
                if (isWide)
                {
                    DrawSidebar();
                }

                DrawMainList(isWide);
            }

            DrawStatusBar();

            if (_pendingAction != null)
            {
                var action = _pendingAction;
                _pendingAction = null;
                action();
                Repaint();
            }
        }

        private void DrawTopToolbar(bool isWide)
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                // Search field
                _searchQuery = EditorGUILayout.TextField(
                    _searchQuery,
                    EditorStyles.toolbarSearchField,
                    GUILayout.ExpandWidth(true),
                    GUILayout.MinWidth(90f));

                if (!string.IsNullOrEmpty(_searchQuery))
                {
                    if (GUILayout.Button("×", EditorStyles.toolbarButton, GUILayout.Width(20f)))
                    {
                        _searchQuery = string.Empty;
                        GUI.FocusControl(null);
                    }
                }

                // Group by author toggle
                string groupLabel = isWide ? "開発者別" : "開発者";
                bool nextGroup = GUILayout.Toggle(
                    _config.GroupByAuthor,
                    new GUIContent(groupLabel, "同じ開発者のツールをグループ化して表示"),
                    EditorStyles.toolbarButton,
                    GUILayout.Width(isWide ? 66f : 52f));
                if (nextGroup != _config.GroupByAuthor)
                {
                    _config.GroupByAuthor = nextGroup;
                    ToolDockConfigStore.Save(_config);
                }

                // Manual add button
                if (GUILayout.Button(new GUIContent("+ 追加", "ツールを手動で追加"), EditorStyles.toolbarButton, GUILayout.Width(isWide ? 54f : 46f)))
                {
                    _pendingAction = () => ManualToolAddDialog.Open(_config, _scan, RescanTools);
                }

                // Rescan button
                if (GUILayout.Button(ToolDockStyles.RefreshIcon("プロジェクト内のツールを再スキャン"), EditorStyles.toolbarButton, GUILayout.Width(28f)))
                {
                    _pendingAction = () =>
                    {
                        RescanTools();
                        SetStatus("再スキャン完了", false);
                    };
                }

                // ToolDock Manager settings button
                if (GUILayout.Button(ToolDockStyles.GearIcon("ToolDock Manager の設定を開く"), EditorStyles.toolbarButton, GUILayout.Width(28f)))
                {
                    _pendingAction = () => ToolDockSettingsWindow.Open(_config, GetAllAuthors(GetBaseVisibleTools()), 0, RescanTools);
                }

                // Quick options menu
                if (GUILayout.Button(ToolDockStyles.MenuIcon("クイックメニュー（並び順・表示切替・エクスポート等）"), EditorStyles.toolbarButton, GUILayout.Width(26f)))
                {
                    ShowManagerMenu();
                }
            }
        }

        private void DrawCompactFilterBar()
        {
            // Row 1: View mode + Author dropdown + Tag dropdown
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button("すべて", _viewFilter == ViewFilter.All ? ToolDockStyles.CompactFilterSelectedButton : ToolDockStyles.CompactFilterButton))
                {
                    _viewFilter = ViewFilter.All;
                }
                if (GUILayout.Button("★", _viewFilter == ViewFilter.Favorites ? ToolDockStyles.CompactFilterSelectedButton : ToolDockStyles.CompactFilterButton, GUILayout.Width(28f)))
                {
                    _viewFilter = ViewFilter.Favorites;
                }
                if (GUILayout.Button("履歴", _viewFilter == ViewFilter.Recent ? ToolDockStyles.CompactFilterSelectedButton : ToolDockStyles.CompactFilterButton, GUILayout.Width(38f)))
                {
                    _viewFilter = ViewFilter.Recent;
                }

                GUILayout.Space(4);

                string tagBtnLabel = string.IsNullOrEmpty(_selectedTag) ? "タグ ▼" : $"#{_selectedTag} ▼";
                if (GUILayout.Button(tagBtnLabel, !string.IsNullOrEmpty(_selectedTag) ? ToolDockStyles.CompactFilterSelectedButton : ToolDockStyles.CompactFilterButton, GUILayout.MinWidth(60f)))
                {
                    ShowCompactTagFilterMenu();
                }

                string authorBtnLabel = string.IsNullOrEmpty(_selectedAuthor) ? "開発者 ▼" : $"{_selectedAuthor} ▼";
                if (GUILayout.Button(authorBtnLabel, !string.IsNullOrEmpty(_selectedAuthor) ? ToolDockStyles.CompactFilterSelectedButton : ToolDockStyles.CompactFilterButton, GUILayout.MinWidth(66f)))
                {
                    ShowCompactAuthorFilterMenu();
                }

                if (!string.IsNullOrEmpty(_selectedTag) || !string.IsNullOrEmpty(_selectedAuthor))
                {
                    if (GUILayout.Button("×", EditorStyles.toolbarButton, GUILayout.Width(20f)))
                    {
                        _selectedTag = string.Empty;
                        _selectedAuthor = string.Empty;
                    }
                }
            }
        }

        private void DrawSidebar()
        {
            using (new EditorGUILayout.VerticalScope(ToolDockStyles.SidebarBox, GUILayout.Width(SidebarWidth), GUILayout.ExpandHeight(true)))
            {
                _sidebarScroll = EditorGUILayout.BeginScrollView(_sidebarScroll);

                var visibleUniverse = GetBaseVisibleTools();
                int allCount = visibleUniverse.Count;
                int favCount = visibleUniverse.Count(t => IsFavorite(t));
                int recentCount = visibleUniverse.Count(t => GetLastUsedTicks(t) > 0);

                // Views
                DrawSidebarNavButton($"すべて ({allCount})", _viewFilter == ViewFilter.All && string.IsNullOrEmpty(_selectedTag) && string.IsNullOrEmpty(_selectedAuthor), () =>
                {
                    _viewFilter = ViewFilter.All;
                    _selectedTag = string.Empty;
                    _selectedAuthor = string.Empty;
                });

                DrawSidebarNavButton($"★ お気に入り ({favCount})", _viewFilter == ViewFilter.Favorites, () =>
                {
                    _viewFilter = ViewFilter.Favorites;
                });

                DrawSidebarNavButton($"最近使った ({recentCount})", _viewFilter == ViewFilter.Recent, () =>
                {
                    _viewFilter = ViewFilter.Recent;
                });

                // Tags Section
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("タグ", ToolDockStyles.SidebarSectionHeader);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("管理", EditorStyles.miniLabel, GUILayout.Width(32f)))
                    {
                        _pendingAction = () => ToolDockSettingsWindow.Open(_config, GetAllAuthors(visibleUniverse), 1, RescanTools);
                    }
                }

                for (int i = 0; i < _config.Tags.Count; i++)
                {
                    var tag = _config.Tags[i];
                    int count = visibleUniverse.Count(t => HasTag(t, tag.Name));
                    bool selected = string.Equals(_selectedTag, tag.Name, StringComparison.OrdinalIgnoreCase);

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        Rect dotRect = GUILayoutUtility.GetRect(8f, 20f, GUILayout.Width(8f));
                        if (Event.current.type == EventType.Repaint)
                        {
                            EditorGUI.DrawRect(new Rect(dotRect.x + 1f, dotRect.y + 7f, 6f, 6f), tag.GetColor());
                        }

                        if (GUILayout.Button($"{tag.Name} ({count})", selected ? ToolDockStyles.SidebarItemSelectedButton : ToolDockStyles.SidebarItemButton))
                        {
                            _selectedTag = selected ? string.Empty : tag.Name;
                        }
                    }
                }

                // Developers Section
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("開発者", ToolDockStyles.SidebarSectionHeader);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("名寄せ", EditorStyles.miniLabel, GUILayout.Width(42f)))
                    {
                        _pendingAction = () => ToolDockSettingsWindow.Open(_config, GetAllAuthors(visibleUniverse), 2, RescanTools);
                    }
                }

                var authorCounts = visibleUniverse
                    .GroupBy(t => GetEffectiveAuthor(t), StringComparer.OrdinalIgnoreCase)
                    .Select(g => new { Author = g.Key, Count = g.Count() })
                    .OrderByDescending(x => x.Count)
                    .ThenBy(x => x.Author, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                for (int i = 0; i < authorCounts.Count; i++)
                {
                    var ac = authorCounts[i];
                    bool selected = string.Equals(_selectedAuthor, ac.Author, StringComparison.OrdinalIgnoreCase);
                    DrawSidebarNavButton($"{ac.Author} ({ac.Count})", selected, () =>
                    {
                        _selectedAuthor = selected ? string.Empty : ac.Author;
                    });
                }

                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawSidebarNavButton(string label, bool selected, Action onClick)
        {
            if (GUILayout.Button(label, selected ? ToolDockStyles.SidebarItemSelectedButton : ToolDockStyles.SidebarItemButton))
            {
                onClick();
            }
        }

        private void DrawMainList(bool isWide)
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true)))
            {
                // Active filter banner (if any filter is applied)
                if (!string.IsNullOrEmpty(_selectedTag) || !string.IsNullOrEmpty(_selectedAuthor) || _viewFilter != ViewFilter.All)
                {
                    using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                    {
                        string desc = _viewFilter == ViewFilter.Favorites ? "★ お気に入り"
                            : _viewFilter == ViewFilter.Recent ? "最近使った"
                            : "すべて";
                        if (!string.IsNullOrEmpty(_selectedTag)) desc += $"  /  #{_selectedTag}";
                        if (!string.IsNullOrEmpty(_selectedAuthor)) desc += $"  /  開発者: {_selectedAuthor}";

                        EditorGUILayout.LabelField(desc, EditorStyles.miniBoldLabel);
                        GUILayout.FlexibleSpace();
                        if (GUILayout.Button("フィルタ解除", EditorStyles.miniButton, GUILayout.Width(80f)))
                        {
                            _viewFilter = ViewFilter.All;
                            _selectedTag = string.Empty;
                            _selectedAuthor = string.Empty;
                        }
                    }
                }

                var filtered = GetFilteredAndSortedTools();

                _mainScroll = EditorGUILayout.BeginScrollView(_mainScroll);

                if (filtered.Count == 0)
                {
                    EditorGUILayout.LabelField(
                        "条件に一致するツールがありません。\n検索条件やフィルタを解除するか、「+ 追加」から手動登録できます。",
                        ToolDockStyles.EmptyStateLabel);
                }
                else if (_config.GroupByAuthor && string.IsNullOrEmpty(_selectedAuthor) && _viewFilter != ViewFilter.Recent)
                {
                    var groups = filtered
                        .GroupBy(t => GetEffectiveAuthor(t), StringComparer.OrdinalIgnoreCase)
                        .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase);

                    foreach (var group in groups)
                    {
                        DrawAuthorGroup(group.Key, group.ToList(), isWide);
                    }
                }
                else
                {
                    for (int i = 0; i < filtered.Count; i++)
                    {
                        DrawToolCard(filtered[i], isWide, showAuthorBadge: true);
                    }
                }

                EditorGUILayout.Space(8);
                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawAuthorGroup(string author, List<DiscoveredTool> tools, bool isWide)
        {
            bool collapsed = _collapsedAuthors.Contains(author);
            string arrow = collapsed ? "▶" : "▼";
            Rect headerRect = GUILayoutUtility.GetRect(
                new GUIContent($"{arrow}  {author} ({tools.Count})"),
                ToolDockStyles.GroupHeaderButton,
                GUILayout.ExpandWidth(true));

            if (Event.current.type == EventType.ContextClick && headerRect.Contains(Event.current.mousePosition))
            {
                var menu = new GenericMenu();
                menu.AddItem(new GUIContent($"「{author}」で絞り込む"), false, () => _selectedAuthor = author);
                menu.AddItem(new GUIContent($"「{author}」を別の開発者名に名寄せ..."), false, () =>
                {
                    _pendingAction = () => ToolDockSettingsWindow.Open(_config, GetAllAuthors(GetBaseVisibleTools()), 2, RescanTools, author);
                });
                menu.ShowAsContext();
                Event.current.Use();
            }
            else if (GUI.Button(headerRect, $"{arrow}  {author} ({tools.Count})", ToolDockStyles.GroupHeaderButton))
            {
                if (collapsed) _collapsedAuthors.Remove(author);
                else _collapsedAuthors.Add(author);
            }

            if (!collapsed)
            {
                for (int i = 0; i < tools.Count; i++)
                {
                    DrawToolCard(tools[i], isWide, showAuthorBadge: false);
                }
            }
        }

        private void DrawToolCard(DiscoveredTool tool, bool isWide, bool showAuthorBadge)
        {
            var ov = _config.GetOverride(tool.Id);
            bool isFav = ov != null && ov.IsFavorite;
            bool isHidden = ov != null && ov.IsHidden;
            string displayName = GetEffectiveDisplayName(tool);
            string author = GetEffectiveAuthor(tool);
            string notes = GetEffectiveNotes(tool);
            var tags = GetEffectiveTags(tool);

            var mainAction = GetEffectiveMainAction(tool);
            var settingsActions = GetEffectiveSettingsActions(tool);
            var subActions = GetVisibleSubActions(tool);
            bool hasSubmenus = subActions.Count > 1;
            bool isExpanded = _expandedToolIds.Contains(tool.Id);

            using (new EditorGUILayout.VerticalScope(tool.IsInstalled ? ToolDockStyles.CardBox : ToolDockStyles.CardUninstalledBox))
            {
                // Row 1: Favorite + Title + Badges + Action Buttons
                using (new EditorGUILayout.HorizontalScope())
                {
                    // Star toggle (crisp yellow star with black outline when favorited)
                    if (GUILayout.Button(ToolDockStyles.StarIcon(isFav, isFav ? "お気に入りを解除" : "お気に入りに登録"), ToolDockStyles.StarButton))
                    {
                        _pendingAction = () => ToggleFavorite(tool);
                    }

                    // Title
                    var titleContent = new GUIContent(displayName, BuildToolTooltip(tool, author, mainAction, notes));
                    GUILayout.Label(
                        titleContent,
                        tool.IsInstalled ? ToolDockStyles.ToolTitleLabel : ToolDockStyles.ToolTitleDimLabel,
                        GUILayout.MinWidth(60f));

                    if (isWide && _config.ShowVersionBadge && !string.IsNullOrEmpty(tool.Version))
                    {
                        GUILayout.Label($"v{tool.Version}", ToolDockStyles.VersionBadge, GUILayout.ExpandWidth(false));
                    }

                    if (!tool.IsInstalled)
                    {
                        GUILayout.Label("未導入", ToolDockStyles.StatusBadge, GUILayout.ExpandWidth(false));
                    }
                    else if (isHidden)
                    {
                        GUILayout.Label("非表示", ToolDockStyles.StatusBadge, GUILayout.ExpandWidth(false));
                    }

                    GUILayout.FlexibleSpace();

                    // [開く] Primary launch button
                    using (new EditorGUI.DisabledScope(!tool.IsInstalled || mainAction == null || !mainAction.IsValid))
                    {
                        string launchTip = mainAction != null && mainAction.IsValid
                            ? $"開く ({mainAction.GetTooltip()})"
                            : "起動先が設定されていません";
                        if (GUILayout.Button(new GUIContent("開く", launchTip), ToolDockStyles.PrimaryLaunchButton, GUILayout.Width(isWide ? 54f : 46f)))
                        {
                            _pendingAction = () => LaunchAction(mainAction, tool);
                        }
                    }

                    // [Settings] Settings button (Preferences / Project Settings / Settings window)
                    if (settingsActions.Count > 0)
                    {
                        using (new EditorGUI.DisabledScope(!tool.IsInstalled))
                        {
                            string gearTip = settingsActions.Count == 1
                                ? $"設定を開く ({settingsActions[0].GetTooltip()})"
                                : $"設定画面を開く ({settingsActions.Count}件)";
                            if (GUILayout.Button(ToolDockStyles.GearIcon(gearTip), ToolDockStyles.IconActionButton))
                            {
                                if (settingsActions.Count == 1)
                                {
                                    var captured = settingsActions[0];
                                    _pendingAction = () => LaunchAction(captured, tool);
                                }
                                else
                                {
                                    ShowSettingsDropdown(settingsActions, tool);
                                }
                            }
                        }
                    }

                    // [▼] Submenu drawer toggle
                    if (hasSubmenus)
                    {
                        string arrowIcon = isExpanded ? "▲" : "▼";
                        if (GUILayout.Button(new GUIContent(arrowIcon, $"サブメニューを表示 ({subActions.Count}件)"), ToolDockStyles.IconActionButton))
                        {
                            if (isExpanded) _expandedToolIds.Remove(tool.Id);
                            else _expandedToolIds.Add(tool.Id);
                        }
                    }

                    // [Edit] Edit button
                    if (GUILayout.Button(ToolDockStyles.EditIcon("ツール名・開発者・タグ・起動先を編集"), ToolDockStyles.IconActionButton))
                    {
                        _pendingAction = () => ToolEditDialog.Open(tool, _config, _scan, RescanTools);
                    }
                }

                // Row 2: Tags + Quick Tag Add + optional Author / Notes
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(22f);

                    if (showAuthorBadge)
                    {
                        GUILayout.Label(author, ToolDockStyles.SubtleLabel, GUILayout.ExpandWidth(false));
                        GUILayout.Space(4f);
                    }

                    for (int i = 0; i < tags.Count; i++)
                    {
                        string tagName = tags[i];
                        var tagDef = _config.GetTag(tagName);
                        Color tagCol = tagDef != null ? tagDef.GetColor() : ToolDockStyles.AccentBlueColor;
                        var pillStyle = ToolDockStyles.CreateTagPillStyle(tagCol);

                        if (GUILayout.Button(new GUIContent("#" + tagName, "クリックでこのタグで絞り込む"), pillStyle, GUILayout.ExpandWidth(false)))
                        {
                            _selectedTag = string.Equals(_selectedTag, tagName, StringComparison.OrdinalIgnoreCase) ? string.Empty : tagName;
                        }
                    }

                    if (GUILayout.Button(new GUIContent("+タグ", "タグをすばやく付け外し"), ToolDockStyles.AddTagMiniButton, GUILayout.ExpandWidth(false)))
                    {
                        ShowQuickTagMenu(tool);
                    }

                    if (isWide && !string.IsNullOrEmpty(notes))
                    {
                        GUILayout.Space(6f);
                        GUILayout.Label(notes, ToolDockStyles.SubtleLabel);
                    }

                    GUILayout.FlexibleSpace();
                }
            }

            // Expandable Submenu Drawer
            if (hasSubmenus && isExpanded)
            {
                DrawSubmenuDrawer(tool, subActions, mainAction, settingsActions);
            }
        }

        private void DrawSubmenuDrawer(
            DiscoveredTool tool,
            List<ToolAction> subActions,
            ToolAction currentMain,
            List<ToolAction> currentSettings)
        {
            var ov = _config.GetOverride(tool.Id);
            bool hasCustomMain = !tool.IsManual && ov != null && ov.HasCustomMainAction;
            bool hasCustomSettings = !tool.IsManual && ov != null && ov.HasCustomSettingsAction;
            bool hasCustomOverride = hasCustomMain || hasCustomSettings;

            var defaultMain = !tool.IsManual ? tool.DefaultMainAction : null;
            var defaultSettings = !tool.IsManual && tool.SettingsActions.Count > 0 ? tool.SettingsActions[0] : null;
            var primaryCurrentSettings = currentSettings != null && currentSettings.Count > 0 ? currentSettings[0] : null;

            using (new EditorGUILayout.VerticalScope(ToolDockStyles.DrawerBox))
            {
                // Always show clear default status header when default settings is empty or overrides exist
                if (hasCustomOverride || (!tool.IsManual && defaultSettings == null))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (!tool.IsManual && defaultSettings == null)
                        {
                            string info = hasCustomSettings
                                ? "初期設定: なし（現在は手動割り当て中）"
                                : "初期設定: なし（必要な項目を「設定に」で割り当て可能）";
                            GUILayout.Label(info, ToolDockStyles.SubtleLabel);
                        }
                        else if (hasCustomOverride)
                        {
                            GUILayout.Label("※ 起動先が初期状態から変更されています", ToolDockStyles.SubtleLabel);
                        }

                        GUILayout.FlexibleSpace();

                        if (hasCustomOverride)
                        {
                            if (GUILayout.Button(new GUIContent("初期に戻す", "メイン・設定ボタンの起動先を自動検出時の初期状態に戻します"), ToolDockStyles.MiniPinButton, GUILayout.Width(72f)))
                            {
                                _pendingAction = () => ResetActionsToDefault(tool);
                            }
                        }
                    }
                }

                for (int i = 0; i < subActions.Count; i++)
                {
                    var action = subActions[i];
                    bool isCurrentMain = IsSameAction(currentMain, action);
                    bool isCurrentSettings = IsSameAction(primaryCurrentSettings, action);
                    bool isDefaultMain = IsSameAction(defaultMain, action);
                    bool isDefaultSettings = IsSameAction(defaultSettings, action);
                    bool isExtraDefaultSettings = !isDefaultSettings && !tool.IsManual &&
                                                  tool.SettingsActions.Any(s => IsSameAction(s, action));

                    GUIStyle rowStyle = isDefaultMain
                        ? ToolDockStyles.DefaultMainRowBox
                        : ((isDefaultSettings || isExtraDefaultSettings) ? ToolDockStyles.DefaultSettingsRowBox : GUIStyle.none);

                    Rect rowRect = EditorGUILayout.BeginHorizontal(rowStyle);

                    if ((isDefaultMain || isDefaultSettings || isExtraDefaultSettings) && Event.current.type == EventType.Repaint)
                    {
                        Color blueBar = ToolDockStyles.AccentBlueColor;
                        Color greenBar = new Color(0.24f, 0.78f, 0.56f, 1f);
                        if (isDefaultMain && (isDefaultSettings || isExtraDefaultSettings))
                        {
                            float halfH = rowRect.height * 0.5f;
                            EditorGUI.DrawRect(new Rect(rowRect.x, rowRect.y, 3f, halfH), blueBar);
                            EditorGUI.DrawRect(new Rect(rowRect.x, rowRect.y + halfH, 3f, rowRect.height - halfH), greenBar);
                        }
                        else
                        {
                            EditorGUI.DrawRect(new Rect(rowRect.x, rowRect.y, 3f, rowRect.height), isDefaultMain ? blueBar : greenBar);
                        }
                    }

                    string prefix = action.Kind == ToolActionKind.UserPreferences ? "[Pref] "
                        : action.Kind == ToolActionKind.ProjectSettings ? "[Proj] "
                        : action.IsContextMenu ? "[Ctx] "
                        : "• ";

                    if (GUILayout.Button(new GUIContent(prefix + action.Label, action.GetTooltip()), ToolDockStyles.SubmenuItemButton, GUILayout.ExpandWidth(true)))
                    {
                        var captured = action;
                        _pendingAction = () => LaunchAction(captured, tool);
                    }

                    if (isDefaultMain)
                    {
                        GUILayout.Label(new GUIContent("初期メイン", "自動検出時のデフォルト[開く]先"), ToolDockStyles.DefaultMainBadge, GUILayout.ExpandWidth(false));
                    }
                    if (isDefaultSettings)
                    {
                        GUILayout.Label(new GUIContent("初期設定", "自動検出時のデフォルト歯車先"), ToolDockStyles.DefaultSettingsBadge, GUILayout.ExpandWidth(false));
                    }
                    else if (isExtraDefaultSettings)
                    {
                        GUILayout.Label(new GUIContent("初期設定", "自動検出された設定画面"), ToolDockStyles.DefaultSettingsBadge, GUILayout.ExpandWidth(false));
                    }

                    // Pin as Main button (sunken blue pressed style when active)
                    if (isCurrentMain)
                    {
                        GUILayout.Button(
                            new GUIContent("メイン中", "現在 [開く] ボタンに割り当て中"),
                            ToolDockStyles.PinMainActiveButton,
                            GUILayout.Width(54f));
                    }
                    else
                    {
                        if (GUILayout.Button(
                            new GUIContent("メインに", "この項目を [開く] ボタンの起動先に設定"),
                            ToolDockStyles.MiniPinButton,
                            GUILayout.Width(54f)))
                        {
                            var captured = action;
                            _pendingAction = () => PinAsMainAction(tool, captured);
                        }
                    }

                    // Pin as Settings button (sunken green pressed style when active; click again on custom override to revert)
                    if (isCurrentSettings)
                    {
                        string activeTip = hasCustomSettings
                            ? "現在 歯車ボタンに割り当て中（クリックで初期設定に戻す）"
                            : "現在 歯車ボタンに割り当て中";
                        if (GUILayout.Button(
                            new GUIContent("設定中", activeTip),
                            ToolDockStyles.PinSettingsActiveButton,
                            GUILayout.Width(50f)) && hasCustomSettings)
                        {
                            _pendingAction = () => ResetSettingsActionToDefault(tool);
                        }
                    }
                    else
                    {
                        if (GUILayout.Button(
                            new GUIContent("設定に", "この項目を歯車ボタンの起動先に設定"),
                            ToolDockStyles.MiniPinButton,
                            GUILayout.Width(50f)))
                        {
                            var captured = action;
                            _pendingAction = () => PinAsSettingsAction(tool, captured);
                        }
                    }

                    EditorGUILayout.EndHorizontal();
                }
            }
        }

        private void ResetSettingsActionToDefault(DiscoveredTool tool)
        {
            var ov = _config.GetOverride(tool.Id);
            if (ov == null) return;
            ov.CustomSettingsActionKind = ToolActionKind.None;
            ov.CustomSettingsActionTarget = string.Empty;
            ov.CustomSettingsActionLabel = string.Empty;
            ToolDockConfigStore.Save(_config);
            SetStatus($"「{GetEffectiveDisplayName(tool)}」の歯車ボタンを初期状態に戻しました", false);
        }

        private static bool IsSameAction(ToolAction a, ToolAction b)
        {
            return a != null && b != null &&
                   a.Kind == b.Kind &&
                   string.Equals(a.Target, b.Target, StringComparison.OrdinalIgnoreCase);
        }

        private void ResetActionsToDefault(DiscoveredTool tool)
        {
            var ov = _config.GetOverride(tool.Id);
            if (ov == null) return;
            ov.CustomMainActionKind = ToolActionKind.None;
            ov.CustomMainActionTarget = string.Empty;
            ov.CustomMainActionLabel = string.Empty;
            ov.CustomSettingsActionKind = ToolActionKind.None;
            ov.CustomSettingsActionTarget = string.Empty;
            ov.CustomSettingsActionLabel = string.Empty;
            ToolDockConfigStore.Save(_config);
            SetStatus($"「{GetEffectiveDisplayName(tool)}」の起動先を初期状態に戻しました", false);
        }

        private void DrawStatusBar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (!string.IsNullOrEmpty(_statusMessage))
                {
                    Color prev = GUI.color;
                    GUI.color = _statusIsError ? ToolDockStyles.WarningColor : ToolDockStyles.AccentBlueColor;
                    GUILayout.Label(_statusMessage, EditorStyles.miniLabel);
                    GUI.color = prev;
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("×", EditorStyles.toolbarButton, GUILayout.Width(20f)))
                    {
                        _statusMessage = string.Empty;
                    }
                }
                else
                {
                    int installedCount = _scan.Tools.Count(t => t.IsInstalled);
                    GUILayout.Label($"検出: {installedCount} ツール  |  グローバル設定", ToolDockStyles.SubtleLabel);
                    GUILayout.FlexibleSpace();
                }
            }
        }

        // =========================================================================
        // Context Menus & Actions
        // =========================================================================

        private void ShowManagerMenu()
        {
            var menu = new GenericMenu();
            var allAuthors = GetAllAuthors(GetBaseVisibleTools());

            menu.AddItem(new GUIContent("ToolDock Manager 設定を開く..."), false, () =>
                ToolDockSettingsWindow.Open(_config, allAuthors, 0, RescanTools));
            menu.AddItem(new GUIContent("タグ管理..."), false, () =>
                ToolDockSettingsWindow.Open(_config, allAuthors, 1, RescanTools));
            menu.AddItem(new GUIContent("開発者の名寄せ（統合）..."), false, () =>
                ToolDockSettingsWindow.Open(_config, allAuthors, 2, RescanTools));

            menu.AddSeparator(string.Empty);

            menu.AddItem(new GUIContent("並び順/お気に入り優先"), _config.SortMode == ToolSortMode.FavoritesFirst, () =>
            {
                _config.SortMode = ToolSortMode.FavoritesFirst;
                ToolDockConfigStore.Save(_config);
            });
            menu.AddItem(new GUIContent("並び順/名前順"), _config.SortMode == ToolSortMode.Name, () =>
            {
                _config.SortMode = ToolSortMode.Name;
                ToolDockConfigStore.Save(_config);
            });
            menu.AddItem(new GUIContent("並び順/最近使った順"), _config.SortMode == ToolSortMode.Recent, () =>
            {
                _config.SortMode = ToolSortMode.Recent;
                ToolDockConfigStore.Save(_config);
            });

            menu.AddSeparator(string.Empty);

            menu.AddItem(new GUIContent("非表示にしたツールも表示"), _config.ShowHiddenTools, () =>
            {
                _config.ShowHiddenTools = !_config.ShowHiddenTools;
                ToolDockConfigStore.Save(_config);
            });
            menu.AddItem(new GUIContent("他プロジェクトの未導入ツールも表示"), _config.ShowUninstalledGlobalTools, () =>
            {
                _config.ShowUninstalledGlobalTools = !_config.ShowUninstalledGlobalTools;
                ToolDockConfigStore.Save(_config);
            });
            menu.AddItem(new GUIContent("サブメニューにContext/Assetsメニューも含める"), _config.IncludeContextMenusInSublist, () =>
            {
                _config.IncludeContextMenusInSublist = !_config.IncludeContextMenusInSublist;
                ToolDockConfigStore.Save(_config);
            });

            menu.AddSeparator(string.Empty);

            menu.AddItem(new GUIContent("グローバル設定フォルダを開く"), false, ToolDockConfigStore.RevealConfigFolder);
            menu.AddItem(new GUIContent("設定をJSONにエクスポート..."), false, ExportConfig);
            menu.AddItem(new GUIContent("設定をJSONからインポート..."), false, ImportConfig);

            menu.ShowAsContext();
        }

        private void ShowCompactTagFilterMenu()
        {
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent("すべてのタグ"), string.IsNullOrEmpty(_selectedTag), () => _selectedTag = string.Empty);
            menu.AddSeparator(string.Empty);
            for (int i = 0; i < _config.Tags.Count; i++)
            {
                string name = _config.Tags[i].Name;
                menu.AddItem(new GUIContent("#" + name), string.Equals(_selectedTag, name, StringComparison.OrdinalIgnoreCase), () => _selectedTag = name);
            }
            menu.AddSeparator(string.Empty);
            menu.AddItem(new GUIContent("タグを管理..."), false, () =>
                ToolDockSettingsWindow.Open(_config, GetAllAuthors(GetBaseVisibleTools()), 1, RescanTools));
            menu.ShowAsContext();
        }

        private void ShowCompactAuthorFilterMenu()
        {
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent("すべての開発者"), string.IsNullOrEmpty(_selectedAuthor), () => _selectedAuthor = string.Empty);
            menu.AddSeparator(string.Empty);
            var authors = GetAllAuthors(GetBaseVisibleTools());
            for (int i = 0; i < authors.Count; i++)
            {
                string author = authors[i];
                menu.AddItem(new GUIContent(author), string.Equals(_selectedAuthor, author, StringComparison.OrdinalIgnoreCase), () => _selectedAuthor = author);
            }
            menu.AddSeparator(string.Empty);
            menu.AddItem(new GUIContent("開発者の名寄せ（統合）..."), false, () =>
                ToolDockSettingsWindow.Open(_config, authors, 2, RescanTools));
            menu.ShowAsContext();
        }

        private void ShowQuickTagMenu(DiscoveredTool tool)
        {
            var menu = new GenericMenu();
            var currentTags = GetEffectiveTags(tool);

            for (int i = 0; i < _config.Tags.Count; i++)
            {
                string tagName = _config.Tags[i].Name;
                bool has = currentTags.Any(t => string.Equals(t, tagName, StringComparison.OrdinalIgnoreCase));
                menu.AddItem(new GUIContent("#" + tagName), has, () =>
                {
                    var ov = _config.GetOrCreateOverride(tool.Id, tool.DefaultDisplayName, tool.DefaultAuthor);
                    ov.ToggleTag(tagName);
                    if (tool.IsManual)
                    {
                        var manual = _config.GetManualTool(tool.Id);
                        if (manual != null) manual.Tags = new List<string>(ov.Tags);
                    }
                    ToolDockConfigStore.Save(_config);
                    Repaint();
                });
            }

            menu.AddSeparator(string.Empty);
            menu.AddItem(new GUIContent("タグを管理 / 新規作成..."), false, () =>
                ToolDockSettingsWindow.Open(_config, GetAllAuthors(GetBaseVisibleTools()), 1, RescanTools));
            menu.ShowAsContext();
        }

        private void ShowSettingsDropdown(List<ToolAction> settingsActions, DiscoveredTool tool)
        {
            var menu = new GenericMenu();
            foreach (var action in settingsActions)
            {
                var captured = action;
                menu.AddItem(new GUIContent(captured.Label), false, () => LaunchAction(captured, tool));
            }
            menu.ShowAsContext();
        }

        private void LaunchAction(ToolAction action, DiscoveredTool tool)
        {
            bool ok = ToolDockLauncher.Execute(action, tool, _config, out string message);
            if (!ok)
            {
                SetStatus(message, true);
            }
            else
            {
                SetStatus($"起動: {GetEffectiveDisplayName(tool)}", false);
            }
        }

        private void ToggleFavorite(DiscoveredTool tool)
        {
            var ov = _config.GetOrCreateOverride(tool.Id, tool.DefaultDisplayName, tool.DefaultAuthor);
            ov.IsFavorite = !ov.IsFavorite;
            ToolDockConfigStore.Save(_config);
        }

        private void PinAsMainAction(DiscoveredTool tool, ToolAction action)
        {
            if (tool.IsManual)
            {
                var manual = _config.GetManualTool(tool.Id);
                if (manual != null)
                {
                    manual.MainActionKind = action.Kind;
                    manual.MainActionTarget = action.Target;
                    manual.MainActionLabel = action.Label;
                }
                tool.DefaultMainAction = action.Clone();
            }
            else
            {
                var ov = _config.GetOrCreateOverride(tool.Id, tool.DefaultDisplayName, tool.DefaultAuthor);
                if (IsSameAction(tool.DefaultMainAction, action))
                {
                    ov.CustomMainActionKind = ToolActionKind.None;
                    ov.CustomMainActionTarget = string.Empty;
                    ov.CustomMainActionLabel = string.Empty;
                }
                else
                {
                    ov.CustomMainActionKind = action.Kind;
                    ov.CustomMainActionTarget = action.Target;
                    ov.CustomMainActionLabel = action.Label;
                }
            }
            ToolDockConfigStore.Save(_config);
            SetStatus($"[開く] の起動先を「{action.Label}」に変更しました", false);
        }

        private void PinAsSettingsAction(DiscoveredTool tool, ToolAction action)
        {
            if (tool.IsManual)
            {
                var manual = _config.GetManualTool(tool.Id);
                if (manual != null)
                {
                    manual.SettingsActionKind = action.Kind;
                    manual.SettingsActionTarget = action.Target;
                    manual.SettingsActionLabel = action.Label;
                }
                tool.SettingsActions.Clear();
                tool.SettingsActions.Add(action.Clone());
            }
            else
            {
                var ov = _config.GetOrCreateOverride(tool.Id, tool.DefaultDisplayName, tool.DefaultAuthor);
                var defaultSettings = tool.SettingsActions.Count > 0 ? tool.SettingsActions[0] : null;
                if (IsSameAction(defaultSettings, action))
                {
                    ov.CustomSettingsActionKind = ToolActionKind.None;
                    ov.CustomSettingsActionTarget = string.Empty;
                    ov.CustomSettingsActionLabel = string.Empty;
                }
                else
                {
                    ov.CustomSettingsActionKind = action.Kind;
                    ov.CustomSettingsActionTarget = action.Target;
                    ov.CustomSettingsActionLabel = action.Label;
                }
            }
            ToolDockConfigStore.Save(_config);
            SetStatus($"歯車ボタンの起動先を「{action.Label}」に変更しました", false);
        }

        private void ExportConfig()
        {
            string path = EditorUtility.SaveFilePanel("ToolDock設定をエクスポート", "", "tooldock_config.json", "json");
            if (string.IsNullOrEmpty(path)) return;
            if (ToolDockConfigStore.ExportToFile(_config, path))
            {
                SetStatus($"エクスポート完了: {path}", false);
            }
        }

        private void ImportConfig()
        {
            string path = EditorUtility.OpenFilePanel("ToolDock設定をインポート", "", "json");
            if (string.IsNullOrEmpty(path)) return;
            if (ToolDockConfigStore.ImportFromFile(path, out var imported))
            {
                _config = imported;
                RescanTools();
                SetStatus("設定をインポートしました", false);
            }
            else
            {
                SetStatus("インポートに失敗しました（JSON形式を確認してください）", true);
            }
        }

        private void SetStatus(string msg, bool isError)
        {
            _statusMessage = msg;
            _statusIsError = isError;
            Repaint();
        }

        // =========================================================================
        // Data Helpers
        // =========================================================================

        private List<DiscoveredTool> GetBaseVisibleTools()
        {
            var list = new List<DiscoveredTool>();
            if (_scan == null) return list;

            for (int i = 0; i < _scan.Tools.Count; i++)
            {
                var t = _scan.Tools[i];
                if (!t.IsInstalled && !_config.ShowUninstalledGlobalTools) continue;
                var ov = _config.GetOverride(t.Id);
                if (ov != null && ov.IsHidden && !_config.ShowHiddenTools) continue;
                list.Add(t);
            }
            return list;
        }

        private List<DiscoveredTool> GetFilteredAndSortedTools()
        {
            var baseList = GetBaseVisibleTools();
            string query = _searchQuery?.Trim() ?? string.Empty;
            var result = new List<DiscoveredTool>();

            for (int i = 0; i < baseList.Count; i++)
            {
                var t = baseList[i];
                if (_viewFilter == ViewFilter.Favorites && !IsFavorite(t)) continue;
                if (_viewFilter == ViewFilter.Recent && GetLastUsedTicks(t) <= 0) continue;

                if (!string.IsNullOrEmpty(_selectedTag) && !HasTag(t, _selectedTag)) continue;
                if (!string.IsNullOrEmpty(_selectedAuthor) &&
                    !string.Equals(GetEffectiveAuthor(t), _selectedAuthor, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(query) && !MatchesSearch(t, query)) continue;
                result.Add(t);
            }

            if (_viewFilter == ViewFilter.Recent)
            {
                result.Sort((a, b) => GetLastUsedTicks(b).CompareTo(GetLastUsedTicks(a)));
            }
            else if (_config.SortMode == ToolSortMode.Recent)
            {
                result.Sort((a, b) =>
                {
                    int cmp = GetLastUsedTicks(b).CompareTo(GetLastUsedTicks(a));
                    if (cmp != 0) return cmp;
                    return string.Compare(GetEffectiveDisplayName(a), GetEffectiveDisplayName(b), StringComparison.OrdinalIgnoreCase);
                });
            }
            else if (_config.SortMode == ToolSortMode.FavoritesFirst)
            {
                result.Sort((a, b) =>
                {
                    bool fa = IsFavorite(a);
                    bool fb = IsFavorite(b);
                    if (fa != fb) return fa ? -1 : 1;
                    return string.Compare(GetEffectiveDisplayName(a), GetEffectiveDisplayName(b), StringComparison.OrdinalIgnoreCase);
                });
            }
            else
            {
                result.Sort((a, b) =>
                    string.Compare(GetEffectiveDisplayName(a), GetEffectiveDisplayName(b), StringComparison.OrdinalIgnoreCase));
            }

            return result;
        }

        private bool MatchesSearch(DiscoveredTool tool, string query)
        {
            if (ContainsIgnoreCase(GetEffectiveDisplayName(tool), query)) return true;
            if (ContainsIgnoreCase(tool.DefaultDisplayName, query)) return true;
            if (ContainsIgnoreCase(GetEffectiveAuthor(tool), query)) return true;
            if (ContainsIgnoreCase(tool.PackageName, query)) return true;
            if (ContainsIgnoreCase(GetEffectiveNotes(tool), query)) return true;

            var tags = GetEffectiveTags(tool);
            for (int i = 0; i < tags.Count; i++)
            {
                if (ContainsIgnoreCase(tags[i], query)) return true;
            }

            for (int i = 0; i < tool.MenuActions.Count; i++)
            {
                if (ContainsIgnoreCase(tool.MenuActions[i].Target, query)) return true;
            }

            for (int i = 0; i < tool.SettingsActions.Count; i++)
            {
                if (ContainsIgnoreCase(tool.SettingsActions[i].Target, query)) return true;
            }

            return false;
        }

        private static bool ContainsIgnoreCase(string source, string query)
        {
            return !string.IsNullOrEmpty(source) &&
                   source.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private bool IsFavorite(DiscoveredTool tool)
        {
            var ov = _config.GetOverride(tool.Id);
            return ov != null && ov.IsFavorite;
        }

        private long GetLastUsedTicks(DiscoveredTool tool)
        {
            var ov = _config.GetOverride(tool.Id);
            return ov != null ? ov.LastUsedUtcTicks : 0L;
        }

        private string GetEffectiveDisplayName(DiscoveredTool tool)
        {
            var ov = _config.GetOverride(tool.Id);
            if (!tool.IsManual && ov != null && !string.IsNullOrEmpty(ov.CustomDisplayName))
            {
                return ov.CustomDisplayName;
            }
            return tool.DefaultDisplayName;
        }

        private string GetEffectiveAuthor(DiscoveredTool tool)
        {
            var ov = _config.GetOverride(tool.Id);
            string raw = (!tool.IsManual && ov != null && !string.IsNullOrEmpty(ov.CustomAuthor))
                ? ov.CustomAuthor
                : tool.DefaultAuthor;
            return _config.ResolveAuthorAlias(raw);
        }

        private string GetEffectiveNotes(DiscoveredTool tool)
        {
            var ov = _config.GetOverride(tool.Id);
            if (ov != null && !string.IsNullOrEmpty(ov.Notes)) return ov.Notes;
            if (tool.IsManual)
            {
                var manual = _config.GetManualTool(tool.Id);
                if (manual != null) return manual.Notes ?? string.Empty;
            }
            return string.Empty;
        }

        private List<string> GetEffectiveTags(DiscoveredTool tool)
        {
            var ov = _config.GetOverride(tool.Id);
            if (ov != null && ov.Tags != null && ov.Tags.Count > 0) return ov.Tags;
            if (tool.IsManual)
            {
                var manual = _config.GetManualTool(tool.Id);
                if (manual != null && manual.Tags != null) return manual.Tags;
            }
            return EmptyStringList;
        }

        private bool HasTag(DiscoveredTool tool, string tagName)
        {
            var tags = GetEffectiveTags(tool);
            for (int i = 0; i < tags.Count; i++)
            {
                if (string.Equals(tags[i], tagName, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private ToolAction GetEffectiveMainAction(DiscoveredTool tool)
        {
            var ov = _config.GetOverride(tool.Id);
            if (!tool.IsManual && ov != null && ov.HasCustomMainAction)
            {
                return new ToolAction
                {
                    Kind = ov.CustomMainActionKind,
                    Target = ov.CustomMainActionTarget,
                    Label = string.IsNullOrEmpty(ov.CustomMainActionLabel)
                        ? ToolDockScanner.GetLeafName(ov.CustomMainActionTarget)
                        : ov.CustomMainActionLabel
                };
            }
            return tool.DefaultMainAction;
        }

        private List<ToolAction> GetEffectiveSettingsActions(DiscoveredTool tool)
        {
            var list = new List<ToolAction>();
            var ov = _config.GetOverride(tool.Id);
            if (!tool.IsManual && ov != null && ov.HasCustomSettingsAction)
            {
                // User explicitly pinned a specific settings action -> gear button opens it directly
                list.Add(new ToolAction
                {
                    Kind = ov.CustomSettingsActionKind,
                    Target = ov.CustomSettingsActionTarget,
                    Label = string.IsNullOrEmpty(ov.CustomSettingsActionLabel)
                        ? ToolDockScanner.GetLeafName(ov.CustomSettingsActionTarget)
                        : ov.CustomSettingsActionLabel,
                    IsSettingsCandidate = true
                });
                return list;
            }

            for (int i = 0; i < tool.SettingsActions.Count; i++)
            {
                var s = tool.SettingsActions[i];
                if (!list.Any(x => x.Kind == s.Kind && string.Equals(x.Target, s.Target, StringComparison.OrdinalIgnoreCase)))
                {
                    list.Add(s);
                }
            }
            return list;
        }

        private List<ToolAction> GetVisibleSubActions(DiscoveredTool tool)
        {
            var list = new List<ToolAction>();
            for (int i = 0; i < tool.SettingsActions.Count; i++)
            {
                var s = tool.SettingsActions[i];
                if (!list.Any(x => x.Kind == s.Kind && string.Equals(x.Target, s.Target, StringComparison.OrdinalIgnoreCase)))
                {
                    list.Add(s);
                }
            }
            for (int i = 0; i < tool.MenuActions.Count; i++)
            {
                var m = tool.MenuActions[i];
                if (m.IsContextMenu && !_config.IncludeContextMenusInSublist) continue;
                if (!list.Any(x => x.Kind == m.Kind && string.Equals(x.Target, m.Target, StringComparison.OrdinalIgnoreCase)))
                {
                    list.Add(m);
                }
            }
            return list;
        }

        private List<string> GetAllAuthors(List<DiscoveredTool> tools)
        {
            return tools
                .Select(t => GetEffectiveAuthor(t))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(a => a, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static string BuildToolTooltip(DiscoveredTool tool, string author, ToolAction mainAction, string notes)
        {
            string tip = $"{tool.DefaultDisplayName}\n開発者: {author}";
            if (!string.IsNullOrEmpty(tool.PackageName))
            {
                tip += $"\nPackage: {tool.PackageName} (v{tool.Version})";
            }
            if (mainAction != null && mainAction.IsValid)
            {
                tip += $"\n起動先: {mainAction.GetTooltip()}";
            }
            if (!string.IsNullOrEmpty(notes))
            {
                tip += $"\nメモ: {notes}";
            }
            return tip;
        }

        private static readonly List<string> EmptyStringList = new List<string>(0);
    }
}
