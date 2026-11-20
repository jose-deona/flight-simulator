using UnityEngine;

namespace FlightSimulator.AI
{
    /// <summary>
    /// A closed route for scripted pilots: each child of this object is a waypoint, in the
    /// order they appear in the Hierarchy, and after the last one the route goes back to the
    /// first. Several planes can share one circuit.
    /// To edit the route, move, add or reorder the children; the route is drawn in the Scene view.
    /// </summary>
    public class WaypointCircuit : MonoBehaviour
    {
        [Tooltip("Colour of the route in the Scene view.")]
        [SerializeField] private Color gizmoColour = new Color(1f, 0.6f, 0f);

        /// <summary>Number of waypoints in the circuit.</summary>
        public int Count => transform.childCount;

        /// <summary>World position of waypoint <paramref name="index"/>; any index wraps around the circuit.</summary>
        public Vector3 GetPoint(int index)
        {
            return transform.GetChild(Wrap(index)).position;
        }

        /// <summary>Index of the waypoint after <paramref name="index"/>, going back to 0 after the last one.</summary>
        public int Next(int index)
        {
            return Wrap(index + 1);
        }

        /// <summary>Index of the waypoint closest to <paramref name="position"/>, to join the circuit from anywhere.</summary>
        public int Closest(Vector3 position)
        {
            int closest = 0;
            float closestDistance = float.MaxValue;
            for (int i = 0; i < Count; i++)
            {
                float distance = (GetPoint(i) - position).sqrMagnitude;
                if (distance < closestDistance)
                {
                    closest = i;
                    closestDistance = distance;
                }
            }

            return closest;
        }

        private int Wrap(int index)
        {
            int count = Count;
            return ((index % count) + count) % count;
        }

        private void OnDrawGizmos()
        {
            if (Count == 0)
            {
                return;
            }

            Gizmos.color = gizmoColour;
            for (int i = 0; i < Count; i++)
            {
                Vector3 point = GetPoint(i);
                Gizmos.DrawSphere(point, 8f);
                Gizmos.DrawLine(point, GetPoint(i + 1));
            }
        }
    }
}
