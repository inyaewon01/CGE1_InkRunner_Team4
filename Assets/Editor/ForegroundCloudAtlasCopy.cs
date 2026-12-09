using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace InkRunner.Editor
{
    internal sealed class ForegroundCloudAtlasCopy : AssetPostprocessor
    {
        internal const string Atlas = "Assets/Sprites/ForegroundClouds/Foreground_Clouds_Atlas.png";
        private static string CopyFolderKey => "InkRunner.CloudAtlas.ArtFolder." + Application.dataPath;

        [MenuItem("Tools/InkRunner/Clouds/Select Art Copy Folder...")]
        private static void SelectFolder()
        {
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string suggested = Path.Combine(desktop, "잉크", "Art");
            string folder = EditorUtility.OpenFolderPanel("구름 아틀라스 사본을 저장할 폴더", EditorPrefs.GetString(CopyFolderKey,
                Directory.Exists(suggested) ? suggested : desktop), "");
            if (string.IsNullOrEmpty(folder)) return;
            if (TryWriteCopy(folder))
            {
                EditorPrefs.SetString(CopyFolderKey, folder);
                Debug.Log("Foreground cloud atlas copy linked: " + folder);
            }
        }

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (Array.IndexOf(imported, Atlas) < 0 && Array.IndexOf(moved, Atlas) < 0) return;
            string folder = EditorPrefs.GetString(CopyFolderKey, "");
            if (folder.Length > 0) TryWriteCopy(folder);
        }

        internal static bool TryWriteCopy(string folder)
        {
            string stage = null;
            try
            {
                string source = Path.GetFullPath(Atlas);
                string destination = Path.GetFullPath(Path.Combine(folder, Path.GetFileName(Atlas)));
                if (string.Equals(source, destination, StringComparison.OrdinalIgnoreCase))
                {
                    Debug.LogWarning("구름 아틀라스 사본은 원본과 다른 폴더를 선택해 주세요.");
                    return false;
                }
                stage = Path.Combine(folder, "." + Guid.NewGuid().ToString("N") + ".tmp");
                File.Copy(source, stage);
                if (File.Exists(destination)) File.Replace(stage, destination, null);
                else File.Move(stage, destination);
                return true;
            }
            catch (Exception error)
            {
                Debug.LogWarning("구름 아틀라스 사본 저장 실패: " + error.Message);
                return false;
            }
            finally
            {
                if (stage != null && File.Exists(stage)) File.Delete(stage);
            }
        }
    }
}
