using Godot;
using System;

public partial class PlanetHud : Control
{
    [Export] public PlanetPlacementController Placement { get; set; }
    [Export] public BuildingDefinition[] Catalog { get; set; } = Array.Empty<BuildingDefinition>();

    [ExportGroup("Resource display")]
    [Export] public int Materials { get; set; } = 1000;
    [Export] public int Electricity { get; set; } = 800;
    [Export] public int Biomass { get; set; } = -100;
    [Export] public int Science { get; set; } = 400;

    private static readonly Color Ink = new("091421");
    private static readonly Color Panel = new("0c1929f7");
    private static readonly Color Border = new("324960");
    private static readonly Color Mint = new("60f3d4");
    private static readonly Color Muted = new("afc4db");
    private static readonly Color White = new("f3f8ff");

    private Font _bold;
    private Label _selectedName;
    private Label _feedback;
    private PanelContainer _picker;
    private PanelContainer _placementBar;
    private Button _build;
    private Button _beltCard;

    public override void _Ready()
    {
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        var font = GD.Load<FontFile>("res://Fonts/SpaceGrotesk.ttf");
        _bold = Weight(font, 700);
        Theme = new Theme { DefaultFont = Weight(font, 500), DefaultFontSize = 14 };

        CreateHeader();
        CreateCommands();
        CreatePicker();
        if (Placement != null)
        {
            Placement.PreviewChanged += UpdateFeedback;
            Placement.BuildingCountChanged += UpdateBeltCard;
            UpdateBeltCard(Placement.BuildingCount);
        }
        else
            _build.Disabled = true;
    }

    public override void _ExitTree()
    {
        if (Placement == null) return;
        Placement.PreviewChanged -= UpdateFeedback;
        Placement.BuildingCountChanged -= UpdateBeltCard;
    }

    private void UpdateBeltCard(int count)
    {
        if (_beltCard == null) return;
        _beltCard.Disabled = Placement.HasPlanetBelt;
        _beltCard.Modulate = _beltCard.Disabled ? new Color("8893a4") : Colors.White;
        _beltCard.TooltipText = _beltCard.Disabled ? "Already built on this planet" :
            "Carves a trench around the entire planet. Rotate to avoid buildings.";
        if (_beltCard.Disabled && Placement.ActiveBuilding?.EncirclesPlanet == true)
            Select(null);
    }

    public override void _Input(InputEvent input)
    {
        if (Placement == null || input is not InputEventKey { Pressed: true, Echo: false } key)
            return;

        int index = (int)key.Keycode - (int)Key.Key1;
        if (key.CtrlPressed || key.AltPressed || key.MetaPressed) return;
        if (key.Keycode == Key.R && Placement.ActiveBuilding != null)
            Placement.RotatePreview(key.ShiftPressed ? -1 : 1);
        else if (key.Keycode == Key.B)
            TogglePicker();
        else if (key.Keycode == Key.Escape && (_picker.Visible || Placement.ActiveBuilding != null))
            Select(null);
        else if (_picker.Visible && index >= 0 && index < Math.Min(9, Catalog.Length))
            Select(Catalog[index]);
        else
            return;

        GetViewport().SetInputAsHandled();
    }

    private void TogglePicker()
    {
        bool open = !_picker.Visible;
        Select(null);
        _picker.Visible = open;
    }

    private void Select(BuildingDefinition building)
    {
        if (building?.EncirclesPlanet == true && Placement.HasPlanetBelt) return;
        _picker.Hide();
        _placementBar.Visible = building != null;
        _selectedName.Text = building?.DisplayName ?? "";
        UpdateFeedback(0, false);
        Placement?.SelectBuilding(building);
    }

    private void UpdateFeedback(int tiles, bool valid)
    {
        _feedback.Text = tiles switch
        {
            0 => "Choose a tile",
            _ when !valid && Placement.ActiveBuilding.EncirclesPlanet => "Route blocked",
            _ when !valid => "Space occupied",
            _ => "Click to place"
        };
        _feedback.Modulate = tiles == 0 ? Muted : valid ? Mint : new Color("ff9288");
    }

    private void CreateHeader()
    {
        var stats = Row(Dock("Resources", 1, 0, -14, 12, 9), 14);
        Resource(stats, "materials", "Materials", Materials, new Color("a5bcff"));
        Divider(stats);
        Resource(stats, "energy", "Electricity", Electricity, new Color("ffca62"));
        Divider(stats);
        Resource(stats, "biomass", "Biomass", Biomass, new Color("91eb9a"));
        Divider(stats);
        Resource(stats, "science", "Science", Science, new Color("d3a6ff"));
    }

    private void Resource(Control parent, string icon, string label, int value, Color accent)
    {
        var row = Row(parent, 8);
        Icon(row, icon, 20, accent);
        var info = Column(row, -3);
        Text(info, label, 12, Muted);
        Text(info, value.ToString("+#,0;-#,0;0"), 17, value < 0 ? new Color("ff9389") : White, true);
    }

