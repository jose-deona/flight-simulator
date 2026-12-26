using System.Collections.Generic;
using UnityEngine.UIElements;

namespace FlightSimulator.Online
{
    /// <summary>
    /// The list of pilots at the side of the online HUD, with how many each has shot down and the lives they
    /// have left. Sides go together and whoever has shot down more goes first. Not a component:
    /// <see cref="OnlineHud"/> creates it and calls <see cref="Tick"/>.
    /// </summary>
    public sealed class OnlineScoreboard
    {
        private const string RowClass = "online-score";
        private const string CellClass = "online-score-number";
        private const string NameClass = "online-score-name";
        private const string MeClass = "online-score--me";
        private const string RivalClass = "online-score--rival";
        private const string OutClass = "online-score--out";

        private readonly VisualElement list;
        private readonly List<OnlinePlane> pilots = new List<OnlinePlane>();

        public OnlineScoreboard(VisualElement list)
        {
            this.list = list;
            list.Clear();
            Write(AddRow(), "", "KILLS", "LIVES");
        }

        /// <summary>Writes the list again. Only what has changed is laid out.</summary>
        public void Tick(OnlineRules rules)
        {
            if (rules == null || OnlinePlane.Local == null)
            {
                return;
            }

            pilots.Clear();
            pilots.AddRange(OnlinePlane.All);
            pilots.Sort((one, other) => Compare(rules, one, other));

            // The first row has the titles.
            while (list.childCount > pilots.Count + 1)
            {
                list.RemoveAt(list.childCount - 1);
            }

            while (list.childCount < pilots.Count + 1)
            {
                AddRow();
            }

            int mySide = rules.SideOf(OnlinePlane.Local);
            for (int i = 0; i < pilots.Count; i++)
            {
                OnlinePlane pilot = pilots[i];
                VisualElement row = list[i + 1];
                Write(row, pilot.Name, pilot.GetComponent<OnlineDamage>().Kills.ToString(), rules.LivesOf(pilot).ToString());
                row.EnableInClassList(MeClass, pilot == OnlinePlane.Local);
                row.EnableInClassList(RivalClass, rules.HasTeams && rules.SideOf(pilot) != mySide);
                row.EnableInClassList(OutClass, rules.IsOut(pilot));
            }
        }

        private static int Compare(OnlineRules rules, OnlinePlane one, OnlinePlane other)
        {
            int order = rules.HasTeams ? rules.SideOf(one).CompareTo(rules.SideOf(other)) : 0;
            if (order == 0)
            {
                order = other.GetComponent<OnlineDamage>().Kills.CompareTo(one.GetComponent<OnlineDamage>().Kills);
            }

            return order != 0 ? order : one.Number.CompareTo(other.Number);
        }

        private VisualElement AddRow()
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList(RowClass);
            foreach (string cellClass in new[] { NameClass, CellClass, CellClass })
            {
                var cell = new Label { pickingMode = PickingMode.Ignore };
                cell.AddToClassList(cellClass);
                row.Add(cell);
            }

            list.Add(row);
            return row;
        }

        private static void Write(VisualElement row, params string[] texts)
        {
            for (int i = 0; i < texts.Length; i++)
            {
                var cell = (Label)row[i];
                if (cell.text != texts[i])
                {
                    cell.text = texts[i];
                }
            }
        }
    }
}
