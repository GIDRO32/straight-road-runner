using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Writes StreamingAssets/music_index.txt: every song file under StreamingAssets, one relative path per line.
/// Android packs StreamingAssets inside the app where folders can't be listed, so MusicManager reads this list there.
/// Runs by itself before every build; also Tools ▸ Straight Road Runner ▸ Update Music Index.
/// </summary>
public class MusicIndexBuilder : IPreprocessBuildWithReport
{
    private static readonly string[] Formats = { ".mp3", ".ogg", ".wav" };

    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        Write();
    }

    [MenuItem("Tools/Straight Road Runner/Update Music Index")]
    private static void WriteFromMenu()
    {
        int count = Write();
        Debug.Log($"Music index updated: {count} songs in StreamingAssets/{MusicManager.IndexFileName}");
    }

    private static int Write()
    {
        string root = Application.streamingAssetsPath;
        if (!Directory.Exists(root)) return 0;

        var lines = new List<string>();
        foreach (string file in Directory.GetFiles(root, "*.*", SearchOption.AllDirectories))
        {
            string ext = Path.GetExtension(file).ToLowerInvariant();
            if (System.Array.IndexOf(Formats, ext) < 0) continue;
            lines.Add(file.Substring(root.Length + 1).Replace('\\', '/'));
        }
        lines.Sort(System.StringComparer.OrdinalIgnoreCase);

        string path = Path.Combine(root, MusicManager.IndexFileName);
        string text = string.Join("\n", lines) + "\n";
        if (!File.Exists(path) || File.ReadAllText(path) != text)
        {
            File.WriteAllText(path, text);
            AssetDatabase.Refresh();
        }
        return lines.Count;
    }
}