    private void CreateCommands()
    {
        var commands = Row(Dock("Commands", 0, 1, 14, -12, 5), 5);
        _build = Command(commands, "Build", null, "", 108, true);
        _build.TooltipText = "Choose a building (B)";
        var buildRow = Row(_build, 6);
        buildRow.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, margin: 8);
        buildRow.Alignment = BoxContainer.AlignmentMode.Center;
        Icon(buildRow, "build", 18, Ink);
        Text(buildRow, "Build", 14, Ink, true);
        var shortcut = Text(buildRow, "B", 12, White, true);
        shortcut.AddThemeColorOverride("font_color", Ink);
        shortcut.HorizontalAlignment = HorizontalAlignment.Center;
        shortcut.VerticalAlignment = VerticalAlignment.Center;
        shortcut.CustomMinimumSize = new Vector2(18, 20);
        shortcut.AddThemeStyleboxOverride("normal", Box(new Color("43ceb9"), new Color("259c94"), 4));
        _build.Pressed += TogglePicker;
        var research = Command(commands, "SkillTree", "tree", "Skill tree", 110);
        research.Disabled = true;
        research.TooltipText = "Research is not available yet.";

        var end = Command(Dock("Turn", 1, 1, -14, -12, 5), "EndTurn", "next", "End turn", 118);
        end.Disabled = true;
        end.IconAlignment = HorizontalAlignment.Right;

