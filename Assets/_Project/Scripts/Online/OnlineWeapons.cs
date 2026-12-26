using System.Collections.Generic;
using FlightSimulator.Combat;
using Unity.Netcode;
using UnityEngine;
using Flare = FlightSimulator.Combat.Flare;

namespace FlightSimulator.Online
{
    /// <summary>
    /// Shows the missiles and flares of a player to the others. Each one is announced when it leaves the
    /// plane, and the other computers put a copy in the air, moved forward by the time the news took. From
    /// there the copy flies by itself, chasing the same plane, so nothing is sent while it flies. The
    /// real missile then says when a flare fools it and where it explodes.
    ///
    /// The gun does not need this: its rounds are so many and so short-lived that the others only need to
    /// know that it is firing, which goes in the <see cref="PlaneState"/>.
    /// </summary>
    [RequireComponent(typeof(OnlinePlane))]
    public class OnlineWeapons : NetworkBehaviour
    {
        /// <summary>The most a copy is moved forward (s), in case the clocks do not agree yet.</summary>
        private const double LongestDelay = 1d;

        /// <summary>
        /// An explosion this close (m) to the plane the missile was chasing is drawn at the same distance from
        /// that plane on every screen, as the plane is not exactly in the same place on all of them.
        /// </summary>
        private const float NearTarget = 40f;

        private readonly Dictionary<ushort, Missile> copies = new Dictionary<ushort, Missile>();
        private OnlinePlane player;
        private MissileLauncher launcher;
        private FlareDispenser flares;
        private ushort lastMissile;

        private void Awake()
        {
            player = GetComponent<OnlinePlane>();
        }

        public override void OnNetworkSpawn()
        {
            player.GotPlane += OnGotPlane;
        }

        public override void OnNetworkDespawn()
        {
            player.GotPlane -= OnGotPlane;
            if (IsOwner && launcher != null)
            {
                launcher.Fired -= OnFired;
                flares.Dropped -= OnDropped;
            }

            copies.Clear();
        }

        private void OnGotPlane(OnlinePlane owner)
        {
            launcher = owner.Plane.GetComponent<MissileLauncher>();
            flares = owner.Plane.GetComponent<FlareDispenser>();
            if (IsOwner)
            {
                launcher.Fired += OnFired;
                flares.Dropped += OnDropped;
            }
        }

        private void OnFired(Missile missile)
        {
            ushort id = ++lastMissile;
            OnlinePlane target = TargetOf(missile);
            Transform nose = missile.transform;
            MissileRpc(id, nose.position, nose.rotation, NumberOf(target), OnlineClock.PhysicsTime);

            missile.Decoyed += fooled =>
            {
                if (IsSpawned)
                {
                    DecoyedRpc(id, fooled.Target.position);
                }
            };
            missile.Exploded += exploded =>
            {
                if (IsSpawned)
                {
                    SendExplosion(id, exploded);
                }
            };
        }

        private void SendExplosion(ushort id, Missile missile)
        {
            Vector3 point = missile.transform.position;
            OnlinePlane target = TargetOf(missile);
            Vector3 fromTarget = target != null ? point - target.Plane.transform.position : Vector3.zero;
            bool isNear = target != null && fromTarget.sqrMagnitude <= NearTarget * NearTarget;
            ExplodedRpc(id, isNear ? fromTarget : point, NumberOf(isNear ? target : null));
        }

        private void OnDropped(Flare flare)
        {
            FlareRpc(flare.transform.position, flare.Velocity, OnlineClock.PhysicsTime);
        }

        /// <param name="target">Number of the player it chases, or 0 when it flies straight.</param>
        /// <param name="time">When it was fired, in the time shared by all players (s).</param>
        [Rpc(SendTo.NotMe, InvokePermission = RpcInvokePermission.Owner)]
        private void MissileRpc(ushort id, Vector3 position, Quaternion rotation, byte target, double time)
        {
            // The plane is not here yet for whoever is still loading the city.
            if (launcher == null)
            {
                return;
            }

            GameObject chased = PlaneOf(target);
            Missile copy = launcher.FireCopy(position, rotation, chased != null ? chased.transform : null, Delay(time));
            copies[id] = copy;
            copy.Exploded += exploded => copies.Remove(id);
        }

        /// <param name="point">Where the flare that fooled it is.</param>
        [Rpc(SendTo.NotMe, InvokePermission = RpcInvokePermission.Owner)]
        private void DecoyedRpc(ushort id, Vector3 point)
        {
            if (copies.TryGetValue(id, out Missile copy))
            {
                IDecoy decoy = Decoys.Closest(point);
                copy.Chase(decoy != null ? decoy.Lure : null);
            }
        }

        /// <param name="point">Where it exploded: from the plane of <paramref name="near"/>, or in the city when that is 0.</param>
        [Rpc(SendTo.NotMe, InvokePermission = RpcInvokePermission.Owner)]
        private void ExplodedRpc(ushort id, Vector3 point, byte near)
        {
            if (!copies.TryGetValue(id, out Missile copy))
            {
                return;
            }

            GameObject plane = PlaneOf(near);
            copy.ExplodeAt(near == 0 ? point
                : plane != null ? plane.transform.position + point
                : copy.transform.position);
        }

        [Rpc(SendTo.NotMe, InvokePermission = RpcInvokePermission.Owner)]
        private void FlareRpc(Vector3 position, Vector3 velocity, double time)
        {
            if (flares != null)
            {
                flares.Drop(position + velocity * Delay(time), velocity);
            }
        }

        /// <summary>Seconds since a moment of the shared time.</summary>
        private static float Delay(double time)
        {
            return (float)System.Math.Clamp(OnlineClock.PhysicsTime - time, 0d, LongestDelay);
        }

        /// <summary>The player a missile is chasing, or null when it chases a flare or nothing.</summary>
        private static OnlinePlane TargetOf(Missile missile)
        {
            return missile.Target != null ? OnlinePlane.Find(missile.Target.gameObject) : null;
        }

        private static byte NumberOf(OnlinePlane player)
        {
            return (byte)(player != null ? player.Number : 0);
        }

        private static GameObject PlaneOf(byte number)
        {
            OnlinePlane player = number > 0 ? OnlinePlane.Find(number) : null;
            return player != null ? player.Plane : null;
        }
    }
}
