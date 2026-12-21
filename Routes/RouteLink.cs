using Meitou.Modding;
using Meitou.Simulation;

namespace MeitouPathfinding.Routes;

/// <summary>
/// The host's side of the live route settings: once a frame, sends the settings' <see cref="RouteTuning"/> to the world as a
/// <see cref="RouteTuningCommand"/> when it changed or a new world became ready. The world applies only the host's (seat 0; see
/// <see cref="Allow"/>), so a joined player's settings do not fight the host's.
/// </summary>
sealed class RouteLink(PathfindingSettings settings, WorldCounter worlds, Action<SimCommand> enqueue, Func<long> tick)
{
    /// <summary>
    /// The world count the last command was sent for; -1 before the first.
    /// </summary>
    int _sentFor = -1;

    /// <summary>
    /// The tuning last sent, or null since the title screen.
    /// </summary>
    RouteTuning? _sent;

    /// <summary>
    /// The tuning the running world was sent, or null when none was.
    /// </summary>
    public RouteTuning? Sent => _sent;

    /// <summary>
    /// Whether a world takes a command received from another machine: only the host's.
    /// </summary>
    public static bool Allow(World world, RouteTuningCommand command) => command.Seat == 0;

    /// <summary>
    /// Once a frame: sends the tuning when it changed or a world became ready since the last; nothing on the title screen. True when it sent.
    /// </summary>
    public bool Frame(ModFrame frame) => Frame(frame.TitleOpen);

    /// <summary>
    /// <see cref="Frame(ModFrame)"/> without the frame view (the tests' host): <paramref name="titleOpen"/> as the frame says.
    /// </summary>
    public bool Frame(bool titleOpen)
    {
        if (titleOpen)
        {
            _sent = null;
            return false;
        }

        var wanted = RouteTuning.From(settings);
        int world = worlds.Value;
        if (world == _sentFor && wanted == _sent) return false;

        enqueue(new RouteTuningCommand(wanted) { Tick = tick() });
        _sentFor = world;
        _sent = wanted;
        return true;
    }
}
