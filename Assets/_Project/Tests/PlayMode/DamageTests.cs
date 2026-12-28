using System.Collections;
using FlightSimulator.Combat;
using FlightSimulator.Flight;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FlightSimulator.Tests
{
    /// <summary>Health, weapons, target lock and what happens to a plane that goes down.</summary>
    public class DamageTests : PlayModeTest
    {
        private static readonly Vector3 HighUp = new Vector3(0f, 2000f, 0f);

        [UnityTest]
        public IEnumerator DamageTakesHealthAwayAndTheLastBitDestroysThePlaneOnce()
        {
            PlaneController plane = SpawnPlane(HighUp, 200f);
            Health health = plane.GetComponent<Health>();
            GameObject shooter = new GameObject("Shooter");
            int deaths = 0;
            int crashes = 0;
            health.Died += _ => deaths++;
            plane.GetComponent<PlaneCrash>().Crashed += _ => crashes++;
            yield return null;

            health.TakeDamage(0.4f * health.MaxHealth, HighUp, shooter);
            Assert.That(health.Fraction, Is.EqualTo(0.6f).Within(1e-4f));
            Assert.That(health.LastDamageSource, Is.EqualTo(shooter));
            Assert.That(plane.enabled, Is.True);

            health.TakeDamage(1000f, HighUp, shooter);
            health.TakeDamage(1000f, HighUp, shooter);
            Assert.That(health.CurrentHealth, Is.EqualTo(0f));
            Assert.That((deaths, crashes), Is.EqualTo((1, 1)));
            Assert.That(plane.enabled, Is.False, "nobody flies a wreck");
        }

        [UnityTest]
        public IEnumerator SomeHitsDoNothing()
        {
            Health health = SpawnPlane(HighUp, 200f).GetComponent<Health>();
            yield return null;

            health.TakeDamage(-50f, HighUp, null);
            health.TakeDamage(float.NaN, HighUp, null);
            health.IsInvulnerable = true;
            health.TakeDamage(50f, HighUp, null);

            Assert.That(health.Fraction, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator ThePlaneOfAnotherPlayerOnlyPassesTheHitOn()
        {
            Health health = SpawnPlane(HighUp, 200f).GetComponent<Health>();
            float passedOn = 0f;
            health.KeptElsewhere = (damage, point, source) => passedOn += damage;
            yield return null;

            health.TakeDamage(1000f, HighUp, null);

            Assert.That(passedOn, Is.EqualTo(1000f));
            Assert.That(health.Fraction, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator TheGunHurtsARivalButNotAnAlly([Values(1, 2)] int targetSide)
        {
            PlaneController shooter = SpawnPlane(HighUp, 200f, plane => plane.AddComponent<Team>().Number = 1);
            PlaneController target = SpawnPlane(HighUp + Vector3.forward * 60f, 200f, plane => plane.AddComponent<Team>().Number = targetSide);
            Health health = target.GetComponent<Health>();
            yield return null;

            shooter.Input.FireGun = true;
            yield return Seconds(2f);

            Assert.That(health.Fraction, targetSide == 1 ? Is.EqualTo(1f) : Is.LessThan(1f));
        }

        [UnityTest]
        public IEnumerator ALockedMissileFindsItsTarget()
        {
            PlaneController shooter = SpawnPlane(HighUp, 200f);
            PlaneController target = SpawnPlane(HighUp + new Vector3(60f, 30f, 600f), 200f);
            TargetLock targetLock = shooter.GetComponent<TargetLock>();

            yield return Seconds(0.2f);
            Assert.That(targetLock.Candidate, Is.EqualTo(target.GetComponent<Health>()));
            Assert.That(targetLock.IsLocked, Is.False, "locking takes a moment");

            yield return Seconds(1.5f);
            Assert.That(targetLock.IsLocked, Is.True);

            int missiles = shooter.GetComponent<MissileLauncher>().Ammo;
            shooter.Input.FireMissile = true;
            yield return Seconds(1f);
            Assert.That(shooter.GetComponent<MissileLauncher>().Ammo, Is.EqualTo(missiles - 1), "holding the button fires one");

            yield return Seconds(7f);
            Assert.That(target.GetComponent<Health>().LastDamageSource, Is.EqualTo(shooter.gameObject));
        }

        [UnityTest]
        public IEnumerator OnlyARivalInFrontAndCloseIsLocked()
        {
            PlaneController plane = SpawnPlane(HighUp, 200f, own => own.AddComponent<Team>().Number = 1);
            SpawnPlane(HighUp + Vector3.back * 300f, 200f);
            SpawnPlane(HighUp + Vector3.forward * 5000f, 200f);
            SpawnPlane(HighUp + Vector3.forward * 400f, 200f, ally => ally.AddComponent<Team>().Number = 1);

            yield return Seconds(2f);

            Assert.That(plane.GetComponent<TargetLock>().Candidate, Is.Null);
        }

        [UnityTest]
        public IEnumerator TheLockIsLostWhenTheTargetGoesDown()
        {
            PlaneController plane = SpawnPlane(HighUp, 200f);
            Health target = SpawnPlane(HighUp + Vector3.forward * 400f, 200f).GetComponent<Health>();
            TargetLock targetLock = plane.GetComponent<TargetLock>();
            Health lost = null;
            targetLock.LockLost += which => lost = which;
            yield return Seconds(2f);
            Assert.That(targetLock.CurrentTarget, Is.EqualTo(target.transform));

            target.TakeDamage(1000f, HighUp, null);
            yield return null;
            yield return null;

            Assert.That(targetLock.CurrentTarget, Is.Null);
            Assert.That(lost, Is.EqualTo(target));
        }
    }
}
