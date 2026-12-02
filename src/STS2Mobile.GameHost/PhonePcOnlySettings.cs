using System.Collections.Generic;
using System.Linq;
using Godot;

namespace STS2Mobile.GameHost;

/// <summary>
/// Settings that do nothing on an iPad are shown greyed, disabled and labelled "(not on iPad)", not hidden (the same rule as the
/// Android port's PC_ONLY_SETTINGS in overlay/android_boot/boot.gd): Keyboard Only Mode, Limit FPS in Background, Upload Data,
/// the Feedback button, and Long Press Confirmations (which is also forced off: touch never holds the left button for the 0.5 s
/// End Turn needs, so with it on a turn could not be ended). Matched by the game's class name; the value is a name hint for the
/// row's label when the label is not in the control's own row. The game re-enables some controls, so they are checked again every
/// <see cref="CheckFrames"/> frames.
/// </summary>
internal sealed class PhonePcOnlySettings
{
    private const string Note = "  (not on iPad)";
    private const ulong CheckFrames = 30;
    private static readonly Color Grey = new(0.55f, 0.55f, 0.55f);
    private static readonly Dictionary<string, string> Types = new()
    {
        ["NKeyboardOnlyModeTickbox"] = "KeyboardOnlyModeHeader",
        ["NBackgroundModeTickbox"] = "",
        ["NUploadDataTickbox"] = "",
        ["NOpenFeedbackScreenButton"] = "",
        ["NLongPressConfirmationTickbox"] = "",
    };
    private static readonly HashSet<string> ForceOff = ["NLongPressConfirmationTickbox"];

    private readonly List<Node> _nodes = new();

    public void OnNodeAdded(Node node)
    {
        if (!Types.ContainsKey(node.GetType().Name)) return;
        _nodes.Add(node);
        node.Connect(Node.SignalName.Ready, Callable.From(() => Callable.From(() => Apply(node)).CallDeferred()),
            (uint)GodotObject.ConnectFlags.OneShot);
    }

    public void OnProcessFrame()
    {
        if (_nodes.Count == 0 || Engine.GetProcessFrames() % CheckFrames != 0) return;
        _nodes.RemoveAll(node => !GodotObject.IsInstanceValid(node));
        foreach (Node node in _nodes) Apply(node);
    }

    private static void Apply(Node node)
    {
        if (!GodotObject.IsInstanceValid(node) || !node.IsInsideTree()) return;
        string type = node.GetType().Name;
        if (ForceOff.Contains(type) && node.Get("IsTicked").AsBool()) node.Call("ForceToggleTick"); // the tickbox's own toggle, so the game saves it as off
        // Controls without their own Disable (the arrow selectors) take taps through their buttons.
        foreach (Node control in new[] { node }.Concat(Descendants(node)))
            if (control.HasMethod("Disable") && control.Get("IsEnabled").AsBool()) control.Call("Disable");
        if (node is CanvasItem item) item.Modulate = Grey;
        if (node is Control c)
        {
            c.MouseFilter = Control.MouseFilterEnum.Ignore;
            c.FocusMode = Control.FocusModeEnum.None;
        }
        if (FindLabel(node, Types[type]) is { } label)
        {
            label.Modulate = Grey;
            if (!label.Text.EndsWith(Note)) label.Text += Note; // the game re-localises labels (a language change)
        }
        else if (!node.HasMeta("sts2port_no_label"))
        {
            node.SetMeta("sts2port_no_label", true);
            GD.PushWarning("PC-only setting without a row label: " + node.GetPath());
        }
    }

    private static IEnumerable<Node> Descendants(Node node)
    {
        foreach (Node child in node.GetChildren())
        {
            yield return child;
            foreach (Node deeper in Descendants(child)) yield return deeper;
        }
    }

    /// <summary>A "Label" child of the row the control sits in, or, for controls laid out apart from their row, the row or label found by name.</summary>
    private static RichTextLabel? FindLabel(Node node, string hint)
    {
        Node? parent = node.GetParent();
        for (int i = 0; i < 3 && parent != null; i++, parent = parent.GetParent())
        {
            Node? found = hint == "" ? parent.GetNodeOrNull("Label") : parent.FindChild(hint, true, false);
            if (found != null && found is not RichTextLabel) found = found.GetNodeOrNull("Label");
            if (found is RichTextLabel label) return label;
        }
        return null;
    }
}