        _placementBar = Dock("Placement", 0.5f, 1, 0, -12, 6);
        var status = Row(_placementBar, 8);
        Icon(status, "hex", 20, Mint);
        var info = Column(status, -2);
        info.CustomMinimumSize = new Vector2(104, 0);
        _selectedName = Text(info, "", 15, White, true);
        _feedback = Text(info, "", 12, White);
        Divider(status);
        RotationHint(status, "R", "Clockwise");
        RotationHint(status, "Shift + R", "Counterclockwise");
        var cancel = Command(status, "Cancel", "close", "", 28);
        cancel.Pressed += () => Select(null);
        cancel.TooltipText = "Stop building";
        _placementBar.Hide();
    }

    private void RotationHint(Control parent, string keys, string direction)
    {
        var hint = Row(parent, 5);
        var key = Text(hint, keys, 12, White, true);
        key.AddThemeColorOverride("font_color", Mint);
        key.AddThemeStyleboxOverride("normal", Box(new Color("172b41"), Border, 5, 4));
        key.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        Text(hint, direction, 12, Muted);
    }

    private void CreatePicker()
    {
        _picker = Dock("Construction", 0, 1, 14, -70, 12);
        var content = Column(_picker, 9);
        var header = Row(content, 10);
        Icon(header, "build", 18, Mint);
        var title = Text(header, "Construction", 18, White, true);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var close = Command(header, "Close", "close", "", 28);
        close.Pressed += () => Select(null);
        close.TooltipText = "Close";

        var cards = Add(content, new GridContainer { Columns = 4 });
        cards.AddThemeConstantOverride("h_separation", 8);
        cards.AddThemeConstantOverride("v_separation", 8);
        for (int i = 0; i < Catalog.Length; i++)
            CreateCard(cards, Catalog[i], i);
        _picker.Hide();
    }

    private void CreateCard(Control parent, BuildingDefinition building, int index)
    {
        var card = Add(parent, new Button
        {
            Name = building.Id,
            CustomMinimumSize = new Vector2(136, 124),
            MouseDefaultCursorShape = CursorShape.PointingHand
        });
        if (building.EncirclesPlanet) _beltCard = card;
        card.AddThemeStyleboxOverride("normal", Box(new Color("172b41"), Border, 10));
        card.AddThemeStyleboxOverride("hover", Box(new Color("1b4051"), Mint, 10));
        card.AddThemeStyleboxOverride("pressed", Box(new Color("125259"), Mint, 10));
        card.AddThemeStyleboxOverride("focus", Box(Colors.Transparent, Mint, 10));
        card.Pressed += () => Select(building);

        var stack = Column(card, 2);
        stack.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, margin: 8);
        stack.Alignment = BoxContainer.AlignmentMode.Center;
        Add(stack, new TextureRect
        {
            Texture = building.Thumbnail,
            CustomMinimumSize = new Vector2(0, 84),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore
        });
        Text(stack, building.DisplayName, 15, White, true).HorizontalAlignment = HorizontalAlignment.Center;
        if (index >= 9) return;
        var number = Text(card, (index + 1).ToString(), 12, Mint, true);
        number.Position = new Vector2(10, 7);
    }

    private PanelContainer Dock(string name, float x, float y, float dx, float dy, int padding = 12)
    {
        var panel = Add(this, new PanelContainer
        {
            Name = name,
            MouseFilter = MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false
        });
        panel.AnchorLeft = panel.AnchorRight = x;
        panel.AnchorTop = panel.AnchorBottom = y;
        panel.OffsetLeft = panel.OffsetRight = dx;
        panel.OffsetTop = panel.OffsetBottom = dy;
        panel.GrowHorizontal = x == 0 ? GrowDirection.End : x == 1 ? GrowDirection.Begin : GrowDirection.Both;
        panel.GrowVertical = y == 0 ? GrowDirection.End : GrowDirection.Begin;
        var style = Box(Panel, Border, 12, padding);
        style.ShadowColor = new Color("00061170");
        style.ShadowSize = 6;
        style.ShadowOffset = new Vector2(0, 2);
        panel.AddThemeStyleboxOverride("panel", style);
        return panel;
    }

    private Button Command(Control parent, string name, string icon, string label, int width, bool primary = false)
    {
        bool compact = !primary && label.Length == 0;
        var button = Add(parent, new Button
        {
            Name = name, Text = label, Icon = icon == null ? null : Texture(icon),
            CustomMinimumSize = new Vector2(width, compact ? 28 : 36),
            ExpandIcon = true, MouseDefaultCursorShape = CursorShape.PointingHand
        });
        button.AddThemeFontOverride("font", _bold);
        button.AddThemeConstantOverride("icon_max_width", 18);
        button.AddThemeConstantOverride("h_separation", 8);
        button.AddThemeColorOverride("font_disabled_color", Muted);
        button.AddThemeColorOverride("font_focus_color", primary ? Ink : White);
        button.AddThemeColorOverride("icon_focus_color", primary ? Ink : White);
        button.AddThemeColorOverride("icon_disabled_color", Muted);
        button.AddThemeStyleboxOverride("disabled", Box(Colors.Transparent, Colors.Transparent, 9, 8));
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "focus" })
        {
            bool hover = state is "hover" or "hover_pressed";
            Color bg = primary ? hover ? new Color("94ffea") : Mint : hover ? Border : new Color("1b3046");
            button.AddThemeStyleboxOverride(state, Box(state == "focus" ? Colors.Transparent : bg,
                state == "focus" ? White : bg, 9, compact ? 4 : 7));
            if (state == "focus") continue;
            string suffix = state == "normal" ? "" : $"_{state}";
            button.AddThemeColorOverride($"font{suffix}_color", primary ? Ink : White);
            button.AddThemeColorOverride($"icon{suffix}_color", primary ? Ink : White);
        }
        return button;
    }

    private static StyleBoxFlat Box(Color bg, Color edge, int radius, int padding = 0)
    {
        var style = new StyleBoxFlat { BgColor = bg, BorderColor = edge };
        style.SetBorderWidthAll(1);
        style.SetCornerRadiusAll(radius);
        style.SetContentMarginAll(padding);
        return style;
    }

    private static FontVariation Weight(Font font, int weight)
    {
        var variation = new FontVariation { BaseFont = font };
        variation.VariationOpentype = new Godot.Collections.Dictionary
        {
            [TextServerManager.GetPrimaryInterface().NameToTag("wght")] = weight
        };
        return variation;
    }

    private static T Add<T>(Control parent, T child) where T : Control
    {
        parent.AddChild(child);
        return child;
    }

    private static T Stack<T>(Control parent, T box, int gap) where T : BoxContainer
    {
        box.MouseFilter = MouseFilterEnum.Ignore;
        box.AddThemeConstantOverride("separation", gap);
        return Add(parent, box);
    }

    private static HBoxContainer Row(Control parent, int gap) => Stack(parent, new HBoxContainer(), gap);
    private static VBoxContainer Column(Control parent, int gap) => Stack(parent, new VBoxContainer(), gap);
    private static Texture2D Texture(string name) => GD.Load<Texture2D>($"res://Textures/Hud/{name}.svg");

    private static void Icon(Control parent, string name, int size, Color tint) => Add(parent, new TextureRect
    {
        Texture = Texture(name), Modulate = tint, CustomMinimumSize = Vector2.One * size,
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        MouseFilter = MouseFilterEnum.Ignore
    });

    private static void Divider(Control parent) => Add(parent, new ColorRect
    {
        Color = Border, CustomMinimumSize = new Vector2(1, 0), MouseFilter = MouseFilterEnum.Ignore
    });

    private Label Text(Control parent, string value, int size, Color tint, bool bold = false)
    {
        var label = Add(parent, new Label { Text = value, Modulate = tint, MouseFilter = MouseFilterEnum.Ignore });
        if (bold) label.AddThemeFontOverride("font", _bold);
        label.AddThemeFontSizeOverride("font_size", size);
        return label;
    }
}
