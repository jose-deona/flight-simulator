using System.Threading.Tasks;

namespace FlightSimulator.Online
{
    /// <summary>
    /// A way of putting the players' computers in contact (Strategy pattern): through the internet with
    /// a code (<see cref="RelayConnector"/>) or inside one computer, to test (<see cref="LocalConnector"/>).
    /// It starts the network; what is played over it is not its business.
    /// Whatever goes wrong comes out as an <see cref="OnlineException"/>.
    /// </summary>
    public interface IMatchConnector
    {
        /// <summary>Starts a game with this player as the host.</summary>
        /// <returns>The code the others join with.</returns>
        Task<string> HostAsync(int maxPlayers);

        /// <summary>Joins the game with that code.</summary>
        Task JoinAsync(string code);

        /// <summary>Leaves the game, or closes it when this player is the host.</summary>
        Task LeaveAsync();
    }
}
