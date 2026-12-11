using Godot;

namespace AirlineManager;

/// <summary>Placeholder start screen. Replaced by the debug turn runner in stage 2.</summary>
public partial class Main : Control
{
    public override void _Ready()
    {
        var data = GameState.Instance.Data;
        GetNode<Label>("%Status").Text =
            $"C# and Forward+ are working. Data loaded: {data.Cities.Count} cities, {data.Aircraft.Count} aircraft types.";
    }
}
