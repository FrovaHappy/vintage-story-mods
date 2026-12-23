namespace Modules.Diagnostics;

internal sealed class Route(bool stress = false)
{
    private static readonly string[] Actions = [
        "open", "wide", "near", "wide", "panEast", "panWest", "panNorth", "panSouth",
        ..Enumerable.Repeat(new[] { "close", "open" }, 10).SelectMany(pair => pair),
        ..Enumerable.Repeat(new[] { "zoomIn", "zoomOut" }, 25).SelectMany(pair => pair),
        "close"
    ];
    // Sweep a 9x9 grid twice at different scales without moving the player.
    private const int Cells = 81;
    private const int SweepLength = 2 * Cells + 2;
    public (int X, int Z) Offset { get; private set; }
    private long due = 30000;
    private int index;
    public bool Done { get; private set; }
    public bool Failed { get; private set; }

    public string? Next(long elapsed)
    {
        if (Done || Failed || elapsed < due) return null;
        if (elapsed - due > 5000) { Failed = true; return null; }
        int extra = stress ? SweepLength : 0;
        if (index == Actions.Length + extra) { Done = true; return null; }
        int sweep = index - 3;
        string action;
        if (sweep >= 0 && sweep < extra)
        {
            int cell = sweep % (Cells + 1);
            if (cell == Cells) action = sweep < Cells + 1 ? "wide" : "near";
            else
            {
                int row = cell / 9;
                Offset = (((row % 2 == 0 ? cell % 9 : 8 - cell % 9) - 4) * 256, (row - 4) * 256);
                action = "sweep";
            }
        }
        else action = Actions[index < 3 ? index : index - extra];
        index++;
        due = elapsed + (index == Actions.Length + extra ? 60000 : action == "open" ? 2000 : 500);
        return action;
    }
}
