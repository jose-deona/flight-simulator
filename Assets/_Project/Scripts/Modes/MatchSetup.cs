using System.Collections.Generic;
using FlightSimulator.AI;
using FlightSimulator.Combat;
using FlightSimulator.Game;
using FlightSimulator.Settings;
using UnityEngine;

namespace FlightSimulator.Modes
{
    /// <summary>
    /// Gets the scene ready for the chosen <see cref="GameMode"/>, before anything in it starts. The
    /// mission is the scene as it is, so there it only puts the enemies on the same side, or the pilots
    /// would shoot down the drones that cross in front of them. In the other modes it takes the target
    /// drones away, puts as many AI pilots as the mode needs, gives every plane its <see cref="Team"/>
    /// and the pilots their lives, and lets each pilot pick its own target. In a free flight there is nobody else,
    /// and the player waits on the runway (<see cref="FreeFlight"/>).
    ///
    /// The rest of the game does not know about modes: planes only know their team, and the match is
    /// still won by bringing down every <see cref="Enemy"/>, which the player's allies are not.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public class MatchSetup : MonoBehaviour
    {
        private const int PlayerTeam = 0;

        [Tooltip("The player's plane.")]
        [SerializeField] private Health player;

        [Tooltip("The trained pilots of the mission. The other modes use them too, and copy the first one for the rest.")]
        [SerializeField] private PlaneAgent[] pilots = new PlaneAgent[0];

        [Tooltip("Planes that are only in the mission: the target drones.")]
        [SerializeField] private GameObject[] missionOnly = new GameObject[0];

        [Tooltip("Middle of the city, where the fight is.")]
        [SerializeField] private Transform cityCentre;

        [Header("Planes")]
        [Tooltip("AI pilots on the player's side in a team battle.")]
        [SerializeField, Min(0)] private int wingmen = 2;

        [Tooltip("AI pilots on the other side in a team battle.")]
        [SerializeField, Min(1)] private int teamRivals = 3;

        [Tooltip("AI pilots in a free for all.")]
        [SerializeField, Min(1)] private int freeForAllRivals = 5;

        [Tooltip("Lives of each AI pilot, wingmen included. After going down it comes back where it started while it has any left.")]
        [SerializeField, Min(1)] private int pilotLives = 2;

        [Header("Where they start")]
        [Tooltip("Distance (m) from the middle of the city at which the rivals start.")]
        [SerializeField, Min(0f)] private float startDistance = 1500f;

        [Tooltip("Height (m) at which the rivals start, over the tallest buildings.")]
        [SerializeField, Min(0f)] private float startHeight = 350f;

        [Tooltip("Metres between two planes of the same formation, sideways.")]
        [SerializeField, Min(20f)] private float spacing = 150f;

        // Before every other Awake: the match looks for the enemies in its own. Something that sets the
        // scene up in another way can switch this component off first.
        private void Awake()
        {
            if (!enabled)
            {
                return;
            }

            if (GameSettings.GameMode == GameMode.Mission)
            {
                SetUpMission();
                return;
            }

            if (player == null || cityCentre == null || pilots.Length == 0)
            {
                Debug.LogError($"{name}: MatchSetup needs the player, the city centre and at least one pilot, so the mission is played.", this);
                return;
            }

            foreach (GameObject plane in missionOnly)
            {
                plane.SetActive(false);
            }

            if (GameSettings.GameMode == GameMode.FreeFlight)
            {
                Gather(0);

                // No pilots, so nobody to give a brain to.
                if (TryGetComponent(out EnemyBrains brains))
                {
                    brains.enabled = false;
                }

                player.gameObject.AddComponent<FreeFlight>().Prepare(cityCentre);
                return;
            }

            Join(player.gameObject, PlayerTeam);
            if (GameSettings.GameMode == GameMode.Teams)
            {
                SetUpTeams();
            }
            else
            {
                SetUpFreeForAll();
            }
        }

        /// <summary>The pilots and the drones are one team. The player needs none: a plane without a team has no allies.</summary>
        private void SetUpMission()
        {
            foreach (PlaneAgent pilot in pilots)
            {
                Join(pilot.gameObject, PlayerTeam + 1);
            }

            foreach (GameObject plane in missionOnly)
            {
                Join(plane, PlayerTeam + 1);
            }
        }

        /// <summary>The wingmen fly next to the player, and the rivals come from the other side of the city.</summary>
        private void SetUpTeams()
        {
            List<PlaneAgent> planes = Gather(wingmen + teamRivals);
            Transform leader = player.transform;
            for (int i = 0; i < wingmen; i++)
            {
                // Right, left, farther right... each pair a little farther back.
                int row = i / 2 + 1;
                float side = i % 2 == 0 ? row : -row;
                Vector3 place = leader.position + leader.rotation * new Vector3(side * spacing, 40f * row, -0.5f * spacing * row);
                Place(planes[i], $"Wingman {i + 1}", place, leader.rotation, PlayerTeam, isEnemy: false);
            }

            Vector3 away = leader.forward;
            Quaternion towards = Quaternion.LookRotation(-away);
            Vector3 front = cityCentre.position + away * startDistance + Vector3.up * startHeight;
            for (int i = 0; i < teamRivals; i++)
            {
                Vector3 place = front + leader.right * ((i - (teamRivals - 1) * 0.5f) * spacing);
                Place(planes[wingmen + i], $"Rival {i + 1}", place, towards, PlayerTeam + 1, isEnemy: true);
            }
        }

        /// <summary>
        /// The rivals start all around the city, with the same gap between any two planes. They fly past
        /// the middle, not straight at it, and at different heights, so they do not all meet there.
        /// </summary>
        private void SetUpFreeForAll()
        {
            List<PlaneAgent> planes = Gather(freeForAllRivals);
            Vector3 fromCentre = Vector3.ProjectOnPlane(player.transform.position - cityCentre.position, Vector3.up).normalized;
            for (int i = 0; i < freeForAllRivals; i++)
            {
                Vector3 direction = Quaternion.AngleAxis(360f * (i + 1) / (freeForAllRivals + 1), Vector3.up) * fromCentre;
                Vector3 place = cityCentre.position + direction * startDistance + Vector3.up * (startHeight + 40f * (i % 3));
                Quaternion heading = Quaternion.AngleAxis(25f, Vector3.up) * Quaternion.LookRotation(-direction);
                Place(planes[i], $"Rival {i + 1}", place, heading, PlayerTeam + 1 + i, isEnemy: true);
            }
        }

        /// <summary>The first <paramref name="count"/> pilots, copying the first one when the scene has fewer.</summary>
        private List<PlaneAgent> Gather(int count)
        {
            var planes = new List<PlaneAgent>(pilots);
            while (planes.Count < count)
            {
                planes.Add(Instantiate(pilots[0]));
            }

            for (int i = count; i < planes.Count; i++)
            {
                planes[i].gameObject.SetActive(false);
            }

            return planes;
        }

        private void Place(PlaneAgent pilot, string planeName, Vector3 position, Quaternion rotation, int team, bool isEnemy)
        {
            pilot.name = planeName;
            pilot.transform.SetPositionAndRotation(position, rotation);

            // The body has to move too, or it would take the plane back.
            Rigidbody body = pilot.GetComponent<Rigidbody>();
            body.position = position;
            body.rotation = rotation;

            pilot.Home = cityCentre;
            pilot.Target = null;
            pilot.gameObject.AddComponent<TargetPicker>();
            Join(pilot.gameObject, team);

            // Once it is in its place, which is where it will come back.
            pilot.gameObject.AddComponent<PlaneLives>().StartWith(pilotLives);

            if (pilot.TryGetComponent(out Enemy enemy))
            {
                enemy.enabled = isEnemy;
            }
        }

        private static void Join(GameObject plane, int team)
        {
            Team side = plane.TryGetComponent(out Team found) ? found : plane.AddComponent<Team>();
            side.Number = team;
        }
    }
}
