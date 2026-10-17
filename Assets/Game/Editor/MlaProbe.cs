using System.Text;
using UnityEngine;

namespace DragonCompanion.EditorTools
{
    // TEMPORARY timing probe for the Mechanical / Lightning / Air isle session. Not to be committed.
    public static class MlaProbe
    {
        public static void Run()
        {
            GameData.LoadAll();
            var sb = new StringBuilder();
            string[] ids = { "elder_root_guardian", "thornback_boarlet", "leaf_sprite", "clockwork_wolf", "gear_beetle", "automaton", "grand_gearkeeper",
                             "spark_cat", "thunder_hawk_chick", "storm_elemental", "tempest_sovereign", "cloud_fox", "wind_sprite", "sky_ray", "skywatcher" };
            for (int pass = 0; pass < 2; pass++)
                foreach (var id in ids)
                {
                    if (!GameData.Enemies.TryGetValue(id, out var e)) continue;
                    var clone = JsonUtility.FromJson<EnemyDef>(JsonUtility.ToJson(e));
                    clone.model = e.id;
                    clone.id = e.id + "_p" + pass;
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    var rig = CreatureFactory.Create(clone);
                    long ms = sw.ElapsedMilliseconds;
                    if (pass == 1) sb.AppendLine($"PROBE {id} {ms} ms");
                    if (rig != null) Object.DestroyImmediate(rig.gameObject);
                }
            Debug.Log(sb.ToString());
            System.IO.File.WriteAllText("D:/ClaudeCode/_logs/mla/probe.txt", sb.ToString());
        }
    }
}
