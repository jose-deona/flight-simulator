using System;
using System.Collections.Generic;
using FlightSimulator.City;
using Unity.Netcode;
using UnityEngine;

namespace FlightSimulator.Online
{
    /// <summary>
    /// Makes the same buildings fall for all the players. The city itself is not sent, as everyone builds the
    /// same one from the seed, so a building is just its place in the list of the
    /// <see cref="CityGenerator"/>.
    ///
    /// The host adds up the damage of everyone's weapons and keeps the list of the buildings that are down.
    /// Whoever joins later gets the whole list and finds them already gone. A plane that flies into a
    /// building, or whose wreck falls on one, brings it down at once on the computer where it is flown,
    /// which then tells the host.
    /// </summary>
    public class OnlineCity : NetworkBehaviour
    {
        /// <summary>One building that is down, and the impact that did it, so the debris flies the same way for everyone.</summary>
        private struct Fallen : INetworkSerializeByMemcpy, IEquatable<Fallen>
        {
            public ushort Index;
            public Vector3 Point;
            public Vector3 Velocity;

            public bool Equals(Fallen other)
            {
                return Index == other.Index;
            }
        }

        private readonly Dictionary<Building, ushort> indices = new Dictionary<Building, ushort>();
        private NetworkList<Fallen> fallen;
        private IReadOnlyList<Building> buildings;
        private bool isFollowing;

        // A NetworkList holds memory of its own, so it cannot be created with the field.
        private void Awake()
        {
            fallen = new NetworkList<Fallen>();
        }

        public override void OnNetworkSpawn()
        {
            fallen.OnListChanged += OnListChanged;
        }

        public override void OnNetworkDespawn()
        {
            fallen.OnListChanged -= OnListChanged;
        }

        /// <summary>Starts to look after the city, which has just been built on this computer.</summary>
        public void TakeCity(CityGenerator city)
        {
            buildings = city.Buildings;
            indices.Clear();
            for (int i = 0; i < buildings.Count; i++)
            {
                Building building = buildings[i];
                indices.Add(building, (ushort)i);
                building.Collapsed += OnCollapsed;
                if (!IsServer)
                {
                    building.KeptElsewhere = SendDamage;
                }
            }

            foreach (Fallen down in fallen)
            {
                Find(down.Index)?.Remove();
            }
        }

        private void SendDamage(Building building, float amount, Vector3 point)
        {
            if (IsSpawned)
            {
                DamageRpc(indices[building], amount, point);
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void DamageRpc(ushort index, float amount, Vector3 point)
        {
            Find(index)?.TakeDamage(amount, point, null);
        }

        private void OnCollapsed(Building building)
        {
            if (!IsSpawned || isFollowing)
            {
                return;
            }

            var down = new Fallen { Index = indices[building], Point = building.ImpactPoint, Velocity = building.ImpactVelocity };
            if (IsServer)
            {
                fallen.Add(down);
            }
            else
            {
                FellRpc(down);
            }
        }

        /// <summary>A plane flown on another computer has brought a building down.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void FellRpc(Fallen down)
        {
            Find(down.Index)?.Collapse(down.Point, down.Velocity);
        }

        // Going through the whole list is cheap, and a building that is already down does nothing.
        private void OnListChanged(NetworkListEvent<Fallen> change)
        {
            isFollowing = true;
            foreach (Fallen down in fallen)
            {
                Find(down.Index)?.Collapse(down.Point, down.Velocity);
            }

            isFollowing = false;
        }

        /// <summary>The building with that index, or null when there is none or the city is not built yet.</summary>
        private Building Find(ushort index)
        {
            return buildings != null && index < buildings.Count ? buildings[index] : null;
        }
    }
}
