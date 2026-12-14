using System;
using System.Collections.Generic;
using UnityEngine;

namespace ToolDock.Data
{
    public enum ToolSortMode
    {
        Name = 0,
        Recent = 1,
        FavoritesFirst = 2
    }

    [Serializable]
    public class ToolDockConfig
    {
        public const int CurrentSchemaVersion = 2;

        public int SchemaVersion = CurrentSchemaVersion;

        // UI preferences
        public bool GroupByAuthor = true;
        public bool ShowHiddenTools = false;
        public bool ShowUninstalledGlobalTools = false;
        public bool IncludeContextMenusInSublist = false;
        public bool ShowVersionBadge = true;
        public float TwoPaneBreakpointWidth = 600f;
        public ToolSortMode SortMode = ToolSortMode.Name;

        // Collections
        public List<TagDefinition> Tags = new List<TagDefinition>();
        public List<AuthorAlias> AuthorAliases = new List<AuthorAlias>();
        public List<ToolUserOverride> ToolOverrides = new List<ToolUserOverride>();
        public List<ManualToolEntry> ManualTools = new List<ManualToolEntry>();

        public static ToolDockConfig CreateDefault()
        {
            var config = new ToolDockConfig();
            config.Tags.AddRange(new[]
            {
                new TagDefinition("アバター改変", "#4A9EFF"),
                new TagDefinition("シェーダー", "#B36BFF"),
                new TagDefinition("最適化・軽量化", "#3EC98A"),
                new TagDefinition("Animator・表情", "#FF9F43"),
                new TagDefinition("検証・テスト", "#FF6B81"),
                new TagDefinition("ワールド", "#2BCBBA"),
                new TagDefinition("アップロード前", "#F7B731")
            });
            return config;
        }

        public ToolUserOverride GetOverride(string toolId)
        {
            if (string.IsNullOrEmpty(toolId)) return null;
            for (int i = 0; i < ToolOverrides.Count; i++)
            {
                if (string.Equals(ToolOverrides[i].ToolId, toolId, StringComparison.Ordinal))
                {
                    return ToolOverrides[i];
                }
            }
            return null;
        }

        public ToolUserOverride GetOrCreateOverride(string toolId, string fallbackDisplayName = null, string fallbackAuthor = null)
        {
            var existing = GetOverride(toolId);
            if (existing != null)
            {
                if (string.IsNullOrEmpty(existing.LastKnownDisplayName) && !string.IsNullOrEmpty(fallbackDisplayName))
                {
                    existing.LastKnownDisplayName = fallbackDisplayName;
                }
                if (string.IsNullOrEmpty(existing.LastKnownAuthor) && !string.IsNullOrEmpty(fallbackAuthor))
                {
                    existing.LastKnownAuthor = fallbackAuthor;
                }
                return existing;
            }

            var created = new ToolUserOverride
            {
                ToolId = toolId,
                LastKnownDisplayName = fallbackDisplayName ?? string.Empty,
                LastKnownAuthor = fallbackAuthor ?? string.Empty
            };
            ToolOverrides.Add(created);
            return created;
        }

        public ManualToolEntry GetManualTool(string toolId)
        {
            if (string.IsNullOrEmpty(toolId)) return null;
            for (int i = 0; i < ManualTools.Count; i++)
            {
                if (string.Equals(ManualTools[i].Id, toolId, StringComparison.Ordinal))
                {
                    return ManualTools[i];
                }
            }
            return null;
        }

        public TagDefinition GetTag(string tagName)
        {
            if (string.IsNullOrEmpty(tagName)) return null;
            for (int i = 0; i < Tags.Count; i++)
            {
                if (string.Equals(Tags[i].Name, tagName, StringComparison.OrdinalIgnoreCase))
                {
                    return Tags[i];
                }
            }
            return null;
        }

