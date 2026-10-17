using System.Collections;
using Unity.AI.Navigation;
using UnityEngine;

namespace DragonCompanion
{
    // TEMPORARY review step for the Mechanical / Lightning / Air isle session. Not to be committed.
    public partial class AutoTest
    {
        [AutoTestStep(900)]
        IEnumerator ReviewMlaIsles()
        {
            // Build-time profile (while on Mother Island): kit vs generic kit, NavMesh bake, first creature sculpt.
            foreach (var id in new[] { "mechanical_isle", "lightning_isle", "air_isle" })
            {
                var def = GameData.Isle(id);
                if (def == null) continue;
                var holder = new GameObject("ProbeHolder").transform;
                for (int pass = 0; pass < 2; pass++)
                {
                    var d = JsonUtility.FromJson<IsleDef>(JsonUtility.ToJson(def));
                    if (pass == 1) d.kit = "none_probe";
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    var res = IsleBuilder.Build(d, holder, false);
                    long tb = sw.ElapsedMilliseconds;
                    sw.Restart();
                    var surface = res.Root.AddComponent<NavMeshSurface>();
                    surface.collectObjects = CollectObjects.Children;
                    surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
                    surface.layerMask = (1 << IslandBuilder.GroundLayer) | (1 << IslandBuilder.ObstacleLayer) | (1 << IslandBuilder.BoundaryLayer);
                    surface.BuildNavMesh();
                    long tn = sw.ElapsedMilliseconds;
                    Metric($"probe_{id}_{(pass == 0 ? "kit" : "generic")}_build_ms", tb.ToString());
                    Metric($"probe_{id}_{(pass == 0 ? "kit" : "generic")}_navmesh_ms", tn.ToString());
                    surface.RemoveData();
                    IsleBuilder.Destroy(res);
                    yield return null;
                }
                Object.Destroy(holder.gameObject);
                foreach (var e in GameData.Enemies.Values)
                {
                    if (e.Element != def.Element) continue;
                    var clone = JsonUtility.FromJson<EnemyDef>(JsonUtility.ToJson(e));
                    clone.model = e.id;
                    clone.id = e.id + "_probe" + Random.Range(0, 99999);
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    var rig = CreatureFactory.Create(clone);
                    Metric($"probe_sculpt_{e.id}_ms", sw.ElapsedMilliseconds.ToString());
                    if (rig != null) Object.Destroy(rig.gameObject);
                    yield return null;
                }
            }
            foreach (var id in new[] { "mechanical_isle", "lightning_isle", "air_isle" })
            {
                var def = GameData.Isle(id);
                if (def == null) continue;
                _s.SetExplorerMode(true);
                _s.Travel(id);
                yield return WaitTravel();
                if (_s.CurrentIsle == null) continue;
                var shape = _s.CurrentIsle.Shape;
                int i = 0;
                foreach (var b in _s.CurrentIsle.Barriers)
                {
                    b.Root.SetActive(true);
                    TeleportWorld(b.Position - b.Root.transform.forward * 4.5f, b.Root.transform.eulerAngles.y);
                    yield return Wait(1.2f);
                    yield return Shot($"90_{id}_barrier_{i++}");
                    b.Root.SetActive(false);
                }
                // Every landmass reachable from the arrival (bridges walkable).
                foreach (var land in shape.Lands)
                {
                    Vector3 c = shape.OnGroundLocal(land.C.x, land.C.y);
                    var path = new UnityEngine.AI.NavMeshPath();
                    bool ok = UnityEngine.AI.NavMesh.SamplePosition(_s.CurrentIsle.Arrival, out var a0, 2f, UnityEngine.AI.NavMesh.AllAreas) &&
                              UnityEngine.AI.NavMesh.SamplePosition(c, out var a1, 6f, UnityEngine.AI.NavMesh.AllAreas) &&
                              UnityEngine.AI.NavMesh.CalculatePath(a0.position, a1.position, UnityEngine.AI.NavMesh.AllAreas, path) && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete;
                    Check($"[review {id}] landmass {land.Data.id} reachable on the NavMesh", ok, path.status.ToString());
                }
                foreach (var p in def.points)
                {
                    Vector3 w = shape.OnGroundLocal(p.x, p.z);
                    TeleportWorld(w + new Vector3(0, 0, -9f), 0f);
                    _s.Cam.SetOverride(w + Vector3.up * 3f, 20f, 24f, 20f, 0f);
                    yield return Wait(1.2f);
                    yield return Shot($"91_{id}_{p.id}");
                }
                for (int k = 0; k < shape.Bridges.Count; k++)
                {
                    var br = shape.Bridges[k];
                    Vector2 mid = (br.A + br.B) * 0.5f;
                    Vector3 w = shape.OnGroundLocal(mid.x, mid.y);
                    TeleportWorld(shape.OnGroundLocal(br.A.x, br.A.y), Mathf.Atan2(br.B.x - br.A.x, br.B.y - br.A.y) * Mathf.Rad2Deg);
                    _s.Cam.SetOverride(w + Vector3.up * 1f, 22f, 22f, Mathf.Atan2(br.B.x - br.A.x, br.B.y - br.A.y) * Mathf.Rad2Deg + 70f, 0f);
                    yield return Wait(1.2f);
                    yield return Shot($"93_{id}_bridge_{k}");
                    // Walk onto the middle of the bridge and check the feet are on the planks.
                    _s.Cam.ClearOverride();
                    TeleportWorld(w, Mathf.Atan2(br.B.x - br.A.x, br.B.y - br.A.y) * Mathf.Rad2Deg);
                    yield return Wait(1.0f);
                    float t = 0.5f;
                    float plank = Mathf.Lerp(br.HA, br.HB, t) + 0.12f - IsleShape.BridgeSag(br, t) + shape.Origin.y;
                    Metric($"review_{id}_bridge{k}_feet_minus_planks_m", (_s.Player.transform.position.y - plank).ToString("0.00"));
                    yield return Shot($"94_{id}_on_bridge_{k}");
                }
                if (_s.CurrentIsle.BossPosition != Vector3.zero)
                {
                    Vector3 bp = _s.CurrentIsle.BossPosition;
                    foreach (float yaw in new[] { 0f, 120f, 240f })
                    {
                        _s.Cam.SetOverride(bp + Vector3.up * 2.5f, 13f, 16f, yaw, 0f);
                        yield return Wait(1.0f);
                        yield return Shot($"95_{id}_guardian_{(int)yaw}");
                    }
                    _s.Cam.ClearOverride();
                }
                Vector3 o = shape.Origin;
                TeleportWorld(_s.CurrentIsle.Arrival, def.arrival.yaw);
                _s.Cam.SetOverride(o + Vector3.up * 6f, 120f, 48f, 200f, 0f);
                yield return Wait(1.5f);
                yield return Shot($"92_{id}_overview");
                _s.Cam.SetOverride(o + Vector3.up * 6f, 110f, 34f, 20f, 0f);
                yield return Wait(1.0f);
                yield return Shot($"92_{id}_overview_b");
                _s.Cam.ClearOverride();
            }
            _s.SetExplorerMode(false);
            _s.Travel(MotherIslandLayout.ZoneId);
            yield return WaitTravel();
        }
    }
}
