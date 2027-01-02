namespace SimpleClickIt.UI;

/// <summary>Small building blocks of the settings menu. Names can come from the user, so text is never passed on as a format.</summary>
internal static class Widgets
{
    public static readonly Vector4 ClickColor = new(0.4f, 0.8f, 0.4f, 1f);
    public static readonly Vector4 DontClickColor = new(0.8f, 0.4f, 0.4f, 1f);
    public static readonly Vector4 ClickHeader = new(0.2f, 0.6f, 0.2f, 0.3f);
    public static readonly Vector4 DontClickHeader = new(0.6f, 0.2f, 0.2f, 0.3f);
    public static readonly Vector4 HelpColor = new(0.95f, 0.85f, 0.35f, 1f);
    public static readonly Vector4 NoteColor = new(0.7f, 0.7f, 0.7f, 1f);
    public static readonly Vector4 ErrorColor = new(1f, 0.4f, 0.4f, 1f);

    // Each a little lighter than the one before: a closed mechanic, a section, and the mechanic that is open.
    public static readonly Vector4 MechanicBar = new(1f, 1f, 1f, 0.05f);
    public static readonly Vector4 SectionBar = new(1f, 1f, 1f, 0.11f);
    public static readonly Vector4 OpenMechanicBar = new(1f, 1f, 1f, 0.22f);

    private static readonly Vector4 NothingToMoveColor = new(1f, 1f, 1f, 0.2f);

    public const float OutlineWidth = 2f;

    private const float ArrowWidth = 28f;
    private const float TipWidth = 460f;
    private const float SliderWidth = 300f;

    // The text field that is being typed in. Its text is only used once the user is done with it.
    private static string? _activeField;
    private static string _activeText = "";
    private static string _activeSavedText = "";
    private static Action<string>? _setActive;
    private static int _framesSinceDrawn;

    /// <summary>A field that was not drawn for this many frames is no longer on screen.</summary>
    private const int LeftAfterFrames = 3;

    // What was copied last. Its hint says so for a moment.
    private const int CopiedMs = 1_500;
    private static string? _copiedId;
    private static long _copiedUntil;

    public static void Text(string text, Vector4 color, bool wrap = true)
    {
        ImGui.PushStyleColor(ImGuiCol.Text, color);
        if (wrap)
            ImGui.PushTextWrapPos(0f);
        ImGui.TextUnformatted(text);
        if (wrap)
            ImGui.PopTextWrapPos();
        ImGui.PopStyleColor();
    }

    /// <summary>Wrapped text in which **this** is bold. There is no bold font, so those words are drawn twice, a little apart, and in the brighter normal colour.</summary>
    public static void RichText(string text, Vector4 color)
    {
        ImDrawListPtr list = ImGui.GetWindowDrawList();
        Vector2 corner = ImGui.GetCursorScreenPos(), at = corner;
        float width = ImGui.GetContentRegionAvail().X, space = ImGui.CalcTextSize(" ").X, line = ImGui.GetTextLineHeight();
        uint normal = ImGui.GetColorU32(color), bright = ImGui.GetColorU32(ImGuiCol.Text);
        string[] parts = text.Split("**");
        for (int i = 0; i < parts.Length; i++)
        {
            bool isBold = i % 2 == 1;
            string[] words = parts[i].Split(' ');
            for (int k = 0; k < words.Length; k++)
            {
                if (k > 0)
                    at.X += space;
                if (words[k].Length == 0)
                    continue;
                float length = ImGui.CalcTextSize(words[k]).X;
                // A full stop right behind a bold word stays with it.
                if (at.X + length > corner.X + width && at.X > corner.X && (k > 0 || isBold))
                    at = new Vector2(corner.X, at.Y + line);
                list.AddText(at, isBold ? bright : normal, words[k]);
                if (isBold)
                    list.AddText(at + Vector2.UnitX, bright, words[k]);
                at.X += length;
            }
        }
        ImGui.Dummy(new Vector2(width, at.Y + line - corner.Y));
    }

    /// <summary>Shows a hint while the last widget is hovered.</summary>
    public static void HoverTip(string? tip)
    {
        if (string.IsNullOrWhiteSpace(tip) || !ImGui.IsItemHovered())
            return;
        ImGui.BeginTooltip();
        ImGui.PushTextWrapPos(TipWidth);
        ImGui.TextUnformatted(tip);
        ImGui.PopTextWrapPos();
        ImGui.EndTooltip();
    }

    /// <summary>Puts a (?) with a hint behind the last widget.</summary>
    public static void Tip(string? tip)
    {
        if (string.IsNullOrWhiteSpace(tip))
            return;
        ImGui.SameLine();
        ImGui.TextDisabled("(?)");
        HoverTip(tip);
    }

    /// <summary>Text that is copied to the clipboard with a click.</summary>
    public static void CopyText(string text, string id, string tip)
    {
        if (ImGui.Selectable($"{text}##{id}"))
        {
            ImGui.SetClipboardText(text);
            (_copiedId, _copiedUntil) = (id, Clock.Now + CopiedMs);
        }
        HoverTip(_copiedId == id && Clock.Now < _copiedUntil ? "Copied" : tip);
    }

