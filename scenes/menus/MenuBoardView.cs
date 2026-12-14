using Godot;
using MergedCells.Core;

namespace MergedCells;

// One made-up level moving behind a menu: the game's own board in faded colours, with the player and its trail at full
// strength, placed each frame from Core's MenuDrift. Its owner fades it through Modulate
public partial class MenuBoardView : Node2D
{
    private const string BoardScene = "res://scenes/board/board.tscn";

    private BoardView board;
    private PlayerView player;
    private TrailView trail;
    private MenuDrift drift;
    private MoveFrame shown;
    private float square;
    private float playerY;

    // Off while nobody can see it
    public bool Moving { get; set; }

    public bool IsBuilt => board.IsBuilt;

    public bool Done => drift.Done;

    // Built a little each frame until it starts to show
    public bool BuildsUnseen
    {
        set => board.BuildsUnseen = value;
    }

    public override void _Ready()
    {
        board = GD.Load<PackedScene>(BoardScene).Instantiate<BoardView>();
        board.BuildsUnseen = true;
        AddChild(board);
        player = board.GetNode<PlayerView>("Player");
        trail = board.GetNode<TrailView>("Trail");
        board.GetNode<StartMarker>("StartMarker").Visible = false;
    }

    // Called once, in the tree
    public void Show(MenuBoard made, AppLooks looks, bool dark)
    {
        drift = new MenuDrift(made, GameConfigFile.Current.MenuBoard, GameConfigFile.Current.Slide);
        shown = drift.Player;
        Restyle(looks, dark);
        board.Map = made.Map;
    }

    public void Restyle(AppLooks looks, bool dark)
    {
        var (faded, tiles) = MenuLooks.For(looks.Board(dark));
        board.SharedTiles = tiles;
        board.Theme = faded;
        player.Look = looks.Look(dark);
        trail.Look = looks.Look(dark);
    }

    // The board fills the width, and its moving row sits at playerY
    public void Place(float width, float y)
    {
        square = width / board.Map.Columns;
        playerY = y;
        board.Scale = Vector2.One * (square / BoardView.CellSize);
        Pose();
    }

    // False once a resize has left the squares too big, too small, or short of the screen's top or bottom
    public bool Fits(int columns, float height) => board.Map.Columns == columns && board.Map.Start.Row * square >= height;

    // Before the board's own _Process, which builds what this frame shows
    public override void _Process(double delta)
    {
        if (!Moving || drift is null)
        {
            return;
        }
        drift.Tick(delta);
        Trail(drift.Player);
        Pose();
    }

    private void Pose()
    {
        board.Position = new Vector2(0, playerY - ((float)drift.Row + 0.5f) * square);
        var frame = drift.Player;
        player.Position = At(frame);
        player.Visible = frame.Scale > 0;
        if (frame.Scale > 0)
        {
            player.Scale = Vector2.One * (float)frame.Scale;
        }
    }

    // A strip for each straight run. A run is over once the frame isn't on it any more
    private void Trail(MoveFrame frame)
    {
        var sameRun = shown.Sliding && frame.Sliding && frame.From == shown.From && frame.To == shown.To;
        if (shown.Sliding && !sameRun)
        {
            trail.Stretch(board.CellCentre(shown.To));
            trail.Release();
        }
        if (frame.Sliding)
        {
            if (!sameRun)
            {
                trail.Begin(board.CellCentre(frame.From));
            }
            trail.Stretch(At(frame));
        }
        shown = frame;
    }

    private Vector2 At(MoveFrame frame) => board.CellCentre(frame.From).Lerp(board.CellCentre(frame.To), (float)frame.Progress);
}
