using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace ToolDock.Data
{
    public static class ToolDockConfigStore
    {
        private const string FolderName = "ToolDock_Manager";
        private const string FileName = "config.json";

        private static ToolDockConfig _cached;
        private static DateTime _lastLoadedWriteTimeUtc = DateTime.MinValue;

        public static string ConfigDirectory
        {
            get
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                if (string.IsNullOrEmpty(appData))
                {
                    appData = Environment.GetFolderPath(Environment.SpecialFolder.Personal);
                }
                return Path.Combine(appData, FolderName);
            }
        }

        public static string ConfigFilePath => Path.Combine(ConfigDirectory, FileName);

        public static ToolDockConfig Load(bool forceReload = false)
        {
            string path = ConfigFilePath;
            if (!forceReload && _cached != null)
            {
                if (File.Exists(path))
                {
                    DateTime writeTime = File.GetLastWriteTimeUtc(path);
                    if (writeTime == _lastLoadedWriteTimeUtc)
                    {
                        return _cached;
                    }
                }
                else
                {
                    return _cached;
                }
            }

            try
            {
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path, Encoding.UTF8);
                    if (!string.IsNullOrWhiteSpace(json))
                    {
                        var loaded = JsonUtility.FromJson<ToolDockConfig>(json);
                        if (loaded != null)
                        {
                            NormalizeConfig(loaded);
                            _cached = loaded;
                            _lastLoadedWriteTimeUtc = File.GetLastWriteTimeUtc(path);
                            return _cached;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ToolDock Manager] グローバル設定の読み込みに失敗したためデフォルトを使用します: {ex.Message}");
            }

            _cached = ToolDockConfig.CreateDefault();
            Save(_cached);
            return _cached;
        }

        public static void Save(ToolDockConfig config)
        {
            if (config == null) return;
            NormalizeConfig(config);
            _cached = config;

            try
            {
                string dir = ConfigDirectory;
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string path = ConfigFilePath;
                string tmpPath = path + ".tmp";
                string json = JsonUtility.ToJson(config, true);

                File.WriteAllText(tmpPath, json, new UTF8Encoding(false));
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
                File.Move(tmpPath, path);
                _lastLoadedWriteTimeUtc = File.GetLastWriteTimeUtc(path);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ToolDock Manager] グローバル設定の保存に失敗しました: {ex.Message}");
            }
        }

        public static bool ExportToFile(ToolDockConfig config, string destinationPath)
        {
            if (config == null || string.IsNullOrEmpty(destinationPath)) return false;
            try
            {
                string json = JsonUtility.ToJson(config, true);
                File.WriteAllText(destinationPath, json, new UTF8Encoding(false));
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ToolDock Manager] 設定のエクスポートに失敗しました: {ex.Message}");
                return false;
            }
        }

        public static bool ImportFromFile(string sourcePath, out ToolDockConfig importedConfig)
        {
            importedConfig = null;
            if (string.IsNullOrEmpty(sourcePath) || !File.Exists(sourcePath)) return false;

            try
            {
                string json = File.ReadAllText(sourcePath, Encoding.UTF8);
                var parsed = JsonUtility.FromJson<ToolDockConfig>(json);
                if (parsed == null) return false;

                NormalizeConfig(parsed);
                Save(parsed);
                importedConfig = parsed;
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ToolDock Manager] 設定のインポートに失敗しました: {ex.Message}");
                return false;
            }
        }

        public static void RevealConfigFolder()
        {
            string dir = ConfigDirectory;
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            EditorUtility.RevealInFinder(File.Exists(ConfigFilePath) ? ConfigFilePath : dir);
        }

        private static void NormalizeConfig(ToolDockConfig config)
        {
            // Migrate v1 configs whose default was FavoritesFirst so starring doesn't jump items unexpectedly
            if (config.SchemaVersion < 2)
            {
                if (config.SortMode == ToolSortMode.FavoritesFirst)
                {
                    config.SortMode = ToolSortMode.Name;
                }
                config.SchemaVersion = ToolDockConfig.CurrentSchemaVersion;
            }

            if (config.TwoPaneBreakpointWidth < 360f || config.TwoPaneBreakpointWidth > 1200f)
            {
                config.TwoPaneBreakpointWidth = 600f;
            }
            if (config.Tags == null) config.Tags = new System.Collections.Generic.List<TagDefinition>();
            if (config.AuthorAliases == null) config.AuthorAliases = new System.Collections.Generic.List<AuthorAlias>();
            if (config.ToolOverrides == null) config.ToolOverrides = new System.Collections.Generic.List<ToolUserOverride>();
            if (config.ManualTools == null) config.ManualTools = new System.Collections.Generic.List<ManualToolEntry>();

            foreach (var ov in config.ToolOverrides)
            {
                if (ov.Tags == null) ov.Tags = new System.Collections.Generic.List<string>();
            }
            foreach (var mt in config.ManualTools)
            {
                if (mt.Tags == null) mt.Tags = new System.Collections.Generic.List<string>();
                if (mt.ExtraActions == null) mt.ExtraActions = new System.Collections.Generic.List<ToolAction>();
            }
        }
    }
}
