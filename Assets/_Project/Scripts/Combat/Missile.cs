using System;
using System.Collections.Generic;
using UnityEngine;

namespace FlightSimulator.Combat
{
    /// <summary>
    /// A homing missile. Flies at a constant speed, turns towards its target at the turn rate
    /// in its <see cref="MissileStats"/> (or goes straight without one) and explodes when it
    /// hits something, passes close to its target or runs out of time.
    /// A decoy such as a flare in front of it may draw it away from its target.
    /// The explosion damages everything in the blast radius through <see cref="IDamageable"/>,
    /// so the same missile hurts planes and brings buildings down.
    /// It never hits or damages the plane that fired it.
    ///
    /// Online, the missile of another player is a copy (<see cref="LaunchCopy"/>): it flies the same way,
    /// so it can be seen, heard and warned about, but it hits and hurts nothing and no flare fools it on
    /// its own. The real one decides all that, on the computer of whoever fired it.
    /// </summary>
    public class Missile : MonoBehaviour
    {
        /// <summary>Distance to the target, as a fraction of the blast radius, at which the proximity fuse goes off.</summary>
        private const float ProximityFuseFraction = 0.3f;

        /// <summary>How far beyond its target (m) a decoy can be and still be seen, so only decoys near the fight count.</summary>
        private const float DecoyReachBeyondTarget = 150f;

        private static readonly Color FlashColour = new Color(1f, 0.65f, 0.3f);

        private static readonly List<Missile> inFlight = new List<Missile>();

        /// <summary>Missiles flying right now, so a plane's ThreatWarning can tell which ones are chasing it.</summary>
        public static IReadOnlyList<Missile> InFlight => inFlight;

        private MissileStats stats;
        private Transform target;
        private Transform launcher;
        private TrailRenderer trail;
        private float age;
        private bool exploded;
        private bool isCopy;

        // Decoys already rolled for, so each flare gets one chance, not one every step.
        private readonly HashSet<IDecoy> decoysSeen = new HashSet<IDecoy>();

        /// <summary>Raised when a decoy has drawn the missile away. <see cref="Target"/> is already the decoy.</summary>
        public event Action<Missile> Decoyed;

        /// <summary>Raised once, when the missile explodes, where its transform is.</summary>
        public event Action<Missile> Exploded;

        /// <summary>What the missile is chasing, or null if it flies straight.</summary>
        public Transform Target => target;

        /// <summary>Creates a missile at <paramref name="position"/>, pointing along <paramref name="rotation"/>, and fires it.</summary>
        /// <param name="target">What to chase, or null to fly straight.</param>
        /// <param name="launcher">Root of whoever fired it: its colliders are never hit and it is never damaged.</param>
        public static Missile Launch(MissileStats stats, Vector3 position, Quaternion rotation, Transform target, Transform launcher)
        {
            var go = new GameObject("Missile");
            go.transform.SetPositionAndRotation(position, rotation);

            var missile = go.AddComponent<Missile>();
            missile.stats = stats;
            missile.target = target;
            missile.launcher = launcher;
            missile.BuildLook();
            return missile;
        }

        /// <summary>Creates a copy of a missile fired on another computer, already <paramref name="age"/> seconds into its flight.</summary>
        public static Missile LaunchCopy(MissileStats stats, Vector3 position, Quaternion rotation, Transform target, Transform launcher, float age)
        {
            Vector3 flown = rotation * Vector3.forward * (stats.Speed * age);
            Missile missile = Launch(stats, position + flown, rotation, target, launcher);
            missile.isCopy = true;
            missile.age = age;
            return missile;
        }

        /// <summary>Changes what the missile chases; null to fly straight on. For a copy, when the real one has been fooled.</summary>
        public void Chase(Transform newTarget)
        {
            target = newTarget;
        }

        /// <summary>Explodes at a point. For a copy, when the real one has exploded there. Does nothing if it already has.</summary>
        public void ExplodeAt(Vector3 point)
        {
            if (!exploded)
            {
                Explode(point);
            }
        }

        private void OnEnable()
        {
            inFlight.Add(this);
        }

        private void OnDisable()
        {
            inFlight.Remove(this);
        }

        // With domain reload turned off in the editor, statics survive between Play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry()
        {
            inFlight.Clear();
        }

