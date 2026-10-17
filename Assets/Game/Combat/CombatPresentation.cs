using System.Collections.Generic;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// Turns authoritative CombatSimulation events into visuals and sounds: projectile models that follow the
    /// simulated projectile, impacts, telegraph circles, floating numbers, hit reactions and camera shake.
    /// Nothing here changes HP, cooldowns or rewards (quality gate #6: no effect without state).
    /// </summary>
    public class CombatPresentation : MonoBehaviour
    {
        CombatSimulation _sim;
        CameraRig _cam;
        readonly Dictionary<int, GameObject> _projectiles = new Dictionary<int, GameObject>();

        public void Bind(CombatSimulation sim, CameraRig cam)
        {
            _sim = sim;
            _cam = cam;
            sim.CastStarted += OnCastStarted;
            sim.CastResolved += OnCastResolved;
            sim.TelegraphStarted += OnTelegraph;
            sim.ProjectileSpawned += OnProjectileSpawned;
            sim.ProjectileEnded += OnProjectileEnded;
            sim.Damaged += OnDamaged;
            sim.Healed += OnHealed;
        }

        void OnDestroy()
        {
            if (_sim == null) return;
            _sim.CastStarted -= OnCastStarted;
            _sim.CastResolved -= OnCastResolved;
            _sim.TelegraphStarted -= OnTelegraph;
            _sim.ProjectileSpawned -= OnProjectileSpawned;
            _sim.ProjectileEnded -= OnProjectileEnded;
            _sim.Damaged -= OnDamaged;
            _sim.Healed -= OnHealed;
        }

        static Vector3 Chest(Combatant c) => c.Position + Vector3.up * (c.Owner is PlayerController ? 1.1f : c.Owner is EnemyController ? 0.6f : 0.4f);

        void OnCastStarted(Combatant caster, ActiveCast cast)
        {
            if (caster.Owner is PlayerController pc)
            {
                pc.Rig.PlayCast();
                if (cast.Target != null) pc.FaceTarget = cast.Target.Position;
                GameEvents.RaiseUiSound(cast.Ability.Kind == AbilityKind.Heal ? "heal_cast" : "cast");
            }
            else if (caster.Owner is DragonCompanionAI && cast.Ability.id != "dragon_bite")
            {
                VfxFactory.Burst(Chest(caster), VfxFactory.ElementColor(caster.Element), 14, 1.2f, 0.18f, 0.5f, true);
            }
        }

        void OnCastResolved(Combatant caster, ActiveCast cast)
        {
            var a = cast.Ability;
            switch (a.Kind)
            {
                case AbilityKind.AreaAroundSelf:
                    // Spore puff: a soft yellow-green cloud (non-gory, child-friendly).
                    VfxFactory.Burst(caster.Position + Vector3.up * 0.5f, new Color(0.85f, 1f, 0.45f, 0.9f), 34, a.radius * 1.6f, 0.45f, 0.9f, false, -0.05f, 0.4f);
                    VfxFactory.RingPulse(caster.Position, new Color(0.85f, 1f, 0.45f, 0.8f), a.radius, 0.45f);
                    GameEvents.RaiseUiSound("spore");
                    break;
                case AbilityKind.AreaAtTarget:
                    VfxFactory.Impact(cast.Point + Vector3.up * 0.3f, caster.Element, 1.6f);
                    VfxFactory.Poof(cast.Point, 1.2f);
                    _cam?.Shake(0.6f);
                    GameEvents.RaiseUiSound("hit_heavy");
                    break;
                case AbilityKind.Heal:
                    VfxFactory.Heal(caster.Position);
                    break;
            }
        }

        void OnTelegraph(Combatant caster, AbilityDef ability, Vector3 point, float radius, float duration)
        {
            TelegraphMarker.Spawn(caster, point, radius, duration, caster.Faction == Faction.Enemy);
        }

        void OnProjectileSpawned(Projectile p)
        {
            var go = VfxFactory.ProjectileVisual(p.Element, p.Caster.Owner is PlayerController ? 0.7f : 1f);
            go.transform.position = p.Position;
            _projectiles[p.Id] = go;
            GameEvents.RaiseUiSound(p.Caster.Owner is PlayerController ? "spark" : "whoosh");
        }

        void OnProjectileEnded(Projectile p, bool hit)
        {
            if (_projectiles.TryGetValue(p.Id, out var go))
            {
                _projectiles.Remove(p.Id);
                // Detach the trail so it fades naturally.
                var trail = go.GetComponent<TrailRenderer>();
                if (trail != null) trail.autodestruct = true;
                foreach (Transform child in go.transform) Destroy(child.gameObject);
                // URP attaches UniversalAdditionalLightData to lights, so disable rather than remove.
                var light = go.GetComponent<Light>();
                if (light != null) light.enabled = false;
                Destroy(go, 0.5f);
            }
            if (hit) VfxFactory.Impact(p.Position, p.Element, p.Caster.Owner is PlayerController ? 0.7f : 1f);
        }

        void LateUpdate()
        {
            if (_sim == null) return;
            foreach (var p in _sim.Projectiles)
                if (_projectiles.TryGetValue(p.Id, out var go) && go != null)
                    go.transform.position = Vector3.Lerp(go.transform.position, p.Position, 0.6f);
        }

        void OnDamaged(DamageEvent e)
        {
            var target = e.Target;
            Vector3 pos = Chest(target) + Vector3.up * 0.35f;
            if (e.Absorbed)
            {
                GameEvents.RaiseFloatingText(pos, "Dodged!", new Color(0.7f, 0.95f, 1f), 0.9f);
                return;
            }
            bool playerSide = target.Faction == Faction.Player;
            Color col = playerSide ? UIStyle.Red : (e.Multiplier > 1.05f ? UIStyle.Yellow : Color.white);
            GameEvents.RaiseFloatingText(pos, e.Amount.ToString(), col, e.Multiplier > 1.05f ? 1.3f : 1f);
            if (e.Multiplier > 1.05f) GameEvents.RaiseFloatingText(pos + Vector3.up * 0.45f, "Super effective!", UIStyle.Yellow, 0.75f);
            else if (e.Multiplier < 0.85f) GameEvents.RaiseFloatingText(pos + Vector3.up * 0.45f, "Resisted", new Color(0.8f, 0.8f, 0.85f), 0.7f);

            if (e.Ability.Kind == AbilityKind.Melee) VfxFactory.Impact(pos - Vector3.up * 0.2f, e.Element, 0.6f);
            switch (target.Owner)
            {
                case PlayerController pc:
                    pc.Rig.PlayHurt();
                    _cam?.Shake(0.5f);
                    GameEvents.RaiseUiSound("player_hurt");
                    break;
                case DragonCompanionAI d:
                    d.Rig.PlayHurt();
                    GameEvents.RaiseUiSound("dragon_hurt");
                    break;
                case EnemyController ec:
                    ec.OnDamaged(e.Attacker);
                    GameEvents.RaiseUiSound(e.Ability.Kind == AbilityKind.Melee ? "hit" : "hit_magic");
                    break;
            }
        }

        void OnHealed(Combatant healer, Combatant target, int amount)
        {
            GameEvents.RaiseFloatingText(Chest(target) + Vector3.up * 0.4f, "+" + amount, UIStyle.Green, 1f);
            VfxFactory.Burst(Chest(target), new Color(0.6f, 1f, 0.6f), 10, 1f, 0.2f, 0.8f, true, -0.1f, 1.2f);
        }
    }

    /// <summary>Ground telegraph: a glowing disc that fills up until the attack lands — step out to avoid it.</summary>
    public class TelegraphMarker : MonoBehaviour
    {
        Combatant _caster;
        float _duration, _t;
        Material _mat;
        bool _followCaster;

        public static void Spawn(Combatant caster, Vector3 point, float radius, float duration, bool hostile)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(go.GetComponent<Collider>());
            go.name = "Telegraph";
            go.transform.position = point + Vector3.up * 0.08f;
            go.transform.rotation = Quaternion.Euler(90, 0, 0);
            go.transform.localScale = Vector3.one * radius * 2f;
            Color edge = hostile ? new Color(1f, 0.35f, 0.25f, 0.9f) : new Color(0.4f, 0.9f, 1f, 0.8f);
            Color fill = hostile ? new Color(1f, 0.55f, 0.2f, 0.55f) : new Color(0.4f, 0.9f, 1f, 0.4f);
            var mat = MaterialLibrary.Marker(edge, fill, 0f, 0.07f);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var tm = go.AddComponent<TelegraphMarker>();
            tm._caster = caster;
            tm._duration = Mathf.Max(0.05f, duration);
            tm._mat = mat;
            tm._followCaster = (point - caster.Position).sqrMagnitude < 0.01f;
        }

        void Update()
        {
            _t += Time.deltaTime;
            if (_followCaster && _caster != null) transform.position = _caster.Position + Vector3.up * 0.08f;
            _mat.SetFloat("_Fill", Mathf.Clamp01(_t / _duration));
            bool cancelled = _caster == null || _caster.Hp <= 0;
            if (_t >= _duration || cancelled)
            {
                Destroy(_mat);
                Destroy(gameObject);
            }
        }
    }
}
