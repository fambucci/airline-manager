using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using AirlineManager.UI;

namespace AirlineManager.Debug;

/// <summary>
/// Scripted interface test (godot -- --uitest): clicks real buttons with mouse events, as a player would,
/// and prints what happened. Used to check menus work before telling Luke.
/// </summary>
public partial class UiTest : Node
{
    static Game G => Game.Instance;
    int _fail;

    public override async void _Ready()
    {
        await Frames(10);
        try { await Run(); }
        catch (Exception e) { GD.PrintErr("UITEST EXCEPTION " + e); _fail++; }
        GD.Print(_fail == 0 ? "UITEST PASS" : $"UITEST FAIL ({_fail})");
        GetTree().Quit(_fail == 0 ? 0 : 1);
    }

    async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }

    void Check(bool ok, string what) { GD.Print((ok ? "  ok   " : "  FAIL ") + what); if (!ok) _fail++; }

    static Button Find(Node root, Func<Button, bool> pred)
    {
        foreach (var n in root.FindChildren("*", "Button", true, false))
            if (n is Button b && b.IsVisibleInTree() && pred(b)) return b;
        return null;
    }
    static Button FindText(Node root, string text) => Find(root, b => b.Text.Trim() == text);

    async Task Click(Control c)
    {
        var pos = c.GetGlobalRect().GetCenter();
        var vp = GetViewport();
        var mv = new InputEventMouseMotion { Position = pos, GlobalPosition = pos };
        vp.PushInput(mv, true);
        await Frames(1);
        vp.PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = pos, GlobalPosition = pos, ButtonMask = MouseButtonMask.Left }, true);
        await Frames(1);
        vp.PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = pos, GlobalPosition = pos }, true);
        await Frames(3);
    }

    async Task<bool> ClickText(Node root, string text)
    {
        var b = FindText(root, text);
        if (b == null) { Check(false, $"button '{text}' found"); return false; }
        await Click(b);
        return true;
    }

    async Task Run()
    {
        var hud = Hud.I;
        Check(hud != null, "game interface running");
        if (hud == null) return;
        var me = G.Engine.Me(G.State);
        var L = G.State.Used.FirstOrDefault(x => G.Engine.ACI[x.Type].Range >= 600 && x.Price <= me.Cash * 0.4);
        if (L != null) GD.Print("  bought: " + (G.Engine.BuyUsed(G.State, me, L.Id) ?? G.Engine.ACI[L.Type].Name));
        Check(me.Fleet.Count > 0, $"player has aircraft ({me.Fleet.Count})");

        // new route via the Routes menu
        await ClickText(hud, "Routes");
        Check(hud.Current is RoutesScreen, "Routes menu opens");
        var nb = Find(hud, b => b.Text.Contains("New route"));
        Check(nb != null, "New route button");
        if (nb != null) await Click(nb);
        Check(hud.Current is RouteEditor, "route editor opens");
        var choose = FindText(hud, "Plan");
        Check(choose != null, "destination list");
        if (choose == null) return;
        await Click(choose);
        await Frames(3);
        int before = (hud.Current as RouteEditor)?.Departures ?? -1;
        var add = Find(hud, b => b.Text.Contains("+ Departure") && !b.Disabled);
        Check(add != null, "+ Departure button");
        if (add == null) return;
        await Click(add);
        await Frames(3);
        int after = (hud.Current as RouteEditor)?.Departures ?? -1;
        Check(after == before + 1, $"departure added by clicking ({before} -> {after})");
        var open = FindText(hud, "Open route");
        int routes = me.Routes.Count;
        if (open != null) await Click(open);
        await Frames(3);
        Check(me.Routes.Count == routes + 1, $"route opened ({routes} -> {me.Routes.Count})");
        if (hud.Current?.Msg is { } m) GD.Print("  message: " + m.text);

        // every menu and tab draws without an error
        foreach (var (key, _, make) in Hud.Menus)
        {
            hud.Open(make()); await Frames(2);
            Check(!HasError(hud), $"{key} draws");
        }
        for (int tab = 0; tab < 5; tab++) { hud.Open(new CompanyScreen { Tab = tab }); await Frames(2); Check(!HasError(hud), $"company tab {tab} draws"); }
        for (int tab = 0; tab < 4; tab++) { hud.Open(new FinanceScreen { Tab = tab }); await Frames(2); Check(!HasError(hud), $"finance tab {tab} draws"); }
        for (int tab = 0; tab < 4; tab++) { hud.Open(new FleetScreen { Tab = tab }); await Frames(2); Check(!HasError(hud), $"fleet tab {tab} draws"); }
        for (int tab = 0; tab < 3; tab++) { var cs = new CityScreen(me.Home) { Tab = tab }; hud.Open(cs); await Frames(2); Check(!HasError(hud), $"city tab {tab} draws"); }

        // advertising: add a campaign by clicking
        hud.Open(new CompanyScreen { Tab = 1 }); await Frames(2);
        await ClickText(hud, "Add");
        Check(me.Ads.Count == 1, $"campaign added ({me.Ads.Count})");
        // staffing changes cost: just check the field is used
        double before0 = G.Engine.Ops(G.State, me, true).Punctuality; me.Staffing = 1.15;
        Check(G.Engine.Ops(G.State, me, true).Punctuality > before0, "more staff, better punctuality");
        me.Staffing = 1;

        // Esc menu, save and load (into a temporary folder)
        Game.SaveDirOverride = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "airline-uitest-saves");
        if (System.IO.Directory.Exists(Game.SaveDirOverride)) System.IO.Directory.Delete(Game.SaveDirOverride, true);
        hud.CloseScreen();
        await Frames(2);
        await Key(Godot.Key.Escape);
        var menu = hud.GetChildren().OfType<GameMenu>().FirstOrDefault();
        Check(menu != null, "Esc opens the game menu");
        if (menu == null) return;
        await ClickText(menu, "Save game");
        await ClickText(menu, "Save");
        Check(System.IO.File.Exists(Game.SlotPath(1)), "saved to slot 1");
        int turnSaved = G.State.Turn; string cash = G.Engine.Me(G.State).Cash.ToString("0");
        await ClickText(menu, "Back");
        await ClickText(menu, "Resume");
        Check(!IsInstanceValid(menu), "Resume closes the menu");
        hud.NextTurn();
        await Frames(30);
        hud.CloseModal();
        Check(G.State.Turn == turnSaved + 1, "next turn played");
        Check(System.IO.File.Exists(Game.SlotPath(0)), "autosaved");
        hud.OpenMenu(); await Frames(2);
        menu = hud.GetChildren().OfType<GameMenu>().FirstOrDefault();
        await ClickText(menu, "Load game");
        var loads = menu.FindChildren("*", "Button", true, false).OfType<Button>().Where(b => b.Text == "Load" && !b.Disabled).ToList();
        Check(loads.Count == 2, $"autosave and slot 1 listed ({loads.Count})");
        if (loads.Count < 2) return;
        await Click(loads[1]);
        await ClickText(menu, "Load");
        await Frames(10);
        Check(G.State.Turn == turnSaved && G.Engine.Me(G.State).Cash.ToString("0") == cash, $"loaded slot 1 (turn {G.State.Turn}, wanted {turnSaved})");
        Check(Hud.I != null && Hud.I != hud && IsInstanceValid(Hud.I), "interface rebuilt after loading");
        if (OS.GetCmdlineUserArgs().Contains("--menushot"))
        {
            Hud.I.OpenMenu(); await Frames(5);
            GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "menu.png"));
        }
    }

    async Task Key(Key k)
    {
        GetViewport().PushInput(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = true }, true);
        await Frames(1);
        GetViewport().PushInput(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = false }, true);
        await Frames(3);
    }

    static bool HasError(Node root) => root.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text.StartsWith("Something went wrong"));

    static int CountText(Node root, string t) => root.FindChildren("*", "Button", true, false).OfType<Button>().Count(b => b.IsVisibleInTree() && b.Text.Trim() == t);
}
