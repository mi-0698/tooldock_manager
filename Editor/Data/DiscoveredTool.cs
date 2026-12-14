using System;
using System.Collections.Generic;
using UnityEditor;

namespace ToolDock.Data
{
    public enum ToolActionKind
    {
        None = 0,
        MenuItem = 1,
        UserPreferences = 2,
        ProjectSettings = 3,
        EditorWindowType = 4,
        AssetPath = 5,
        Url = 6
    }

    [Serializable]
    public class ToolAction
    {
        public ToolActionKind Kind = ToolActionKind.None;
        public string Label = string.Empty;
        public string Target = string.Empty;
        public bool IsContextMenu;
        public bool IsSettingsCandidate;
        public int PriorityScore;

        public bool IsValid => Kind != ToolActionKind.None && !string.IsNullOrEmpty(Target);

        public ToolAction Clone()
        {
            return new ToolAction
            {
                Kind = Kind,
                Label = Label,
                Target = Target,
                IsContextMenu = IsContextMenu,
                IsSettingsCandidate = IsSettingsCandidate,
                PriorityScore = PriorityScore
            };
        }

        public string GetTooltip()
        {
            switch (Kind)
            {
                case ToolActionKind.MenuItem:
                    return $"Menu: {Target}";
                case ToolActionKind.UserPreferences:
                    return $"Preferences: {Target}";
                case ToolActionKind.ProjectSettings:
                    return $"Project Settings: {Target}";
                case ToolActionKind.EditorWindowType:
                    return $"Window: {Target}";
                case ToolActionKind.AssetPath:
                    return $"Asset: {Target}";
                case ToolActionKind.Url:
                    return $"URL: {Target}";
                default:
                    return string.Empty;
            }
        }
    }

    public class DiscoveredTool
    {
        /// <summary>
        /// Stable cross-project identifier:
        /// - "pkg:<package.name>" for VPM/UPM packages
        /// - "asm:<AssemblyName>" for custom .asmdef tools in Assets
        /// - "menu:<Root/Group>" for Assets scripts in Assembly-CSharp-Editor
        /// - "manual:<guid>" for manually added tools
        /// </summary>
        public string Id = string.Empty;

        public string DefaultDisplayName = string.Empty;
        public string DefaultAuthor = string.Empty;
        public string PackageName = string.Empty;
        public string Version = string.Empty;
        public string Description = string.Empty;
        public string AssemblyName = string.Empty;
        public bool IsManual;
        public bool IsInstalled = true;

        public ToolAction DefaultMainAction;
        public List<ToolAction> MenuActions = new List<ToolAction>();
        public List<ToolAction> SettingsActions = new List<ToolAction>();
        public List<string> WindowTypeNames = new List<string>();
    }

    public class DetectedMenuCatalogItem
    {
        public string MenuPath = string.Empty;
        public string DisplayLabel = string.Empty;
        public string SourceName = string.Empty;
        public string Author = string.Empty;
        public bool IsContextMenu;
    }

    public class DetectedSettingsCatalogItem
    {
        public string Path = string.Empty;
        public string Label = string.Empty;
        public SettingsScope Scope;
        public string SourceName = string.Empty;
        public string Author = string.Empty;
    }

    public class DetectedWindowCatalogItem
    {
        public string FullTypeName = string.Empty;
        public string DisplayName = string.Empty;
        public string SourceName = string.Empty;
        public string Author = string.Empty;
    }
}