        public string ResolveAuthorAlias(string author)
        {
            if (string.IsNullOrWhiteSpace(author)) return "その他";
            string current = author.Trim();
            for (int depth = 0; depth < 4; depth++)
            {
                bool matched = false;
                for (int i = 0; i < AuthorAliases.Count; i++)
                {
                    var alias = AuthorAliases[i];
                    if (string.IsNullOrWhiteSpace(alias.FromAuthor) || string.IsNullOrWhiteSpace(alias.ToAuthor))
                        continue;

                    if (string.Equals(alias.FromAuthor.Trim(), current, StringComparison.OrdinalIgnoreCase))
                    {
                        current = alias.ToAuthor.Trim();
                        matched = true;
                        break;
                    }
                }
                if (!matched) break;
            }
            return current;
        }
    }

    [Serializable]
    public class TagDefinition
    {
        public string Name = string.Empty;
        public string ColorHex = "#4A9EFF";

        public TagDefinition() { }

        public TagDefinition(string name, string colorHex)
        {
            Name = name;
            ColorHex = colorHex;
        }

        public Color GetColor()
        {
            if (ColorUtility.TryParseHtmlString(ColorHex, out var color))
            {
                return color;
            }
            return new Color(0.29f, 0.62f, 1f, 1f);
        }
    }

    [Serializable]
    public class AuthorAlias
    {
        public string FromAuthor = string.Empty;
        public string ToAuthor = string.Empty;
    }

    [Serializable]
    public class ToolUserOverride
    {
        public string ToolId = string.Empty;
        public string LastKnownDisplayName = string.Empty;
        public string LastKnownAuthor = string.Empty;

        public bool IsFavorite;
        public bool IsHidden;
        public string CustomDisplayName = string.Empty;
        public string CustomAuthor = string.Empty;
        public string Notes = string.Empty;
        public List<string> Tags = new List<string>();

        public ToolActionKind CustomMainActionKind = ToolActionKind.None;
        public string CustomMainActionTarget = string.Empty;
        public string CustomMainActionLabel = string.Empty;

        public ToolActionKind CustomSettingsActionKind = ToolActionKind.None;
        public string CustomSettingsActionTarget = string.Empty;
        public string CustomSettingsActionLabel = string.Empty;

        public long LastUsedUtcTicks;
        public int UseCount;

        public bool HasCustomMainAction =>
            CustomMainActionKind != ToolActionKind.None && !string.IsNullOrEmpty(CustomMainActionTarget);

        public bool HasCustomSettingsAction =>
            CustomSettingsActionKind != ToolActionKind.None && !string.IsNullOrEmpty(CustomSettingsActionTarget);

        public bool HasTag(string tagName)
        {
            if (Tags == null || string.IsNullOrEmpty(tagName)) return false;
            for (int i = 0; i < Tags.Count; i++)
            {
                if (string.Equals(Tags[i], tagName, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public void ToggleTag(string tagName)
        {
            if (string.IsNullOrWhiteSpace(tagName)) return;
            if (Tags == null) Tags = new List<string>();

            for (int i = 0; i < Tags.Count; i++)
            {
                if (string.Equals(Tags[i], tagName, StringComparison.OrdinalIgnoreCase))
                {
                    Tags.RemoveAt(i);
                    return;
                }
            }
            Tags.Add(tagName.Trim());
        }
    }

    [Serializable]
    public class ManualToolEntry
    {
        public string Id = string.Empty;
        public string DisplayName = string.Empty;
        public string Author = string.Empty;
        public string Notes = string.Empty;
        public List<string> Tags = new List<string>();

        public ToolActionKind MainActionKind = ToolActionKind.MenuItem;
        public string MainActionTarget = string.Empty;
        public string MainActionLabel = string.Empty;

        public ToolActionKind SettingsActionKind = ToolActionKind.None;
        public string SettingsActionTarget = string.Empty;
        public string SettingsActionLabel = string.Empty;

        public List<ToolAction> ExtraActions = new List<ToolAction>();
    }
}