    public static void Toggle(string label, ToggleNode node, string tip)
    {
        bool value = node.Value;
        if (ImGui.Checkbox(label, ref value))
            node.Value = value;
        Tip(tip);
    }

    public static bool Checkbox(string label, bool value, Action<bool> set, string? tip = null)
    {
        bool changed = ImGui.Checkbox(label, ref value);
        if (changed)
            set(value);
        Tip(tip);
        return changed;
    }

    public static void Slider(string label, RangeNode<int> node, string tip, string format = "%d", float width = SliderWidth)
    {
        int value = node.Value;
        ImGui.SetNextItemWidth(width);
        if (ImGui.SliderInt(label, ref value, node.Min, node.Max, format))
            node.Value = Math.Clamp(value, node.Min, node.Max);
        Tip(tip);
    }

    /// <summary>A slider for a part of something, such as the width of the window.</summary>
    public static void PercentSlider(string label, RangeNode<float> node, string tip)
    {
        float value = node.Value;
        ImGui.SetNextItemWidth(SliderWidth);
        if (ImGui.SliderFloat(label, ref value, node.Min, node.Max, "%.1f%%"))
            node.Value = Math.Clamp(value, node.Min, node.Max);
        Tip(tip);
    }

    /// <summary>A checkbox with the slider that belongs to it behind it.</summary>
    public static void ToggleSlider(string label, ToggleNode toggle, RangeNode<int> node, string format, string tip)
    {
        bool on = toggle.Value;
        if (ImGui.Checkbox(label, ref on))
            toggle.Value = on;
        ImGui.SameLine();
        int value = node.Value;
        ImGui.SetNextItemWidth(200f);
        if (ImGui.SliderInt($"##{label}Value", ref value, node.Min, node.Max, format))
            node.Value = Math.Clamp(value, node.Min, node.Max);
        Tip(tip);
    }

    /// <summary>A coloured square that opens a colour picker.</summary>
    public static void ColorPicker(string id, ColorNode node)
    {
        Color color = node.Value;
        Vector4 value = new Vector4(color.R, color.G, color.B, color.A) / 255f;
        if (!ImGui.ColorEdit4($"##{id}", ref value, ImGuiColorEditFlags.NoInputs | ImGuiColorEditFlags.AlphaBar | ImGuiColorEditFlags.AlphaPreviewHalf))
            return;
        value = Vector4.Clamp(value, Vector4.Zero, Vector4.One) * 255f;
        node.Value = Color.FromArgb((int)MathF.Round(value.W), (int)MathF.Round(value.X), (int)MathF.Round(value.Y), (int)MathF.Round(value.Z));
    }

    public static void Hotkey(string label, HotkeyNodeV2 node, string tip)
    {
        node.DrawPickerButton(label);
        Tip(tip);
    }

    /// <summary>A text field whose text is taken over when the user leaves it, instead of with every letter.</summary>
    public static void TextField(string label, string id, string? value, Action<string> set, string? tip = null, float width = 0, int lines = 1)
    {
        string text = _activeField == id ? _activeText : value ?? "";
        width = width > 0 ? width : Math.Max(120f, Math.Min(600f, ImGui.GetContentRegionAvail().X - 180f));
        if (lines > 1)
            ImGui.InputTextMultiline($"{label}##{id}", ref text, 8000, new Vector2(width, ImGui.GetTextLineHeight() * lines + 8f));
        else
        {
            ImGui.SetNextItemWidth(width);
            ImGui.InputText($"{label}##{id}", ref text, 1000);
        }

        if (ImGui.IsItemActive())
        {
            // Going straight to a field that is drawn earlier would otherwise lose what was typed in the last one.
            if (_activeField != id)
                ApplyField();
            (_activeField, _activeText, _activeSavedText, _setActive, _framesSinceDrawn) = (id, text, value ?? "", set, 0);
        }
        else if (_activeField == id)
        {
            // Not what was typed last, because Escape puts the old text back.
            _activeText = text;
            ApplyField();
        }
        Tip(tip);
    }

    /// <summary>Takes over the text of the field that is being typed in.</summary>
    public static void ApplyField()
    {
        (string? field, Action<string>? set) = (_activeField, _setActive);
        (_activeField, _setActive) = (null, null);
        if (field != null && _activeText != _activeSavedText)
            set?.Invoke(_activeText);
    }

    /// <summary>Call this every frame. A field can go away while it is being typed in, such as when the menu is closed.</summary>
    public static void ApplyLeftField()
    {
        if (_activeField != null && ++_framesSinceDrawn > LeftAfterFrames)
            ApplyField();
    }

    /// <summary>A search field with a button to empty it.</summary>
    public static void Search(string id, ref string text)
    {
        ImGui.SetNextItemWidth(SliderWidth);
        ImGui.InputTextWithHint($"##{id}", "Search", ref text, 200);
        ImGui.SameLine();
        if (ImGui.Button($"Clear##{id}Clear"))
            text = "";
    }