        /// <summary>
        /// A thin cylinder along the flight direction and a smoke trail that starts as the rocket's
        /// bright exhaust, turns white and spreads as it fades, so a missile's path hangs in the air
        /// for a few seconds and the player can read where it came from.
        /// </summary>
        private void BuildLook()
        {
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            body.name = "Body";

            // Hits are found with raycasts, so the body needs no collider of its own.
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(transform, false);
            body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            body.transform.localScale = new Vector3(0.35f, 1.4f, 0.35f);

            var trailObject = new GameObject("Trail");
            trailObject.transform.SetParent(transform, false);
            trail = trailObject.AddComponent<TrailRenderer>();
            trail.time = 3f;
            trail.startWidth = 0.5f;
            trail.endWidth = 4f;
            trail.minVertexDistance = 2f;
            trail.sharedMaterial = stats.ParticleMaterial;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var fade = new Gradient();
            fade.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.85f, 0.55f), 0f),
                    new GradientColorKey(new Color(0.95f, 0.95f, 0.95f), 0.06f),
                    new GradientColorKey(new Color(0.7f, 0.7f, 0.72f), 1f),
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.7f, 0.1f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = fade;
        }

        // Moved in FixedUpdate so it stays in step with the planes, which move with physics.
        private void FixedUpdate()
        {
            if (exploded)
            {
                return;
            }

            float deltaTime = Time.fixedDeltaTime;
            age += deltaTime;
            if (age >= stats.Lifetime)
            {
                Explode(transform.position);
                return;
            }

            CheckDecoys();
            SteerTowardsTarget(deltaTime);

            // At 320 m/s the missile moves several metres per step, so look ahead with a ray instead
            // of relying on colliders touching, or it would pass straight through thin walls.
            float step = stats.Speed * deltaTime;
            if (!isCopy && FindHit(step, out RaycastHit hit))
            {
                Explode(hit.point);
                return;
            }

            transform.position += transform.forward * step;

            // Hitting a small, fast plane dead on is unlikely: go off when passing close to it.
            float fuseDistance = stats.BlastRadius * ProximityFuseFraction;
            if (!isCopy && target != null && (target.position - transform.position).sqrMagnitude <= fuseDistance * fuseDistance)
            {
                Explode(transform.position);
            }
        }

        /// <summary>
        /// Gives every new decoy that comes into the seeker cone, between the missile and a little
        /// beyond its target, one chance to draw it away. Once decoyed the missile chases the
        /// decoy and goes off next to it; when the decoy burns out it flies straight on.
        /// A missile flying straight has nothing to be drawn away from.
        /// </summary>
        private void CheckDecoys()
        {
            if (isCopy || target == null || stats.DecoyChance <= 0f)
            {
                return;
            }

            float reach = Vector3.Distance(transform.position, target.position) + DecoyReachBeyondTarget;
            foreach (IDecoy decoy in Decoys.Active)
            {
                if (decoy == null || !decoy.IsActive || decoy.Lure == target || decoysSeen.Contains(decoy))
                {
                    continue;
                }

                Vector3 toDecoy = decoy.Lure.position - transform.position;
                if (toDecoy.sqrMagnitude > reach * reach || Vector3.Angle(transform.forward, toDecoy) > stats.SeekerAngle)
                {
                    continue;
                }

                decoysSeen.Add(decoy);
                if (UnityEngine.Random.value < stats.DecoyChance)
                {
                    target = decoy.Lure;
                    Decoyed?.Invoke(this);
                    return;
                }
            }
        }

        /// <summary>Turns the nose towards the target, no faster than the turn rate.</summary>
        private void SteerTowardsTarget(float deltaTime)
        {
            if (target == null)
            {
                return;
            }

            Vector3 toTarget = target.position - transform.position;
            if (toTarget.sqrMagnitude < 0.01f)
            {
                return;
            }

            Quaternion wanted = Quaternion.LookRotation(toTarget);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, wanted, stats.TurnRate * deltaTime);
        }

        /// <summary>Nearest collider ahead within <paramref name="distance"/>, ignoring the launcher's own colliders.</summary>
        private bool FindHit(float distance, out RaycastHit nearest)
        {
            nearest = default;
            bool found = false;
            RaycastHit[] hits = Physics.RaycastAll(transform.position, transform.forward, distance, ~0, QueryTriggerInteraction.Ignore);
            foreach (RaycastHit hit in hits)
            {
                if (IsLauncher(hit.collider) || (found && hit.distance >= nearest.distance))
                {
                    continue;
                }

                nearest = hit;
                found = true;
            }

            return found;
        }

        /// <summary>Damages what is around, plays the explosion and removes the missile, letting its trail fade out.</summary>
        private void Explode(Vector3 point)
        {
            exploded = true;
            transform.position = point;
            inFlight.Remove(this);
            if (!isCopy)
            {
                DamageAround(point);
            }

            Exploded?.Invoke(this);
            ExplosionEffect.Spawn(point, stats.ParticleMaterial, stats.ExplosionScale, FlashColour, 6f, 0.4f);

            // Keep the trail in the air until it fades, instead of cutting it off with the missile.
            if (trail != null)
            {
                trail.transform.SetParent(null, worldPositionStays: true);
                trail.emitting = false;
                Destroy(trail.gameObject, trail.time);
            }

            Destroy(gameObject);
        }

        /// <summary>
        /// Damages every IDamageable in the blast radius once, except allies of the launcher: full damage at
        /// the centre, half at the edge.
        /// </summary>
        private void DamageAround(Vector3 point)
        {
            GameObject source = launcher != null ? launcher.gameObject : null;

            var damaged = new HashSet<IDamageable>();
            foreach (Collider nearby in Physics.OverlapSphere(point, stats.BlastRadius, ~0, QueryTriggerInteraction.Ignore))
            {
                if (IsLauncher(nearby))
                {
                    continue;
                }

                // Colliders are often on children (wings, tail), the IDamageable on the root.
                IDamageable damageable = nearby.GetComponentInParent<IDamageable>();
                if (damageable == null || !damaged.Add(damageable) || Team.AreAllies(launcher, damageable as Component))
                {
                    continue;
                }

                float distance = Vector3.Distance(point, nearby.ClosestPoint(point));
                float falloff = Mathf.Lerp(1f, 0.5f, distance / stats.BlastRadius);
                damageable.TakeDamage(stats.Damage * falloff, point, source);
            }
        }

        private bool IsLauncher(Collider other)
        {
            return launcher != null && other.transform.IsChildOf(launcher);
        }
    }
}
