using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace InkRunner.Editor
{
    internal sealed class ForegroundCloudAtlasCopy : AssetPostprocessor
    {
        internal const string Atlas = "Assets/Sprites/BackgroundProps/Background_Props.png";
        private const string TerrainAtlas = "Assets/Sprites/BlackInkPrototype/Environment/Terrain_Atlas.png";
        private static string CopyFolderKey => "InkRunner.CloudAtlas.ArtFolder." + Application.dataPath;

        [MenuItem("Tools/InkRunner/Art/Select Atlas Copy Folder...")]
        private static void SelectFolder()
        {
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string suggested = Path.Combine(desktop, "잉크", "Art");
            string folder = EditorUtility.OpenFolderPanel("아틀라스 사본을 저장할 폴더", EditorPrefs.GetString(CopyFolderKey,
                Directory.Exists(suggested) ? suggested : desktop), "");
            if (string.IsNullOrEmpty(folder)) return;
            if (TryWriteCopy(folder))
            {
                foreach (string path in AssetDatabase.GetAllAssetPaths())
                    if (path != Atlas && IsMirroredAtlas(path)) TryWriteCopy(folder, path);
                EditorPrefs.SetString(CopyFolderKey, folder);
                Debug.Log("Art atlas copy linked: " + folder);
            }
        }

        private static bool IsMirroredAtlas(string path)
        {
            return path == TerrainAtlas || (path.StartsWith("Assets/Sprites/BackgroundProps/Background_Props", StringComparison.Ordinal)
                && path.EndsWith(".png", StringComparison.OrdinalIgnoreCase));
        }

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            string folder = EditorPrefs.GetString(CopyFolderKey, "");
            if (folder.Length == 0) return;
            foreach (string path in imported)
                if (IsMirroredAtlas(path)) TryWriteCopy(folder, path);
            foreach (string path in moved)
                if (Array.IndexOf(imported, path) < 0 && IsMirroredAtlas(path)) TryWriteCopy(folder, path);
        }

        internal static bool TryWriteCopy(string folder, string atlas = Atlas)
        {
            string stage = null;
            try
            {
                string source = Path.GetFullPath(atlas);
                string destination = Path.GetFullPath(Path.Combine(folder, Path.GetFileName(atlas)));
                if (string.Equals(source, destination, StringComparison.OrdinalIgnoreCase))
                {
                    Debug.LogWarning("아틀라스 사본은 원본과 다른 폴더를 선택해 주세요.");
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
                Debug.LogWarning("아틀라스 사본 저장 실패: " + error.Message);
                return false;
            }
            finally
            {
                if (stage != null && File.Exists(stage)) File.Delete(stage);
            }
        }
    }
}
