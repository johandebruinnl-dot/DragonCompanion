using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// Plays a footstep whenever a foot plants in the procedural gait (phase crosses 0 or 0.5), choosing
    /// cobblestone or grass by where the character stands. Sound follows the animation, never the reverse.
    /// </summary>
    public class Footsteps : MonoBehaviour
    {
        public HumanoidRig Human;
        public DragonRig Dragon;
        public float Volume = 1f;
        float _lastPhase;

        void LateUpdate()
        {
            var audio = GameSession.Instance != null ? GameSession.Instance.Audio : null;
            if (audio == null) return;
            float phase = Human != null ? Human.GaitPhase : Dragon != null ? Dragon.GaitPhase : 0f;
            float blend = Human != null ? Human.WalkBlend : Dragon != null ? Dragon.WalkBlend : 0f;
            float a = _lastPhase * 2f, b = phase * 2f;
            if (blend > 0.4f && Mathf.FloorToInt(a) != Mathf.FloorToInt(b))
                audio.PlayFootstep(OnStone(transform.position), transform.position, Volume * blend);
            _lastPhase = phase;
        }

        static bool OnStone(Vector3 p)
        {
            Vector2 q = new Vector2(p.x, p.z);
            if (q.magnitude < MotherIslandLayout.PlazaRadius) return true;
            foreach (var road in MotherIslandLayout.CobbleRoads())
                if (MotherIslandLayout.DistanceToPath(q, road) < 2f) return true;
            return (q - new Vector2(MotherIslandLayout.OverlookCenter.x, MotherIslandLayout.OverlookCenter.z)).magnitude < 4.2f;
        }
    }
}
