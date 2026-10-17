using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// Scripted end-to-end runtime test (run the Windows build with -autotest). Drives the real game through
    /// the InputAdapter's scripted channel and the same session API the UI uses, checks gameplay state
    /// (not just visuals), captures screenshots and writes autotest_report.json, then quits (exit code 0/1).
    /// </summary>
    public partial class AutoTest : MonoBehaviour
    {
        public bool ArtOnly;

        string _dir;
        readonly List<string> _checks = new List<string>();
        readonly List<string> _metrics = new List<string>();
        readonly List<string> _errors = new List<string>();
        int _failures;
        GameBootstrap _boot;
        GameSession _s;
        InputAdapter _in;
        int _damageEvents, _projectiles, _telegraphs, _calmed;
        bool _shotCombat;

        void OnEnable() { Application.logMessageReceived += OnLog; }
        void OnDisable() { Application.logMessageReceived -= OnLog; }

        void OnLog(string msg, string stack, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
                _errors.Add(type + ": " + msg + (string.IsNullOrEmpty(stack) ? "" : " @ " + stack.Split('\n')[0]));
        }

        void Check(string name, bool pass, string detail = "")
        {
            if (!pass) _failures++;
            string line = (pass ? "PASS" : "FAIL") + " | " + name + (string.IsNullOrEmpty(detail) ? "" : " | " + detail);
            _checks.Add(line);
            Debug.Log("[AutoTest] " + line);
        }

        void Metric(string name, string value)
        {
            _metrics.Add(name + " = " + value);
            Debug.Log("[AutoTest] METRIC " + name + " = " + value);
        }

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, name + ".png"));
            yield return null;
            yield return new WaitForSecondsRealtime(0.25f);
        }

        IEnumerator Wait(float s) { yield return new WaitForSeconds(s); }

        IEnumerator Start()
        {
            _boot = GameBootstrap.Instance;
            while (_boot == null || !_boot.WorldReady) { _boot = GameBootstrap.Instance; yield return null; }
            _s = _boot.Session;
            _in = InputAdapter.Instance;
            _dir = GameBootstrap.Arg("-shotdir") ?? Path.Combine(Application.persistentDataPath, "autotest");
            Directory.CreateDirectory(_dir);
            float t0 = Time.realtimeSinceStartup;

            _boot.ShowTitle();
            yield return Wait(3f);
            yield return Shot("01_title");

            yield return _boot.NewGameFlow();
            yield return Wait(1f);
            _boot.Starter.Select(System.Array.IndexOf(GameData.StarterElements, ElementId.Forest));
            yield return Wait(1.4f);
            yield return Shot("02_starter_select");
            Check("Starter select offers all eight elements", GameData.StarterElements.Length == 8 && GameData.Dragons.Count == 8);
            Check("Starter screen shows the eight eggs, not the dragons (they appear when an egg hatches)", _boot.Starter.EggCount == 8 && _boot.Starter.DragonCount == 0,
                $"{_boot.Starter.EggCount} eggs, {_boot.Starter.DragonCount} dragons");

            yield return HatchingTest();
            yield return Wait(2.5f);
            yield return Shot("03_spawn_hud");
            Check("Session started", _s.Running && _s.Player != null && _s.Dragon != null);
            Check("First quest active (talk to mentor)", _s.Quests.Get("q_welcome").State == QuestState.Active);
            Check("Spawn is safe (no creature engaged at spawn)", !AnyEngaged());

            _s.Sim.Damaged += e => _damageEvents++;
            _s.Sim.ProjectileSpawned += p => _projectiles++;
            _s.Sim.TelegraphStarted += (c, a, p, r, d) => _telegraphs++;
            GameEvents.EnemyCalmed += id => _calmed++;

            if (ArtOnly) { yield return ArtTour(); yield return Finish(t0); yield break; }

            yield return MovementTest();
            yield return ScaleTest();
            yield return BipedAutoRig(false);
            yield return OcclusionTest();
            yield return DialogueAndQuestTest();
            yield return GatherTest();
            yield return TurnInAndFeedTest();
            yield return CombatTest();
            yield return ResearchRankMapTest();
            yield return IsleTests();
            yield return ExtraSteps();
            yield return FaintTest();
            yield return SaveLoadTest();
            yield return PerformanceSample();
            yield return Finish(t0);
        }

        /// <summary>
        /// Hatching scene: the real flow from the starter screen. First answer "Not yet, little one" (must return to
        /// the starter choice with no session started), then choose the same dragon again, skip the reunion and
        /// accept (must start the session).
        /// </summary>
        IEnumerator HatchingTest()
        {
            var h = _boot.Hatching;
            _boot.Starter.Confirm();
            float t = 0f;
            while (!(h.Phase == HatchingScene.Stage.Cracking && h.CrackProgress > 0.45f) && t < 20f) { t += Time.deltaTime; yield return null; }
            yield return Shot("02b_hatch_crack");
            Check("Egg floats, wobbles and cracks (glowing cracks spread)", h.CrackProgress > 0.45f, "crack=" + h.CrackProgress.ToString("0.00"));
            t = 0f;
            while (h.Phase != HatchingScene.Stage.Hatched && t < 20f) { t += Time.deltaTime; yield return null; }
            yield return Wait(0.35f);
            yield return Shot("02c_hatch_burst");
            Check("Shell breaks into irregular pieces (not 8 equal slices)", h.ShellPieces >= 6 && h.ShellPieces != 8, "pieces=" + h.ShellPieces);
            Metric("hatch_shell_pieces", h.ShellPieces.ToString());
            Check("Newborn dragon appears in the nest", h.Hatchling != null && h.Hatchling.gameObject.activeInHierarchy);
            t = 0f;
            while (!(h.Phase == HatchingScene.Stage.Asking && h.ChoicesShown == 2) && t < 20f) { t += Time.deltaTime; yield return null; }
            yield return Wait(0.6f);
            yield return Shot("02d_hatch_question");
            Check("Hatchling asks to be your companion (accept / not yet)", h.ChoicesShown == 2 && !string.IsNullOrEmpty(h.CurrentLine), h.CurrentLine);

            h.Choose(1);
            yield return Wait(1.6f);
            yield return Shot("02e_hatch_not_yet");
            t = 0f;
            while (!_boot.Starter.IsOpen && t < 12f) { t += Time.deltaTime; yield return null; }
            Check("'Not yet, little one' returns to the starter choice; no game started", _boot.Starter.IsOpen && !_s.Running && h.Accepted == false);

            yield return Wait(0.8f);
            _boot.Starter.Confirm();
            t = 0f;
            while (!h.IsPlaying && t < 5f) { t += Time.deltaTime; yield return null; }
            h.Skip();
            t = 0f;
            while (!(h.Phase == HatchingScene.Stage.Asking && h.ChoicesShown == 2) && t < 15f) { t += Time.deltaTime; yield return null; }
            Check("The waiting hatchling greets you when you come back", h.CurrentLine.StartsWith(GameData.Hatching.returnLine), h.CurrentLine);
            h.Choose(0);
            t = 0f;
            while (!_s.Running && t < 15f) { t += Time.deltaTime; yield return null; }
            Check("Accepting bonds the dragon and starts the adventure", _s.Running && h.Accepted == true && _s.StarterElement == ElementId.Forest);
        }

        /// <summary>Art review screenshots around the slice, plus the "trees never hide characters" check.</summary>
        /// <summary>Close-up turnaround of the dragon models (front, three-quarter, side, back), like a character sheet.</summary>
        IEnumerator DragonTurnaround()
        {
            Teleport(new Vector3(0, 0, -6f), 0f);
            _boot.Ui.SetGameplayVisible(false);
            Vector3 p = IslandBuilder.OnGround(MotherIslandLayout.OverlookCenter + new Vector3(0, 0, 2.6f));
            foreach (var el in new[] { ElementId.Forest, ElementId.Fire, ElementId.Ice })
            {
                var d = DragonFactory.Create(el, "Turnaround_" + el);
                d.transform.position = p;
                d.transform.rotation = Quaternion.identity;
                float[] yaws = el == ElementId.Forest ? new[] { 180f, 140f, 90f, 0f } : new[] { 150f };
                foreach (float yaw in yaws)
                {
                    _s.Cam.SetOverride(p + Vector3.up * 0.3f, 2.5f, 9f, yaw);
                    _s.Cam.SnapTo(p + Vector3.up * 0.3f);
                    yield return null;
                    d.LookPoint = yaw == 0f ? (Vector3?)null : _s.Cam.Camera.transform.position;
                    yield return Wait(0.7f);
                    yield return Shot("20_dragon_" + el + "_" + (int)yaw);
                }
                if (el == ElementId.Forest) yield return WalkShot(d, "21_walk_procedural");
                Object.Destroy(d.gameObject);
            }

            // Image-to-3D pipeline check with a stand-in: bake the procedural dragon into one plain mesh (like a
            // generated model), auto-fit the skeleton and skin it, then look at it standing and walking.
            var source = DragonFactory.Create(ElementId.Forest, "BakeSource");
            var baked = BakeToMesh(source.gameObject);
            Object.Destroy(source.gameObject);
            var fitted = DragonModelImport.CreateFromMesh(baked, null, ElementId.Forest, "AutoRigTest");
            Check("Auto-rig fits a skeleton to a plain mesh (4 legs, 6 tail joints, 2 wings)",
                fitted != null && fitted.Legs.Length == 4 && fitted.Tail.Length == 6 && fitted.Wings.Length == 2);
            fitted.transform.position = p;
            foreach (float yaw in new[] { 140f, 90f })
            {
                _s.Cam.SetOverride(p + Vector3.up * 0.3f, 2.5f, 9f, yaw);
                _s.Cam.SnapTo(p + Vector3.up * 0.3f);
                yield return Wait(0.6f);
                yield return Shot("22_autorig_" + (int)yaw);
            }
            yield return WalkShot(fitted, "23_walk_autorig");
            Object.Destroy(fitted.gameObject);
            _s.Cam.ClearOverride();
            _boot.Ui.SetGameplayVisible(true);
        }

        /// <summary>Walks a dragon sideways past the camera with its real gait and captures it mid-stride.</summary>
        IEnumerator WalkShot(DragonRig d, string shot)
        {
            Vector3 start = d.transform.position + new Vector3(-1.2f, 0, 0);
            d.transform.position = start;
            d.transform.rotation = Quaternion.LookRotation(Vector3.right);
            d.LookPoint = null;
            float t = 0f;
            while (t < 1.25f)
            {
                t += Time.deltaTime;
                d.Velocity = Vector3.right * 1.6f;
                d.transform.position = IslandBuilder.OnGround(start + Vector3.right * 1.6f * t);
                _s.Cam.SetOverride(d.transform.position + Vector3.up * 0.3f, 2.4f, 8f, 180f);
                _s.Cam.SnapTo(d.transform.position + Vector3.up * 0.3f);
                yield return null;
            }
            yield return Shot(shot);
            d.Velocity = Vector3.zero;
        }

        /// <summary>
        /// Image-to-3D pipeline check for people, with a stand-in: the procedural tamer in an A-pose, without the staff
        /// and cape (like a generated model), baked into one plain mesh. The fitter must find the feet, hands and head
        /// and land its joints near the real procedural skeleton; the result keeps the 1.6 u baseline and gets the
        /// procedural staff and cape. With `shots`, it is also captured standing and walking next to the procedural one.
        /// </summary>
        IEnumerator BipedAutoRig(bool shots)
        {
            var src = HumanoidFactory.CreateProcedural("BipedBakeSource", Outfit.Tamer);
            src.enabled = false;
            for (int i = 0; i < 2; i++) src.Arms[i].localRotation = Quaternion.Euler(0, 0, i == 0 ? 45f : -45f);
            float procH = ModelHeight(src.Model, "Staff");
            Vector3[] truth =
            {
                src.Legs[0].position, src.Legs[1].position, src.Shins[0].position, src.Shins[1].position,
                src.Arms[0].position, src.Arms[1].position,
                src.Forearms[0].TransformPoint(0, -0.25f, 0), src.Forearms[1].TransformPoint(0, -0.25f, 0), src.Head.position
            };
            string[] names = { "hip L", "hip R", "knee L", "knee R", "shoulder L", "shoulder R", "hand L", "hand R", "head" };
            var baked = BakeToMesh(src.gameObject, "Staff", "Cape");
            Object.Destroy(src.gameObject);
            var rig = HumanoidModelImport.CreateFromMesh(baked, null, Outfit.Tamer, "BipedAutoRig", out var fit);
            Check("Biped auto-rig finds both feet, both hands and the head on a plain A-pose mesh", fit.AllFound, fit.Summary);
            Vector3[] got = { fit.Thigh[0], fit.Thigh[1], fit.Knee[0], fit.Knee[1], fit.Shoulder[0], fit.Shoulder[1], fit.Hand[0], fit.Hand[1], fit.HeadPivot };
            float worst = 0f; string worstName = "";
            for (int i = 0; i < truth.Length; i++)
            {
                float e = (fit.Normalize.MultiplyPoint3x4(truth[i]) - got[i]).magnitude;
                if (e > worst) { worst = e; worstName = names[i]; }
            }
            Metric("biped_autorig_worst_joint_cm", (worst * 100f).ToString("0.0"));
            Check("Biped auto-rig joints land near the procedural skeleton (within 8 cm)", worst < 0.08f, $"worst {worstName} {worst * 100f:0.0} cm");
            float fitH = ModelHeight(rig.Model, "Staff");
            Metric("biped_autorig_height_units", fitH.ToString("0.00") + " (procedural " + procH.ToString("0.00") + ")");
            Check("Auto-rigged tamer keeps the 1.6 u height baseline", fitH > 1.5f && fitH < 1.8f && Mathf.Abs(fitH - procH) < 0.05f, $"{fitH:0.00} u, procedural {procH:0.00} u");
            Check("Procedural staff and cape attach to the fitted rig",
                rig.Staff != null && rig.StaffGem != null && rig.Staff.parent == rig.Forearms[1] && rig.Cape != null && rig.Cape.parent == rig.Torso);
            if (!shots) { Object.Destroy(rig.gameObject); yield break; }

            Teleport(new Vector3(0, 0, -6f), 0f);
            _boot.Ui.SetGameplayVisible(false);
            Vector3 p = IslandBuilder.OnGround(MotherIslandLayout.OverlookCenter + new Vector3(0, 0, 2.6f));
            rig.transform.SetPositionAndRotation(p, Quaternion.identity);
            foreach (float yaw in new[] { 160f, 90f, 20f })
            {
                _s.Cam.SetOverride(p + Vector3.up * 0.85f, 3.6f, 8f, yaw);
                _s.Cam.SnapTo(p + Vector3.up * 0.85f);
                yield return null;
                rig.LookPoint = _s.Cam.Camera.transform.position;
                yield return Wait(0.7f);
                yield return Shot("24_biped_autorig_" + (int)yaw);
            }
            // Side by side with the procedural figure (procedural on the left of the picture).
            var proc = HumanoidFactory.CreateProcedural("BipedCompare", Outfit.Tamer);
            proc.transform.SetPositionAndRotation(IslandBuilder.OnGround(p + new Vector3(0.6f, 0, 0)), Quaternion.identity);
            rig.transform.position = IslandBuilder.OnGround(p + new Vector3(-0.6f, 0, 0));
            _s.Cam.SetOverride(p + Vector3.up * 0.85f, 4.4f, 8f, 165f);
            _s.Cam.SnapTo(p + Vector3.up * 0.85f);
            yield return null;
            rig.LookPoint = proc.LookPoint = _s.Cam.Camera.transform.position;
            yield return Wait(0.7f);
            yield return Shot("25_biped_compare");
            // Walking: the procedural figure first for reference, then the fitted one walking and running.
            rig.gameObject.SetActive(false);
            proc.transform.position = p;
            yield return WalkShot(proc, "26b_biped_walk_procedural", 1.8f);
            Object.Destroy(proc.gameObject);
            rig.gameObject.SetActive(true);
            rig.transform.position = p;
            yield return WalkShot(rig, "26_biped_walk_autorig", 1.8f);
            rig.transform.position = p;
            yield return WalkShot(rig, "27_biped_run_autorig", 4.6f);
            Object.Destroy(rig.gameObject);
            _s.Cam.ClearOverride();
            _boot.Ui.SetGameplayVisible(true);
        }

        /// <summary>Walks (or runs) a person sideways past the camera with its real stride-locked gait and captures it mid-stride.</summary>
        IEnumerator WalkShot(HumanoidRig r, string shot, float speed)
        {
            float time = speed > 3f ? 0.9f : 1.25f;
            Vector3 start = r.transform.position - Vector3.right * speed * time * 0.5f;
            r.transform.SetPositionAndRotation(start, Quaternion.LookRotation(Vector3.right));
            r.LookPoint = null;
            float t = 0f;
            while (t < time)
            {
                t += Time.deltaTime;
                r.Velocity = Vector3.right * speed;
                r.transform.position = IslandBuilder.OnGround(start + Vector3.right * speed * t);
                _s.Cam.SetOverride(r.transform.position + Vector3.up * 0.85f, 3.8f, 8f, 180f);
                _s.Cam.SnapTo(r.transform.position + Vector3.up * 0.85f);
                yield return null;
            }
            yield return Shot(shot);
            r.Velocity = Vector3.zero;
            r.transform.rotation = Quaternion.identity;
        }

        /// <summary>Merges every renderer under a root (baking skinned meshes) into one vertex-coloured mesh, leaving out
        /// anything under a node named in `skipUnder`.</summary>
        static Mesh BakeToMesh(GameObject root, params string[] skipUnder)
        {
            var parts = new List<CombineInstance>();
            var inv = root.transform.worldToLocalMatrix;
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer || r.name == "BlobShadow") continue;
                bool skip = false;
                for (var t = r.transform; t != null && t != root.transform && !skip; t = t.parent) skip = System.Array.IndexOf(skipUnder, t.name) >= 0;
                if (skip) continue;
                Mesh m = null;
                Matrix4x4 xf = inv * r.transform.localToWorldMatrix;
                if (r is SkinnedMeshRenderer smr) { m = new Mesh(); smr.BakeMesh(m, true); xf = inv * Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one); }
                else if (r.TryGetComponent<MeshFilter>(out var mf)) m = mf.sharedMesh;
                if (m == null) continue;
                parts.Add(new CombineInstance { mesh = m, transform = xf });
            }
            var o = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            o.CombineMeshes(parts.ToArray(), true, true);
            return o;
        }

        IEnumerator ArtTour()
        {
            _in.Scripted = true;
            yield return DragonTurnaround();
            yield return BipedAutoRig(true);
            var stops = new (string name, Vector3 pos, float yaw)[]
            {
                ("04_art_plaza_north", new Vector3(0f, 0, 6.5f), 0f),
                ("05_art_academy", new Vector3(0f, 0, 15.5f), 0f),
                ("06_art_glade", MotherIslandLayout.GladeCenter + new Vector3(3f, 0, -5.5f), 270f),
                ("07_art_shop", MotherIslandLayout.ShopPos + new Vector3(-5f, 0, -1.5f), 90f),
                ("08_art_overlook", MotherIslandLayout.OverlookCenter + new Vector3(0, 0, 4.2f), 180f),
            };
            foreach (var stop in stops)
            {
                Teleport(stop.pos, stop.yaw);
                yield return Wait(1.6f);
                yield return Shot(stop.name);
            }
            yield return OcclusionTest();
            _in.Scripted = false;
        }

        /// <summary>Puts the player right behind a big tree (as seen from the camera) and checks the reveal is active.</summary>
        IEnumerator OcclusionTest()
        {
            Transform best = null;
            float bestScore = float.MaxValue;
            foreach (var col in Object.FindObjectsByType<CapsuleCollider>(FindObjectsSortMode.None))
            {
                if (col.gameObject.name != "Tree" || col.transform.localScale.x < 0.95f) continue;
                Vector3 p = col.transform.position + new Vector3(0, 0, 1.3f);
                if (!IslandBuilder.InsideIsland(p, 4f)) continue;
                if (!UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, 0.6f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                float score = (p - _s.Player.transform.position).sqrMagnitude;
                if (score < bestScore) { bestScore = score; best = col.transform; }
            }
            if (best == null) { Check("Trees fade when they hide the player", false, "no suitable tree found"); yield break; }
            Teleport(best.position + new Vector3(0, 0, 1.3f), 0f);
            yield return Wait(1.2f);
            yield return Shot("09_art_occlusion");
            Check("Trees fade when they hide the player (see-through reveal active)", OcclusionReveal.ActiveCount >= 1, "revealed=" + OcclusionReveal.ActiveCount);
        }

        bool AnyEngaged()
        {
            foreach (var e in _s.Enemies) if (e != null && e.Engaged) return true;
            return false;
        }

        void Teleport(Vector3 p, float yaw)
        {
            _s.Player.Teleport(IslandBuilder.OnGround(p), yaw);
            _s.Cam.SnapTo(_s.Player.transform.position);
            _s.Dragon.RecoverToPlayer(false);
        }

        IEnumerator FinishDialogues(int maxSteps = 60)
        {
            int steps = 0;
            while (_s.Dialogue.Active && steps++ < maxSteps)
            {
                if (_s.Dialogue.ShowingChoices) _s.Dialogue.Choose(0);
                else { _in.ScriptedCommands.Advance = true; }
                yield return Wait(0.18f);
            }
        }

        // ------------------------------------------------------------------ tests

        IEnumerator MovementTest()
        {
            _in.Scripted = true;
            var dirs = new[] { new Vector2(0, 1), new Vector2(1, 1).normalized, new Vector2(1, 0), new Vector2(1, -1).normalized, new Vector2(0, -1), new Vector2(-1, -1).normalized, new Vector2(-1, 0), new Vector2(-1, 1).normalized };
            int good = 0;
            float dragonPhaseStart = _s.Dragon.Rig.GaitPhase, dragonDistStart = _s.Dragon.Rig.DistanceTravelled;
            float playerPhaseStart = _s.Player.Rig.GaitPhase, playerDistStart = _s.Player.DistanceMoved;
            float maxDragonDist = 0f;
            float walkBlendSum = 0f; int walkSamples = 0;
            for (int i = 0; i < dirs.Length; i++)
            {
                Teleport(MotherIslandLayout.ScaleChartPos, 0f);   // open clearing, no obstacles within ~6 m
                yield return Wait(0.3f);
                Vector3 start = _s.Player.transform.position;
                _in.ScriptedCommands.Move = dirs[i];
                for (float t = 0; t < 0.85f; t += Time.deltaTime)
                {
                    maxDragonDist = Mathf.Max(maxDragonDist, Vector3.Distance(_s.Dragon.transform.position, _s.Player.transform.position));
                    if (t > 0.4f) { walkBlendSum += _s.Player.Rig.WalkBlend; walkSamples++; }
                    if (i == 2 && t > 0.6f && t < 0.7f) yield return Shot("04_walking");
                    yield return null;
                }
                _in.ScriptedCommands.Move = Vector2.zero;
                Vector3 moved = _s.Player.transform.position - start; moved.y = 0;
                Vector3 expected = new Vector3(dirs[i].x, 0, dirs[i].y);
                if (moved.magnitude > 2.2f && Vector3.Dot(moved.normalized, expected) > 0.9f) good++;
            }
            Check("8-direction movement follows input (camera-relative)", good == 8, good + "/8 directions");
            Check("Player walk animation active while moving", walkSamples > 0 && walkBlendSum / walkSamples > 0.8f, "avg walk blend " + (walkSamples > 0 ? (walkBlendSum / walkSamples).ToString("0.00") : "n/a"));
            float pDist = _s.Player.DistanceMoved - playerDistStart;
            float pCycles = _s.Player.Rig.GaitPhase - playerPhaseStart;
            Check("Player gait is stride-locked (legs cycle with distance)", pCycles > pDist / 2.6f && pCycles < pDist / 0.9f, $"{pCycles:0.0} cycles over {pDist:0.0} m");
            yield return Wait(2.2f);
            float dDist = _s.Dragon.Rig.DistanceTravelled - dragonDistStart;
            float dCycles = _s.Dragon.Rig.GaitPhase - dragonPhaseStart;
            Check("Dragon walks with real leg cycles (no sliding)", dDist > 5f && dCycles > dDist / 0.7f && dCycles < dDist / 0.3f, $"{dCycles:0.0} gait cycles over {dDist:0.0} m");
            float finalGap = Vector3.Distance(_s.Dragon.transform.position, _s.Player.transform.position);
            Check("Dragon follows and stops at a comfortable distance", finalGap > 0.6f && finalGap < 3.6f, $"stopped {finalGap:0.00} m away (max during run {maxDragonDist:0.0} m)");
            Metric("dragon_follow_max_distance_m", maxDragonDist.ToString("0.00"));
        }

        IEnumerator ScaleTest()
        {
            float playerH = ModelHeight(_s.Player.Rig.Model, "Staff");
            float dragonH = ModelHeight(_s.Dragon.Rig.Model, null);
            Metric("player_height_units", playerH.ToString("0.00"));
            Metric("dragon_height_units", dragonH.ToString("0.00"));
            Check("Player height ≈ 1.6 units", playerH > 1.5f && playerH < 1.8f, playerH.ToString("0.00"));
            Check("Baby dragon height ≈ 0.6 units", dragonH > 0.5f && dragonH < 0.75f, dragonH.ToString("0.00"));
            Check("Door height = 2.2 units", Mathf.Approximately(BuildingFactory.DoorHeight, 2.2f));
            // Lineup screenshot: player + dragon + door + tree + road in one view.
            Teleport(_s.Island.Academy.DoorPosition + new Vector3(-1.2f, 0, 0.8f), 180f);
            _s.Cam.SetOverride(_s.Island.Academy.DoorPosition + new Vector3(0, 1.4f, 1.5f), 11f, 22f, 0f);
            yield return Wait(1.5f);
            yield return Shot("05_scale_lineup");
            _s.Cam.ClearOverride();
        }

        static float ModelHeight(Transform model, string exclude)
        {
            float min = float.MaxValue, max = float.MinValue;
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
                if (exclude != null && r.transform.GetComponentInParent<Transform>().name.Contains(exclude)) continue;
                bool skip = false;
                for (var t = r.transform; t != null && t != model; t = t.parent) if (exclude != null && t.name.Contains(exclude)) skip = true;
                if (skip) continue;
                if (r is SkinnedMeshRenderer smr)
                {
                    // Skinned bounds are padded for animation: measure the posed mesh itself.
                    var baked = new Mesh();
                    smr.BakeMesh(baked, true);
                    foreach (var p in baked.vertices)
                    {
                        float y = (smr.transform.position + smr.transform.rotation * p).y;
                        min = Mathf.Min(min, y);
                        max = Mathf.Max(max, y);
                    }
                    Object.Destroy(baked);
                    continue;
                }
                min = Mathf.Min(min, r.bounds.min.y);
                max = Mathf.Max(max, r.bounds.max.y);
            }
            return max - min;
        }

        IEnumerator DialogueAndQuestTest()
        {
            var mentor = _s.Npcs["mentor"];
            Teleport(mentor.transform.position + new Vector3(-0.6f, 0, -1.6f), 20f);
            yield return Wait(0.8f);
            _in.ScriptedCommands.Interact = true;
            yield return Wait(1.6f);
            Check("Talking to the mentor opens dialogue", _s.Dialogue.Active);
            yield return Shot("06_dialogue");
            yield return FinishDialogues();
            yield return Wait(0.5f);
            yield return FinishDialogues();
            Check("Welcome quest completed via dialogue choice", _s.Quests.Get("q_welcome").State == QuestState.Completed);
            Check("Next quest (gather Sunpetals) started", _s.Quests.Get("q_petals").State == QuestState.Active);
            Check("Quest reward item added (non-stackable letter)", _s.Ring.Count("academy_letter") == 1);
        }

        IEnumerator GatherTest()
        {
            int gathered = 0;
            foreach (var node in _s.Gatherables)
            {
                if (node.ItemId != "sunpetal" || gathered >= 3) continue;
                Vector3 p = node.transform.position;
                Teleport(p + new Vector3(0.9f, 0, -0.9f), -45f);
                yield return Wait(0.5f);
                _in.ScriptedCommands.Interact = true;
                yield return Wait(1.3f);
                gathered++;
            }
            Check("Gathering adds Sunpetal Flowers to the Storage Ring", _s.Ring.Count("sunpetal") >= 3, "sunpetal x" + _s.Ring.Count("sunpetal"));
            Check("Gather quest ready to turn in", _s.Quests.Get("q_petals").State == QuestState.ReadyToTurnIn);
            _boot.Ui.Panels.Open(PanelId.Ring);
            yield return Wait(0.8f);
            yield return Shot("07_storage_ring");
            _boot.Ui.Panels.CloseAll();
        }

        IEnumerator TurnInAndFeedTest()
        {
            var mentor = _s.Npcs["mentor"];
            Teleport(mentor.transform.position + new Vector3(-0.6f, 0, -1.6f), 20f);
            yield return Wait(0.6f);
            _in.ScriptedCommands.Interact = true;
            yield return Wait(0.6f);
            yield return FinishDialogues();
            Check("Turn-in completes the gather quest", _s.Quests.Get("q_petals").State == QuestState.Completed);
            Check("Reward treats received", _s.Ring.Count("dragon_treat") >= 3, "treats x" + _s.Ring.Count("dragon_treat"));
            float bond = _s.Bond;
            _s.Dragon.RecoverToPlayer(false);
            yield return Wait(0.6f);
            _in.ScriptedCommands.PetDragon = true;
            yield return Wait(1.2f);
            yield return FinishDialogues();
            Check("Feeding the dragon completes the bond quest", _s.Quests.Get("q_bond").State == QuestState.Completed);
            Check("Bond increased", _s.Bond > bond, $"{bond:0} → {_s.Bond:0}");
            Check("Combat quest started", _s.Quests.Get("q_shroom").State == QuestState.Active);
        }

        IEnumerator CombatTest()
        {
            int xp0 = _s.Progress.Xp, wins0 = _s.Progress.SameRankWins;
            int calmed0 = _calmed;
            int playerHits = 0;
            _s.Sim.Damaged += e => { if (e.Target == _s.PlayerC || e.Target == _s.DragonC) playerHits++; };
            Vector3 home = MotherIslandLayout.ShroomlingHomes[0];
            Teleport(home + new Vector3(5.5f, 0, -3.5f), -60f);
            yield return Wait(1.2f);
            float t = 0f, nextSkill = 0f, nextBolt = 0f;
            bool tookSkillShot = false;
            while (_calmed - calmed0 < 3 && t < 120f)
            {
                t += Time.deltaTime;
                if (_s.Target == null || !_s.Target.Alive) _in.ScriptedCommands.TargetNext = true;
                var target = _s.Target;
                Vector2 move = Vector2.zero;
                if (target != null)
                {
                    Vector3 to = target.Position - _s.Player.transform.position; to.y = 0;
                    float d = to.magnitude;
                    // Step out of an incoming telegraph, otherwise keep spell range.
                    bool danger = false;
                    foreach (var e in _s.Enemies)
                        if (e != null && e.Combatant != null && e.Combatant.Casting != null && Vector3.Distance(e.transform.position, _s.Player.transform.position) < 3.0f) danger = true;
                    if (danger) move = new Vector2(-to.x, -to.z).normalized;
                    else if (d > 7.5f) move = new Vector2(to.x, to.z).normalized;
                    if (danger && !_shotCombat && _telegraphs > 0) { _shotCombat = true; StartCoroutine(Shot("08_combat_telegraph")); }
                }
                else if (t > 4f)
                {
                    // Walk towards the glade centre to find creatures.
                    Vector3 to = MotherIslandLayout.GladeCenter - _s.Player.transform.position;
                    move = new Vector2(to.x, to.z).normalized;
                }
                _in.ScriptedCommands.Move = move;
                if (target != null && t > nextSkill) { _in.ScriptedCommands.DragonSkill = true; nextSkill = t + 1.0f; }
                if (target != null && t > nextBolt) { _in.ScriptedCommands.SparkBolt = true; nextBolt = t + 1.3f; }
                if (_s.PlayerC.HpFraction < 0.5f) _in.ScriptedCommands.HealingBloom = true;
                if (!tookSkillShot && _projectiles > 2 && target != null) { tookSkillShot = true; StartCoroutine(Shot("09_combat_skills")); }
                yield return null;
            }
            _in.ScriptedCommands.Move = Vector2.zero;
            Metric("combat_seconds_for_3_calms", t.ToString("0.0"));
            Check("Three Shroomlings calmed in real-time combat", _calmed - calmed0 >= 3, (_calmed - calmed0) + " calmed in " + t.ToString("0") + "s");
            Check("Combat dealt real damage events", _damageEvents > 5, _damageEvents + " damage events");
            Check("Dragon skill / spell projectiles simulated", _projectiles > 2, _projectiles + " projectiles");
            Check("Enemy attacks were telegraphed", _telegraphs > 0, _telegraphs + " telegraphs");
            Check("XP awarded for victories", _s.Progress.Xp - xp0 >= 75, "+" + (_s.Progress.Xp - xp0) + " XP");
            Check("Same-rank wins counted", _s.Progress.SameRankWins - wins0 >= 3, _s.Progress.SameRankWins + "/" + _s.Progress.WinsRequired);
            // Drops are random (Glowcap 85%, Dewleaf 30% per Shroomling); either one counts.
            Check("Creature drops collected", _s.Ring.Count("glowcap") > 0 || _s.Ring.Count("dewleaf") > 0, "glowcap x" + _s.Ring.Count("glowcap") + ", dewleaf x" + _s.Ring.Count("dewleaf"));
            Metric("player_side_hits_taken", playerHits.ToString());
            yield return Wait(1.5f);
            yield return Shot("10_after_battle");
            Check("Combat quest ready to turn in", _s.Quests.Get("q_shroom").State == QuestState.ReadyToTurnIn);
            var mentor = _s.Npcs["mentor"];
            Teleport(mentor.transform.position + new Vector3(-0.6f, 0, -1.6f), 20f);
            yield return Wait(0.6f);
            _in.ScriptedCommands.Interact = true;
            yield return Wait(0.6f);
            yield return FinishDialogues();
            Check("Academy quest started after combat turn-in", _s.Quests.Get("q_academy").State == QuestState.Active);
        }

        IEnumerator ResearchRankMapTest()
        {
            // Gather research materials.
            foreach (var node in _s.Gatherables)
            {
                if (node.ItemId == "sunpetal") continue;
                if (node.ItemId == "dewleaf" && _s.Ring.Count("dewleaf") >= 2) continue;
                if (node.ItemId == "verdant_shard" && _s.Ring.Count("verdant_shard") >= 1) continue;
                Teleport(node.transform.position + new Vector3(0.9f, 0, -0.9f), -45f);
                yield return Wait(0.4f);
                _in.ScriptedCommands.Interact = true;
                yield return Wait(1.2f);
            }
            Teleport(_s.Island.Academy.DoorPosition + new Vector3(0, 0, -0.5f), 0f);
            yield return Wait(0.6f);
            _in.ScriptedCommands.Interact = true;   // the Academy door opens the Academy panel
            yield return Wait(1f);
            Check("Academy door opens the Academy", _boot.Ui.Panels.Current == PanelId.Academy);
            yield return Shot("11_academy");
            bool researched = _s.TryResearch("forest_basics");
            _boot.Ui.Panels.CloseAll();
            yield return Wait(0.5f);
            yield return FinishDialogues();
            Check("Research completes with materials", researched && _s.Progress.HasResearch("forest_basics"));
            _boot.Ui.Panels.Open(PanelId.Rank);
            yield return Wait(1f);
            yield return Shot("12_rank_progress");
            _boot.Ui.Panels.CloseAll();
            yield return Wait(0.4f);
            yield return FinishDialogues();
            Check("Rank panel visit completes the final tutorial quest", _s.Quests.Get("q_rank").State == QuestState.Completed);
            Check("Promotion to E blocked until the Elder Root Guardian is calmed", !_s.Progress.CanPromote(_s.Ring));
            _boot.Ui.Panels.Open(PanelId.Map);
            yield return Wait(1.2f);
            yield return Shot("13_map");
            _boot.Ui.Panels.CloseAll();
            _boot.Ui.Panels.Open(PanelId.Shop);
            yield return Wait(0.8f);
            yield return Shot("14_shop");
            _boot.Ui.Panels.CloseAll();
        }

        IEnumerator FaintTest()
        {
            Teleport(MotherIslandLayout.GladeCenter + new Vector3(4f, 0, -6f), 0f);
            yield return Wait(0.5f);
            EnemyController any = null;
            foreach (var e in _s.Enemies) if (e != null && e.Combatant != null && e.Combatant.Alive) { any = e; break; }
            if (any != null)
            {
                _s.PlayerC.Hp = 1;
                _s.Sim.ApplyDamage(any.Combatant, _s.PlayerC, GameData.Ability("spore_puff"));
                yield return Wait(5f);
                float distSpawn = Vector3.Distance(_s.Player.transform.position, IslandBuilder.OnGround(MotherIslandLayout.Spawn));
                Check("Gentle defeat: faint → respawn at the fountain with full health", distSpawn < 1.5f && _s.PlayerC.Hp == _s.PlayerC.MaxHp && !_s.Fainting, $"{distSpawn:0.0} m from spawn, HP {_s.PlayerC.Hp}");
            }
            else Check("Gentle defeat test had a creature available", false);
        }

        IEnumerator SaveLoadTest()
        {
            bool saved = _s.SaveNow();
            var before = _s.BuildSave();
            var loaded = _s.Saves.Load();
            Check("Save file written", saved && loaded != null, _s.Saves.SavePath);
            if (loaded == null) yield break;
            _s.Continue(loaded);
            _boot.Ui.SetGameplayVisible(true);
            yield return Wait(1.5f);
            var after = _s.BuildSave();
            bool same = before.rank == after.rank && before.xp == after.xp && before.sameRankWins == after.sameRankWins &&
                        before.coins == after.coins && before.ring.Count == after.ring.Count && Mathf.Approximately(before.bond, after.bond);
            for (int i = 0; i < before.quests.Count && same; i++) same &= before.quests[i].state == after.quests[i].state;
            Check("Save → load round trip restores progress, ring, quests", same, $"xp {before.xp}/{after.xp}, ring stacks {before.ring.Count}/{after.ring.Count}");
            Check("Version field written", loaded.version == SaveData.CurrentVersion);
        }

        IEnumerator PerformanceSample()
        {
            Teleport(MotherIslandLayout.Spawn, 0f);
            _s.Cam.ClearOverride();
            yield return Wait(1f);
            float sum = 0; int n = 0; float worst = 0;
            for (float t = 0; t < 4f; t += Time.unscaledDeltaTime)
            {
                sum += Time.unscaledDeltaTime; n++;
                worst = Mathf.Max(worst, Time.unscaledDeltaTime);
                _in.ScriptedCommands.Move = new Vector2(Mathf.Sin(t), Mathf.Cos(t));
                yield return null;
            }
            _in.ScriptedCommands.Move = Vector2.zero;
            float avg = sum / Mathf.Max(1, n);
            Metric("avg_fps_plaza", (1f / avg).ToString("0"));
            Metric("worst_frame_ms_plaza", (worst * 1000f).ToString("0.0"));
            Metric("gpu", SystemInfo.graphicsDeviceName);
            Metric("resolution", Screen.width + "x" + Screen.height);
            yield return Shot("15_final_overview");
        }

        IEnumerator Finish(float t0)
        {
            Check("No runtime errors or exceptions logged", _errors.Count == 0, _errors.Count > 0 ? _errors[0] : "");
            Metric("test_duration_s", (Time.realtimeSinceStartup - t0).ToString("0"));
            var sb = new StringBuilder();
            sb.Append("{\n  \"passed\": ").Append(_failures == 0 ? "true" : "false").Append(",\n  \"failures\": ").Append(_failures).Append(",\n  \"checks\": [\n");
            for (int i = 0; i < _checks.Count; i++) sb.Append("    \"").Append(Esc(_checks[i])).Append(i < _checks.Count - 1 ? "\",\n" : "\"\n");
            sb.Append("  ],\n  \"metrics\": [\n");
            for (int i = 0; i < _metrics.Count; i++) sb.Append("    \"").Append(Esc(_metrics[i])).Append(i < _metrics.Count - 1 ? "\",\n" : "\"\n");
            sb.Append("  ],\n  \"errors\": [\n");
            for (int i = 0; i < _errors.Count && i < 30; i++) sb.Append("    \"").Append(Esc(_errors[i])).Append(i < Mathf.Min(_errors.Count, 30) - 1 ? "\",\n" : "\"\n");
            sb.Append("  ]\n}\n");
            File.WriteAllText(Path.Combine(_dir, "autotest_report.json"), sb.ToString());
            Debug.Log("[AutoTest] Finished with " + _failures + " failures.");
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit(_failures == 0 ? 0 : 1);
        }

        static string Esc(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ").Replace("\r", "");
    }
}
