using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using ToolDock.Data;
using UnityEditor;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace ToolDock.Core
{
    public class ScanResult
    {
        public List<DiscoveredTool> Tools = new List<DiscoveredTool>();
        public List<DetectedMenuCatalogItem> MenuCatalog = new List<DetectedMenuCatalogItem>();
        public List<DetectedSettingsCatalogItem> SettingsCatalog = new List<DetectedSettingsCatalogItem>();
        public List<DetectedWindowCatalogItem> WindowCatalog = new List<DetectedWindowCatalogItem>();
        public HashSet<string> InstalledMenuPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> InstalledSettingsPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> InstalledWindowTypes = new HashSet<string>(StringComparer.Ordinal);
        public DateTime ScannedAtLocal;
    }

    public static class ToolDockScanner
    {
        private static readonly Regex ShortcutRegex = new Regex(
            @"\s+[%#&_]+(?:[A-Za-z0-9]|F(?:1[0-2]|[1-9])|LEFT|RIGHT|UP|DOWN|HOME|END|PGUP|PGDN|INS|DEL|TAB|SPACE|RETURN|ENTER|BACKSPACE|ESC)$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly HashSet<string> GenericRootMenus = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Tools", "Window", "Help", "Edit", "File", "Assets", "GameObject", "Component", "CONTEXT", "VRChat SDK"
        };

        private static readonly HashSet<string> ContextRootMenus = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "CONTEXT", "GameObject", "Assets", "Component"
        };

        private static readonly HashSet<string> GenericNamespaces = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Editor", "Scripts", "Tools", "Utility", "Utilities", "Utils", "Common", "Core", "Global", "DefaultNamespace"
        };

        private static readonly HashSet<string> ReverseDnsPrefixes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "com", "jp", "net", "org", "io", "dev", "me", "co", "vrchat", "vrc", "app", "xyz", "gg", "info", "ch", "de", "uk", "fr"
        };

        private static readonly HashSet<string> ShortTlds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "dev", "io", "net", "org", "com", "jp", "me", "app", "gg", "xyz", "co"
        };

        private static readonly string[] PositiveMainKeywords =
        {
            "control panel", "window", "console", "manager", "editor", "panel",
            "emulator", "explorer", "viewer", "dashboard", "hub", "launcher",
            "cleaner", "optimizer", "setup", "wizard", "open ", "show ", "ツール", "マネージャー", "ウィンドウ"
        };

        private static readonly string[] NegativeMainKeywords =
        {
            "debug", "test", "dump", "clear", "reset", "clean", "refresh",
            "docsgenerator", "sample", "example", "bug report", "splash screen",
            "reload domain", "version mismatch", "checkdic", "locale", "migrate"
        };

        private static readonly string[] SettingsKeywords =
        {
            "settings", "setting", "preferences", "preference", "config", "configuration", "options", "option", "設定"
        };

        public static ScanResult Scan(ToolDockConfig config)
        {
            var result = new ScanResult
            {
                ScannedAtLocal = DateTime.Now
            };

            var packageCache = new Dictionary<Assembly, PackageInfo>();
            var toolsById = new Dictionary<string, DiscoveredTool>(StringComparer.Ordinal);
            var menuCatalogDedup = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var settingsCatalogDedup = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // 1. Scan MenuItems
            var menuMethods = TypeCache.GetMethodsWithAttribute<MenuItem>();
            foreach (var method in menuMethods)
            {
                if (method == null || method.DeclaringType == null) continue;
                var asm = method.DeclaringType.Assembly;
                if (IsExcludedAssembly(asm, packageCache, out var pkg)) continue;

                object[] attrs;
                try
                {
                    attrs = method.GetCustomAttributes(typeof(MenuItem), false);
                }
                catch
                {
                    continue;
                }

                foreach (var obj in attrs)
                {
                    if (!(obj is MenuItem attr)) continue;
                    if (attr.validate) continue;
                    if (string.IsNullOrWhiteSpace(attr.menuItem)) continue;

                    string cleanPath = StripMenuShortcut(attr.menuItem);
                    if (string.IsNullOrWhiteSpace(cleanPath)) continue;
                    if (cleanPath.EndsWith("/", StringComparison.Ordinal)) continue;

                    bool isContext = IsContextMenuPath(cleanPath);
                    string leaf = GetLeafName(cleanPath);
                    bool isSettingsMenu = !isContext && IsSettingsName(leaf);

                    result.InstalledMenuPaths.Add(cleanPath);

                    string toolId = ResolveToolId(pkg, asm, cleanPath, method.DeclaringType);
                    string displayName = ResolveToolDisplayName(pkg, asm, cleanPath, method.DeclaringType);
                    string author = ExtractAuthorName(pkg, asm, cleanPath, method.DeclaringType);

                    if (menuCatalogDedup.Add(cleanPath))
                    {
                        result.MenuCatalog.Add(new DetectedMenuCatalogItem
                        {
                            MenuPath = cleanPath,
                            DisplayLabel = leaf,
                            SourceName = displayName,
                            Author = author,
                            IsContextMenu = isContext
                        });
                    }

                    var tool = GetOrCreateTool(toolsById, toolId, displayName, author, pkg, asm);
                    if (!HasAction(tool.MenuActions, ToolActionKind.MenuItem, cleanPath))
                    {
                        var action = new ToolAction
                        {
                            Kind = ToolActionKind.MenuItem,
                            Label = BuildCompactMenuLabel(cleanPath, displayName),
                            Target = cleanPath,
                            IsContextMenu = isContext,
                            IsSettingsCandidate = isSettingsMenu,
                            PriorityScore = ScoreMenuAction(cleanPath, leaf, displayName, isContext, isSettingsMenu)
                        };
                        tool.MenuActions.Add(action);
                    }
                }
            }

            // 2. Scan SettingsProvider & SettingsProviderGroup
            ScanSettingsProviders(
                TypeCache.GetMethodsWithAttribute<SettingsProviderAttribute>(),
                false,
                packageCache,
                toolsById,
                settingsCatalogDedup,
                result);

            ScanSettingsProviders(
                TypeCache.GetMethodsWithAttribute<SettingsProviderGroupAttribute>(),
                true,
                packageCache,
                toolsById,
                settingsCatalogDedup,
                result);

            // 3. Scan EditorWindow subclasses
            var windowTypes = TypeCache.GetTypesDerivedFrom<EditorWindow>();
            foreach (var type in windowTypes)
            {
                if (type == null || type.IsAbstract || type.IsGenericTypeDefinition) continue;
                var asm = type.Assembly;
                if (IsExcludedAssembly(asm, packageCache, out var pkg)) continue;

                string fullName = type.FullName;
                if (string.IsNullOrEmpty(fullName)) continue;

                result.InstalledWindowTypes.Add(fullName);

                string sourceName = pkg != null && !string.IsNullOrWhiteSpace(pkg.displayName)
                    ? pkg.displayName
                    : CleanAssemblyName(asm.GetName().Name);
                string author = ExtractAuthorName(pkg, asm, null, type);

                result.WindowCatalog.Add(new DetectedWindowCatalogItem
                {
                    FullTypeName = fullName,
                    DisplayName = ObjectNames.NicifyVariableName(type.Name),
                    SourceName = sourceName,
                    Author = author
                });

                string toolId = pkg != null
                    ? "pkg:" + pkg.name
                    : (!IsDefaultUnityEditorAssembly(asm.GetName().Name) ? "asm:" + asm.GetName().Name : null);

                if (!string.IsNullOrEmpty(toolId) && toolsById.TryGetValue(toolId, out var existingTool))
                {
                    if (!existingTool.WindowTypeNames.Contains(fullName))
                    {
                        existingTool.WindowTypeNames.Add(fullName);
                    }
                }
            }

            // 4. Finalize each discovered tool (prune context-only noise, populate SettingsActions, choose DefaultMainAction)
            foreach (var tool in toolsById.Values)
            {
                // Add settings-like top-level menus into SettingsActions (after SettingsProviders)
                foreach (var menuAction in tool.MenuActions)
                {
                    if (menuAction.IsSettingsCandidate &&
                        !HasAction(tool.SettingsActions, menuAction.Kind, menuAction.Target))
                    {
                        tool.SettingsActions.Add(menuAction.Clone());
                    }
                }

                // Sort MenuActions: top-level first, highest score first, then alphabetically
                tool.MenuActions.Sort((a, b) =>
                {
                    if (a.IsContextMenu != b.IsContextMenu) return a.IsContextMenu ? 1 : -1;
                    int scoreCmp = b.PriorityScore.CompareTo(a.PriorityScore);
                    if (scoreCmp != 0) return scoreCmp;
                    return string.Compare(a.Label, b.Label, StringComparison.OrdinalIgnoreCase);
                });

                bool hasTopLevelMenu = tool.MenuActions.Any(m => !m.IsContextMenu);
                bool hasSettings = tool.SettingsActions.Count > 0;

                // Keep tools that have at least one top-level menu or settings provider (avoid clutter from pure context-menu utilities unless overridden)
                var userOv = config?.GetOverride(tool.Id);
                bool hasUserCustomization = userOv != null &&
                    (userOv.IsFavorite || userOv.HasCustomMainAction || userOv.HasCustomSettingsAction || (userOv.Tags != null && userOv.Tags.Count > 0));

                if (!hasTopLevelMenu && !hasSettings && !hasUserCustomization)
                {
                    continue;
                }

                // Pick best default main action
                var bestTopMenu = tool.MenuActions.FirstOrDefault(m => !m.IsContextMenu);
                if (bestTopMenu != null)
                {
                    tool.DefaultMainAction = bestTopMenu.Clone();
                }
                else if (hasSettings)
                {
                    tool.DefaultMainAction = tool.SettingsActions[0].Clone();
                }
                else if (tool.MenuActions.Count > 0)
                {
                    tool.DefaultMainAction = tool.MenuActions[0].Clone();
                }

                result.Tools.Add(tool);
            }

            // 5. Merge manual tools from global config
            if (config != null && config.ManualTools != null)
            {
                foreach (var manual in config.ManualTools)
                {
                    if (manual == null || string.IsNullOrEmpty(manual.Id)) continue;

                    var mainAction = new ToolAction
                    {
                        Kind = manual.MainActionKind,
                        Target = manual.MainActionTarget ?? string.Empty,
                        Label = string.IsNullOrWhiteSpace(manual.MainActionLabel)
                            ? GetLeafName(manual.MainActionTarget)
                            : manual.MainActionLabel
                    };

                    var tool = new DiscoveredTool
                    {
                        Id = manual.Id,
                        DefaultDisplayName = string.IsNullOrWhiteSpace(manual.DisplayName) ? "(名称未設定)" : manual.DisplayName,
                        DefaultAuthor = string.IsNullOrWhiteSpace(manual.Author) ? "手動登録" : manual.Author,
                        IsManual = true,
                        IsInstalled = IsActionAvailableInProject(mainAction, result),
                        DefaultMainAction = mainAction.IsValid ? mainAction : null
                    };

                    if (mainAction.IsValid)
                    {
                        tool.MenuActions.Add(mainAction.Clone());
                    }

                    if (manual.SettingsActionKind != ToolActionKind.None && !string.IsNullOrEmpty(manual.SettingsActionTarget))
                    {
                        tool.SettingsActions.Add(new ToolAction
                        {
                            Kind = manual.SettingsActionKind,
                            Target = manual.SettingsActionTarget,
                            Label = string.IsNullOrWhiteSpace(manual.SettingsActionLabel)
                                ? GetLeafName(manual.SettingsActionTarget)
                                : manual.SettingsActionLabel,
                            IsSettingsCandidate = true
                        });
                    }

                    if (manual.ExtraActions != null)
                    {
                        foreach (var extra in manual.ExtraActions)
                        {
                            if (extra != null && extra.IsValid)
                            {
                                tool.MenuActions.Add(extra.Clone());
                            }
                        }
                    }

                    result.Tools.Add(tool);
                }
            }

            // 6. Optionally add uninstalled tools remembered in global config (favorites / tagged)
            if (config != null && config.ToolOverrides != null)
            {
                var presentIds = new HashSet<string>(result.Tools.Select(t => t.Id), StringComparer.Ordinal);
                foreach (var ov in config.ToolOverrides)
                {
                    if (ov == null || string.IsNullOrEmpty(ov.ToolId)) continue;
                    if (presentIds.Contains(ov.ToolId)) continue;
                    if (ov.ToolId.StartsWith("manual:", StringComparison.Ordinal)) continue;

                    bool worthRemembering = ov.IsFavorite || (ov.Tags != null && ov.Tags.Count > 0) || !string.IsNullOrEmpty(ov.CustomDisplayName);
                    if (!worthRemembering) continue;

                    result.Tools.Add(new DiscoveredTool
                    {
                        Id = ov.ToolId,
                        DefaultDisplayName = !string.IsNullOrEmpty(ov.CustomDisplayName)
                            ? ov.CustomDisplayName
                            : (!string.IsNullOrEmpty(ov.LastKnownDisplayName) ? ov.LastKnownDisplayName : ov.ToolId),
                        DefaultAuthor = !string.IsNullOrEmpty(ov.CustomAuthor)
                            ? ov.CustomAuthor
                            : (!string.IsNullOrEmpty(ov.LastKnownAuthor) ? ov.LastKnownAuthor : "その他"),
                        IsInstalled = false
                    });
                }
            }

            result.MenuCatalog.Sort((a, b) => string.Compare(a.MenuPath, b.MenuPath, StringComparison.OrdinalIgnoreCase));
            result.SettingsCatalog.Sort((a, b) => string.Compare(a.Path, b.Path, StringComparison.OrdinalIgnoreCase));
            result.WindowCatalog.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase));

            return result;
        }

        private static void ScanSettingsProviders(
            TypeCache.MethodCollection methods,
            bool isGroup,
            Dictionary<Assembly, PackageInfo> packageCache,
            Dictionary<string, DiscoveredTool> toolsById,
            HashSet<string> settingsCatalogDedup,
            ScanResult result)
        {
            foreach (var method in methods)
            {
                if (method == null || method.DeclaringType == null) continue;
                if (!method.IsStatic || method.GetParameters().Length != 0) continue;

                var asm = method.DeclaringType.Assembly;
                if (IsExcludedAssembly(asm, packageCache, out var pkg)) continue;

                object invoked;
                try
                {
                    invoked = method.Invoke(null, null);
                }
                catch
                {
                    continue;
                }

                if (invoked == null) continue;

                if (isGroup && invoked is SettingsProvider[] providers)
                {
                    foreach (var p in providers)
                    {
                        RegisterSettingsProvider(p, pkg, asm, method.DeclaringType, toolsById, settingsCatalogDedup, result);
                    }
                }
                else if (invoked is SettingsProvider single)
                {
                    RegisterSettingsProvider(single, pkg, asm, method.DeclaringType, toolsById, settingsCatalogDedup, result);
                }
            }
        }

        private static void RegisterSettingsProvider(
            SettingsProvider provider,
            PackageInfo pkg,
            Assembly asm,
            Type declaringType,
            Dictionary<string, DiscoveredTool> toolsById,
            HashSet<string> settingsCatalogDedup,
            ScanResult result)
        {
            if (provider == null || string.IsNullOrWhiteSpace(provider.settingsPath)) return;

            string path = provider.settingsPath.Trim();
            string label = !string.IsNullOrWhiteSpace(provider.label) ? provider.label.Trim() : GetLeafName(path);
            ToolActionKind kind = provider.scope == SettingsScope.User
                ? ToolActionKind.UserPreferences
                : ToolActionKind.ProjectSettings;

            string catalogKey = kind + ":" + path;
            result.InstalledSettingsPaths.Add(catalogKey);

            string author = ExtractAuthorName(pkg, asm, null, declaringType);
            string displayName = pkg != null && !string.IsNullOrWhiteSpace(pkg.displayName)
                ? pkg.displayName
                : (!IsDefaultUnityEditorAssembly(asm.GetName().Name) ? CleanAssemblyName(asm.GetName().Name) : label);

            if (settingsCatalogDedup.Add(catalogKey))
            {
                result.SettingsCatalog.Add(new DetectedSettingsCatalogItem
                {
                    Path = path,
                    Label = label,
                    Scope = provider.scope,
                    SourceName = displayName,
                    Author = author
                });
            }

            // Find or create matching tool
            DiscoveredTool targetTool = null;
            if (pkg != null)
            {
                string id = "pkg:" + pkg.name;
                targetTool = GetOrCreateTool(toolsById, id, displayName, author, pkg, asm);
            }
            else if (!IsDefaultUnityEditorAssembly(asm.GetName().Name))
            {
                string id = "asm:" + asm.GetName().Name;
                targetTool = GetOrCreateTool(toolsById, id, displayName, author, null, asm);
            }
            else
            {
                // Try to match an existing Assembly-CSharp-Editor tool by label or namespace
                string nsRoot = ExtractNamespaceRoot(declaringType);
                targetTool = toolsById.Values.FirstOrDefault(t =>
                    string.Equals(t.AssemblyName, asm.GetName().Name, StringComparison.Ordinal) &&
                    (string.Equals(t.DefaultDisplayName, label, StringComparison.OrdinalIgnoreCase) ||
                     (!string.IsNullOrEmpty(nsRoot) && string.Equals(t.DefaultAuthor, nsRoot, StringComparison.OrdinalIgnoreCase)) ||
                     t.DefaultDisplayName.IndexOf(label, StringComparison.OrdinalIgnoreCase) >= 0));

                if (targetTool == null)
                {
                    string id = "settings:" + path;
                    targetTool = GetOrCreateTool(toolsById, id, label, author, null, asm);
                }
            }

            if (!HasAction(targetTool.SettingsActions, kind, path))
            {
                string scopeTag = provider.scope == SettingsScope.User ? "Preferences" : "Project Settings";
                targetTool.SettingsActions.Insert(0, new ToolAction
                {
                    Kind = kind,
                    Label = $"{label} ({scopeTag})",
                    Target = path,
                    IsSettingsCandidate = true,
                    PriorityScore = 100
                });
            }
        }

        private static DiscoveredTool GetOrCreateTool(
            Dictionary<string, DiscoveredTool> toolsById,
            string id,
            string displayName,
            string author,
            PackageInfo pkg,
            Assembly asm)
        {
            if (toolsById.TryGetValue(id, out var existing))
            {
                return existing;
            }

            var created = new DiscoveredTool
            {
                Id = id,
                DefaultDisplayName = string.IsNullOrWhiteSpace(displayName) ? id : displayName.Trim(),
                DefaultAuthor = string.IsNullOrWhiteSpace(author) ? "その他" : author.Trim(),
                PackageName = pkg?.name ?? string.Empty,
                Version = pkg?.version ?? string.Empty,
                Description = pkg?.description ?? string.Empty,
                AssemblyName = asm?.GetName().Name ?? string.Empty,
                IsInstalled = true
            };
            toolsById[id] = created;
            return created;
        }

        private static bool IsExcludedAssembly(Assembly asm, Dictionary<Assembly, PackageInfo> packageCache, out PackageInfo pkg)
        {
            pkg = null;
            if (asm == null) return true;

            string asmName = asm.GetName().Name ?? string.Empty;
            if (string.IsNullOrEmpty(asmName)) return true;

            // Exclude ourselves
            if (string.Equals(asmName, "ToolDock.Editor", StringComparison.OrdinalIgnoreCase))
                return true;

            // Exclude BCL / Mono / System
            if (asmName.Equals("mscorlib", StringComparison.OrdinalIgnoreCase) ||
                asmName.Equals("netstandard", StringComparison.OrdinalIgnoreCase) ||
                asmName.StartsWith("System", StringComparison.OrdinalIgnoreCase) ||
                asmName.StartsWith("Mono.", StringComparison.OrdinalIgnoreCase) ||
                asmName.StartsWith("Microsoft.", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (!packageCache.TryGetValue(asm, out pkg))
            {
                try
                {
                    pkg = PackageInfo.FindForAssembly(asm);
                }
                catch
                {
                    pkg = null;
                }
                packageCache[asm] = pkg;
            }

            if (pkg != null)
            {
                if (pkg.name.StartsWith("com.unity.", StringComparison.OrdinalIgnoreCase))
                    return true;
                return false;
            }

            // No PackageInfo -> exclude Unity built-in editor/engine assemblies
            if (asmName.StartsWith("UnityEditor", StringComparison.OrdinalIgnoreCase) ||
                asmName.StartsWith("UnityEngine", StringComparison.OrdinalIgnoreCase) ||
                asmName.StartsWith("Unity.", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return false;
        }

        private static bool IsDefaultUnityEditorAssembly(string asmName)
        {
            return string.Equals(asmName, "Assembly-CSharp-Editor", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(asmName, "Assembly-CSharp-Editor-firstpass", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(asmName, "Assembly-CSharp", StringComparison.OrdinalIgnoreCase);
        }

        private static string ResolveToolId(PackageInfo pkg, Assembly asm, string cleanMenuPath, Type declaringType)
        {
            if (pkg != null && !string.IsNullOrEmpty(pkg.name))
            {
                return "pkg:" + pkg.name;
            }

            string asmName = asm.GetName().Name;
            if (!IsDefaultUnityEditorAssembly(asmName))
            {
                return "asm:" + asmName;
            }

            string menuGroup = ExtractMenuGroupKey(cleanMenuPath);
            return "menu:" + menuGroup;
        }

        private static string ResolveToolDisplayName(PackageInfo pkg, Assembly asm, string cleanMenuPath, Type declaringType)
        {
            if (pkg != null)
            {
                if (!string.IsNullOrWhiteSpace(pkg.displayName))
                    return pkg.displayName.Trim();
                return pkg.name;
            }

            string asmName = asm.GetName().Name;
            if (!IsDefaultUnityEditorAssembly(asmName))
            {
                return CleanAssemblyName(asmName);
            }

            string group = ExtractMenuGroupKey(cleanMenuPath);
            int slash = group.IndexOf('/');
            if (slash >= 0 && slash + 1 < group.Length)
            {
                string root = group.Substring(0, slash);
                if (GenericRootMenus.Contains(root))
                {
                    return group.Substring(slash + 1);
                }
            }
            return group;
        }

        private static string ExtractAuthorName(PackageInfo pkg, Assembly asm, string cleanMenuPath, Type declaringType)
        {
            if (pkg != null)
            {
                if (pkg.author != null && !string.IsNullOrWhiteSpace(pkg.author.name))
                {
                    return pkg.author.name.Trim();
                }

                // Fallback: extract developer segment from reverse-DNS package name (e.g. jp.lilxyzw.liltoon -> lilxyzw)
                string fromPkgId = ExtractAuthorFromPackageName(pkg.name);
                if (!string.IsNullOrEmpty(fromPkgId))
                {
                    return fromPkgId;
                }
            }

            string nsRoot = ExtractNamespaceRoot(declaringType);
            if (!string.IsNullOrEmpty(nsRoot))
            {
                return nsRoot;
            }

            if (asm != null && !IsDefaultUnityEditorAssembly(asm.GetName().Name))
            {
                string asmName = asm.GetName().Name;
                string[] parts = asmName.Split('.');
                if (parts.Length >= 2 && !GenericNamespaces.Contains(parts[0]))
                {
                    return parts[0];
                }
            }

            if (!string.IsNullOrEmpty(cleanMenuPath))
            {
                string[] segs = cleanMenuPath.Split('/');
                if (segs.Length >= 2 && !GenericRootMenus.Contains(segs[0]))
                {
                    return segs[0];
                }
            }

            return "Local / Assets";
        }

        private static string ExtractAuthorFromPackageName(string packageName)
        {
            if (string.IsNullOrWhiteSpace(packageName)) return string.Empty;
            string[] parts = packageName.Split('.');
            if (parts.Length >= 3)
            {
                if (ReverseDnsPrefixes.Contains(parts[0]))
                {
                    return parts[1];
                }
                if (ShortTlds.Contains(parts[1]))
                {
                    return parts[0] + "." + parts[1];
                }
                return parts[0];
            }
            if (parts.Length == 2)
            {
                return ReverseDnsPrefixes.Contains(parts[0]) ? parts[1] : parts[0];
            }
            return packageName;
        }

        private static string ExtractNamespaceRoot(Type type)
        {
            if (type == null || string.IsNullOrWhiteSpace(type.Namespace)) return string.Empty;
            string[] parts = type.Namespace.Split('.');
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i].Trim();
                if (string.IsNullOrEmpty(part)) continue;
                if (ReverseDnsPrefixes.Contains(part)) continue;
                if (GenericNamespaces.Contains(part)) continue;
                return part;
            }
            return string.Empty;
        }

        private static string ExtractMenuGroupKey(string cleanMenuPath)
        {
            string[] parts = cleanMenuPath.Split('/');
            if (parts.Length == 0) return cleanMenuPath;
            if (parts.Length == 1) return parts[0];

            if (GenericRootMenus.Contains(parts[0]))
            {
                return parts[0] + "/" + parts[1];
            }
            return parts[0];
        }

        private static string CleanAssemblyName(string asmName)
        {
            if (string.IsNullOrWhiteSpace(asmName)) return string.Empty;
            string cleaned = asmName;
            if (cleaned.EndsWith(".Editor", StringComparison.OrdinalIgnoreCase))
            {
                cleaned = cleaned.Substring(0, cleaned.Length - ".Editor".Length);
            }
            else if (cleaned.EndsWith("_Editor", StringComparison.OrdinalIgnoreCase))
            {
                cleaned = cleaned.Substring(0, cleaned.Length - "_Editor".Length);
            }
            return cleaned;
        }

        public static string StripMenuShortcut(string rawMenuItem)
        {
            if (string.IsNullOrWhiteSpace(rawMenuItem)) return string.Empty;
            string trimmed = rawMenuItem.Trim();
            string stripped = ShortcutRegex.Replace(trimmed, string.Empty);
            return stripped.Trim();
        }

        private static bool IsContextMenuPath(string cleanMenuPath)
        {
            int slash = cleanMenuPath.IndexOf('/');
            string root = slash >= 0 ? cleanMenuPath.Substring(0, slash) : cleanMenuPath;
            return ContextRootMenus.Contains(root);
        }

        private static bool IsSettingsName(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            string lower = text.ToLowerInvariant();
            for (int i = 0; i < SettingsKeywords.Length; i++)
            {
                if (lower.Contains(SettingsKeywords[i])) return true;
            }
            return false;
        }

        private static int ScoreMenuAction(string fullPath, string leaf, string toolDisplayName, bool isContext, bool isSettings)
        {
            int score = 0;
            if (isContext) score -= 100;

            int depth = fullPath.Count(c => c == '/');
            if (depth == 1) score += 25;
            else if (depth == 2) score += 12;
            else if (depth >= 4) score -= 10 * (depth - 3);

            string lowerPath = fullPath.ToLowerInvariant();
            string lowerLeaf = leaf.ToLowerInvariant();

            for (int i = 0; i < PositiveMainKeywords.Length; i++)
            {
                if (lowerLeaf.Contains(PositiveMainKeywords[i]))
                {
                    score += 30;
                    break;
                }
            }

            for (int i = 0; i < NegativeMainKeywords.Length; i++)
            {
                if (lowerPath.Contains(NegativeMainKeywords[i]))
                {
                    score -= 45;
                }
            }

            if (isSettings)
            {
                score -= 20;
            }

            if (!string.IsNullOrWhiteSpace(toolDisplayName) &&
                lowerLeaf.Contains(toolDisplayName.ToLowerInvariant()))
            {
                score += 18;
            }

            return score;
        }

        private static string BuildCompactMenuLabel(string fullPath, string toolDisplayName)
        {
            string[] parts = fullPath.Split('/');
            if (parts.Length <= 2) return fullPath;

            // Show last two segments for clarity (e.g. "Utilities / Convert ...")
            string tail = parts[parts.Length - 2] + " / " + parts[parts.Length - 1];
            if (!string.IsNullOrEmpty(toolDisplayName) &&
                string.Equals(parts[parts.Length - 2], toolDisplayName, StringComparison.OrdinalIgnoreCase))
            {
                return parts[parts.Length - 1];
            }
            return tail;
        }

        public static string GetLeafName(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return string.Empty;
            int idx = path.LastIndexOf('/');
            return idx >= 0 && idx + 1 < path.Length ? path.Substring(idx + 1) : path;
        }

        private static bool HasAction(List<ToolAction> list, ToolActionKind kind, string target)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Kind == kind && string.Equals(list[i].Target, target, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        public static bool IsActionAvailableInProject(ToolAction action, ScanResult scan)
        {
            if (action == null || !action.IsValid) return false;
            switch (action.Kind)
            {
                case ToolActionKind.MenuItem:
                    return scan.InstalledMenuPaths.Contains(action.Target);
                case ToolActionKind.UserPreferences:
                    return scan.InstalledSettingsPaths.Contains(ToolActionKind.UserPreferences + ":" + action.Target);
                case ToolActionKind.ProjectSettings:
                    return scan.InstalledSettingsPaths.Contains(ToolActionKind.ProjectSettings + ":" + action.Target);
                case ToolActionKind.EditorWindowType:
                    return scan.InstalledWindowTypes.Contains(action.Target);
                case ToolActionKind.AssetPath:
                    return !string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(action.Target));
                case ToolActionKind.Url:
                    return true;
                default:
                    return false;
            }
        }
    }
}
