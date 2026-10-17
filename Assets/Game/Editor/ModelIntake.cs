using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace DragonCompanion.EditorTools
{
    /// <summary>
    /// Brings image-to-3D models from ArtSource/Incoming into the game. Each file (e.g. ForestDragon.glb / .fbx /
    /// .obj) goes through Blender (Tools/blender_intake.py: join, decimate to ~30k triangles, feet on the ground,
    /// FBX + textures) into Assets/Game/Resources/Art/Characters/&lt;Name&gt;/. The game fits its own skeleton at runtime
    /// (DragonModelImport, HumanoidModelImport). Batch: -executeMethod DragonCompanion.EditorTools.ModelIntake.ProcessIncoming
    /// </summary>
    public static class ModelIntake
    {
        const string Incoming = "ArtSource/Incoming";
        public const string OutputRoot = "Assets/Game/Resources/Art/Characters";

        static string FindBlender()
        {
            string env = System.Environment.GetEnvironmentVariable("BLENDER_EXE");
            if (!string.IsNullOrEmpty(env) && File.Exists(env)) return env;
            string pf = System.Environment.GetFolderPath(System.Environment.SpecialFolder.ProgramFiles);
            string root = Path.Combine(pf, "Blender Foundation");
            if (Directory.Exists(root))
                foreach (var dir in Directory.GetDirectories(root))
                {
                    string exe = Path.Combine(dir, "blender.exe");
                    if (File.Exists(exe)) return exe;
                }
            return null;
        }

        static bool IsPerson(string name)
        {
            foreach (Outfit o in System.Enum.GetValues(typeof(Outfit)))
                if (HumanoidModelImport.ModelName(o) == name) return true;
            return false;
        }

        [MenuItem("Dragon Companion/Art/Process incoming models")]
        public static void ProcessIncoming()
        {
            int done = 0, failed = 0;
            string blender = FindBlender();
            if (!Directory.Exists(Incoming)) Directory.CreateDirectory(Incoming);
            foreach (var file in Directory.GetFiles(Incoming))
            {
                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext != ".glb" && ext != ".gltf" && ext != ".fbx" && ext != ".obj") continue;
                string name = Path.GetFileNameWithoutExtension(file);
                string outDir = Path.Combine(OutputRoot, name);
                string outFbx = Path.Combine(outDir, name + ".fbx");
                Directory.CreateDirectory(outDir);
                if (blender == null)
                {
                    if (ext == ".fbx")
                    {
                        // No Blender: copy the FBX and its textures as they are.
                        File.Copy(file, outFbx, true);
                        foreach (var tex in Directory.GetFiles(Path.GetDirectoryName(file)))
                            if (tex.EndsWith(".png") || tex.EndsWith(".jpg") || tex.EndsWith(".jpeg")) File.Copy(tex, Path.Combine(outDir, Path.GetFileName(tex)), true);
                        done++;
                    }
                    else { Debug.LogError("[ModelIntake] Blender not found; cannot convert " + file); failed++; }
                    continue;
                }
                int tris = IsPerson(name) ? 25000 : 30000;   // targets from ArtSource/Incoming/README.md
                var psi = new ProcessStartInfo(blender,
                    $"-b --factory-startup -P \"{Path.GetFullPath("Tools/blender_intake.py")}\" -- \"{Path.GetFullPath(file)}\" \"{Path.GetFullPath(outFbx)}\" {tris}")
                { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
                using (var p = Process.Start(psi))
                {
                    string stdout = p.StandardOutput.ReadToEnd();
                    string stderr = p.StandardError.ReadToEnd();
                    p.WaitForExit();
                    foreach (var line in stdout.Split('\n')) if (line.Contains("[intake]")) Debug.Log("[ModelIntake] " + name + ": " + line.Trim());
                    if (p.ExitCode != 0 || !File.Exists(outFbx)) { Debug.LogError($"[ModelIntake] Blender failed for {file} (exit {p.ExitCode})\n{stderr}"); failed++; }
                    else done++;
                }
            }
            AssetDatabase.Refresh();
            Debug.Log($"[ModelIntake] {done} model(s) imported, {failed} failed. Output: {OutputRoot}");
            if (Application.isBatchMode) EditorApplication.Exit(failed == 0 ? 0 : 1);
        }
    }

    /// <summary>Import settings for character models: readable meshes (the game rigs them), no Unity rig/animation.</summary>
    public class CharacterModelPostprocessor : AssetPostprocessor
    {
        bool InCharacters => assetPath.Replace('\\', '/').StartsWith(ModelIntake.OutputRoot);

        void OnPreprocessModel()
        {
            if (!InCharacters) return;
            var mi = (ModelImporter)assetImporter;
            mi.isReadable = true;
            mi.animationType = ModelImporterAnimationType.None;
            mi.importAnimation = false;
            mi.importBlendShapes = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.importNormals = ModelImporterNormals.Import;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
        }

        void OnPreprocessTexture()
        {
            if (!InCharacters) return;
            var ti = (TextureImporter)assetImporter;
            string n = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            ti.sRGBTexture = !(n.Contains("normal") || n.Contains("rough") || n.Contains("metal"));
            ti.mipmapEnabled = true;
            ti.maxTextureSize = 2048;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
