namespace SimpleClickIt.UI;

/// <summary>
/// Draws the steps of a flow chart from top to bottom. What can happen in a step stands in boxes beside it, or below it in a narrow window.
/// Each box can hold any widgets.
/// </summary>
internal sealed class FlowChart
{
    private static readonly Vector4 StepColor = new(0.45f, 0.7f, 1f, 1f);
    private static readonly Vector4 QuestionColor = new(1f, 0.65f, 0.25f, 1f);
    private static readonly Vector4 BranchColor = new(0.6f, 0.6f, 0.6f, 1f);
    private static readonly Vector4 BoxColor = new(1f, 1f, 1f, 0.03f);
    private const float Thickness = 2f;

    // In letter heights, so that it fits any font size.
    private const float NarrowWidth = 62f, LeastBranchWidth = 25f, MostBranchWidth = 36f;
    private const float Margin = 2.2f, Gap = 3f, ArrowHeight = 2f, HeadSize = 0.45f;

    private readonly Dictionary<int, RectangleF> _steps = [];
    private int _number;
    private bool _isNarrow;

    private static float Em => ImGui.GetFontSize();

    private static ImDrawListPtr Lines => ImGui.GetWindowDrawList();

    public void Begin()
    {
        _steps.Clear();
        _number = 0;
    }

    /// <param name="isQuestion">Whether it goes on in different ways from here.</param>
    /// <param name="branches">What else can happen than going on with the next step.</param>
    public void Step(string title, bool isQuestion, Action draw, params ReadOnlySpan<(string Title, Action Draw)> branches)
    {
        _number++;
        float left = ImGui.GetCursorPosX() + Margin * Em, width = ImGui.GetContentRegionAvail().X - Margin * Em;
        bool isNarrow = _isNarrow = width < NarrowWidth * Em;
        float branchWidth = isNarrow ? width - Gap * Em : Math.Clamp(width * 0.4f, LeastBranchWidth * Em, MostBranchWidth * Em);

        ImGui.SetCursorPosX(left);
        RectangleF box = Box($"Step{_number}", $"{_number}.  {title}", isQuestion ? QuestionColor : StepColor,
            isNarrow || branches.Length == 0 ? width : width - branchWidth - Gap * Em, draw);
        _steps[_number] = box;
        if (branches.Length == 0)
            return;

        if (!isNarrow)
            ImGui.SameLine(0, Gap * Em);
        ImGui.BeginGroup();
        for (int i = 0; i < branches.Length; i++)
        {
            if (isNarrow)
                ImGui.SetCursorPosX(left + Gap * Em);
            RectangleF branch = Box($"Step{_number}Branch{i}", branches[i].Title, BranchColor, branchWidth, branches[i].Draw);
            float y = branch.Top + Em;
            if (isNarrow)
                Connect(BranchColor, new Vector2(box.Left + Em, box.Bottom), new Vector2(box.Left + Em, y), new Vector2(branch.Left, y));
            else
            {
                float from = Math.Min(y, box.Bottom - Em), middle = (box.Right + branch.Left) / 2;
                Connect(BranchColor, new Vector2(box.Right, from), new Vector2(middle, from), new Vector2(middle, y), new Vector2(branch.Left, y));
            }
        }
        ImGui.EndGroup();
    }

    /// <summary>The way from the last step to the next one.</summary>
    public void Down(string label)
    {
        // Boxes beside the step can reach further down than the step itself. In a narrow window they are in the way.
        float x = _steps[_number].Left + 2 * Em;
        Vector2 top = ImGui.GetCursorScreenPos();
        float height = ArrowHeight * Em;
        Connect(StepColor, new Vector2(x, _isNarrow ? top.Y : _steps[_number].Bottom), new Vector2(x, top.Y + height));
        ImGui.SetCursorScreenPos(new Vector2(x + Em, top.Y + (height - Em) / 2));
        Widgets.Text(label, StepColor, wrap: false);
        ImGui.SetCursorScreenPos(top);
        ImGui.Dummy(new Vector2(1, height));
    }

    /// <summary>A line from the last step back up to an earlier one, along the left side.</summary>
    public void Back(int step)
    {
        RectangleF from = _steps[_number], to = _steps[step];
        float x = from.Left - Margin * Em / 2;
        Connect(StepColor, new Vector2(from.Left, from.Top + Em), new Vector2(x, from.Top + Em), new Vector2(x, to.Top + Em), new Vector2(to.Left, to.Top + Em));
    }

    private static RectangleF Box(string id, string title, Vector4 color, float width, Action draw)
    {
        ImGui.PushStyleColor(ImGuiCol.ChildBg, BoxColor);
        ImGui.PushStyleColor(ImGuiCol.Border, color with { W = 0.6f });
        // Also drawn while it is out of sight, because its height depends on what is in it.
        ImGui.BeginChild(id, new Vector2(width, 0), ImGuiChildFlags.Borders | ImGuiChildFlags.AutoResizeY | ImGuiChildFlags.AlwaysAutoResize);
        ImGui.PopStyleColor(2);
        Widgets.RichText(title, color);
        draw();
        ImGui.EndChild();
        Vector2 from = ImGui.GetItemRectMin(), to = ImGui.GetItemRectMax();
        return new RectangleF(from.X, from.Y, to.X - from.X, to.Y - from.Y);
    }

    /// <summary>A line through all points with an arrow head at the last one.</summary>
    private static void Connect(Vector4 color, params ReadOnlySpan<Vector2> points)
    {
        uint ink = ImGui.GetColorU32(color);
        for (int i = 1; i < points.Length; i++)
            Lines.AddLine(points[i - 1], points[i], ink, Thickness);
        Vector2 way = points[^1] - points[^2];
        if (way == Vector2.Zero)
            return;
        Vector2 along = Vector2.Normalize(way) * HeadSize * Em, side = new Vector2(-along.Y, along.X) * 0.7f;
        Lines.AddTriangleFilled(points[^1], points[^1] - along + side, points[^1] - along - side, ink);
    }
}