    /// <summary>A button that asks before it does something that cannot be undone.</summary>
    public static bool ConfirmButton(string label, string id, string question)
    {
        if (ImGui.Button($"{label}##{id}"))
            ImGui.OpenPopup($"Confirm{id}");
        bool confirmed = false;
        if (ImGui.BeginPopup($"Confirm{id}"))
        {
            ImGui.TextUnformatted(question);
            if (ImGui.Button($"{label}##{id}Yes"))
            {
                confirmed = true;
                ImGui.CloseCurrentPopup();
            }
            ImGui.SameLine();
            if (ImGui.Button($"Cancel##{id}No"))
                ImGui.CloseCurrentPopup();
            ImGui.EndPopup();
        }
        return confirmed;
    }

    /// <summary>Fills the background of the row that is drawn next, over the width of the table cell.</summary>
    /// <param name="overhang">How far it sticks out on both sides.</param>
    public static void Bar(Vector4 color, float overhang = 0)
    {
        Vector2 corner = ImGui.GetCursorScreenPos();
        Vector2 size = new(ImGui.GetContentRegionAvail().X, ImGui.GetFrameHeight());
        Vector2 sides = new(overhang, 0);
        ImGui.GetWindowDrawList().AddRectFilled(corner - sides, corner + size + sides, ImGui.GetColorU32(color));
    }

    /// <summary>Draws the sides and bottom of a box around the rows that are drawn next in a table cell. The <see cref="Bar"/> in the table row above is its top.</summary>
    public static void OutlineBelowBar(Vector4 color, int rows)
    {
        // The space between two table rows is the padding of both.
        Vector2 topLeft = ImGui.GetCursorScreenPos() - new Vector2(0, ImGui.GetStyle().CellPadding.Y * 2);
        Vector2 bottomRight = ImGui.GetCursorScreenPos() + new Vector2(ImGui.GetContentRegionAvail().X, rows * ImGui.GetFrameHeightWithSpacing() + OutlineWidth);
        uint fill = ImGui.GetColorU32(color);
        ImDrawListPtr list = ImGui.GetWindowDrawList();
        list.AddRectFilled(topLeft, new Vector2(topLeft.X + OutlineWidth, bottomRight.Y), fill);
        list.AddRectFilled(new Vector2(bottomRight.X - OutlineWidth, topLeft.Y), bottomRight, fill);
        list.AddRectFilled(new Vector2(topLeft.X + OutlineWidth, bottomRight.Y - OutlineWidth), new Vector2(bottomRight.X - OutlineWidth, bottomRight.Y), fill);
    }

    /// <summary>A row in the Click or Don't Click column, with the arrow that moves it to the other one.</summary>
    /// <param name="inClick">Which of the two columns it is in.</param>
    /// <param name="moveTip">Hint for the arrow.</param>
    /// <param name="canMove">With nothing to move, a grey button takes the place of the arrow.</param>
    /// <param name="arrowInset">How far the arrow of the Click column stays away from the right edge.</param>
    public static (bool Moved, bool Clicked) TransferRow(string label, string id, bool inClick, string moveTip, string? tip = null, Vector4? color = null,
        bool canMove = true, float arrowInset = 0)
    {
        bool moved = false;
        if (!inClick)
        {
            moved = MoveButton("<-", id, canMove, moveTip);
            ImGui.SameLine();
        }
        ImGui.AlignTextToFramePadding();

        float start = ImGui.GetCursorPosX();
        float spacing = ImGui.GetStyle().ItemSpacing.X;
        float space = ImGui.GetContentRegionAvail().X - (inClick ? ArrowWidth + spacing + arrowInset : 0);
        float width = Math.Max(1f, string.IsNullOrWhiteSpace(tip) ? space : Math.Min(space - ImGui.CalcTextSize("(?)").X - spacing, ImGui.CalcTextSize(label).X));
        ImGui.PushStyleColor(ImGuiCol.Text, color ?? (inClick ? ClickColor : DontClickColor));
        bool clicked = ImGui.Selectable($"{label}##{id}", false, ImGuiSelectableFlags.None, new Vector2(width, 0));
        ImGui.PopStyleColor();
        Tip(tip);
        if (inClick)
        {
            ImGui.SameLine();
            ImGui.SetCursorPosX(start + Math.Max(0, space) + spacing);
            moved = MoveButton("->", id, canMove, moveTip);
        }
        return (moved, clicked);
    }

    private static bool MoveButton(string arrow, string id, bool canMove, string tip)
    {
        Vector2 size = new(ArrowWidth, 0);
        if (canMove)
        {
            bool moved = ImGui.Button($"{arrow}##{id}Move", size);
            HoverTip(tip);
            return moved;
        }
        ImGui.PushStyleColor(ImGuiCol.Button, NothingToMoveColor);
        ImGui.BeginDisabled();
        ImGui.Button($"-##{id}Move", size);
        ImGui.EndDisabled();
        ImGui.PopStyleColor();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip("Nothing to move");
        return false;
    }

    public static bool Matches(string search, params ReadOnlySpan<string?> texts)
    {
        if (string.IsNullOrWhiteSpace(search))
            return true;
        foreach (string? text in texts)
        {
            if (text?.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) == true)
                return true;
        }
        return false;
    }
}
