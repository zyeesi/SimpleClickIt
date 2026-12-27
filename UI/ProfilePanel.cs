using SimpleClickIt.Mechanics;

namespace SimpleClickIt.UI;

/// <summary>Whole mechanics setups, saved under a name and shared as text or as files.</summary>
internal sealed class ProfilePanel(MechanicStore store)
{
    private string _selected = "";
    private string _newName = "";
    private string _message = "";

    /// <summary>True when the mechanics were replaced.</summary>
    public bool Draw()
    {
        if (!ImGui.CollapsingHeader("Profiles"))
            return false;
        bool replaced = false;
        ImGui.Indent();
        IReadOnlyList<string> names = store.ProfileNames;
        if (!names.Contains(_selected))
            _selected = names.Count > 0 ? names[0] : "";

        ImGui.SetNextItemWidth(300f);
        if (ImGui.BeginCombo("##Profile", _selected.Length > 0 ? _selected : "No profiles yet"))
        {
            foreach (string name in names)
            {
                if (ImGui.Selectable($"{name}##Profile{name}", name == _selected))
                    _selected = name;
            }
            ImGui.EndCombo();
        }

        if (_selected.Length > 0)
        {
            ImGui.SameLine();
            if (Widgets.ConfirmButton("Load", "ProfileLoad", $"Replace all mechanics with \"{_selected}\"? The current ones are kept as \"{MechanicStore.ReplacedProfileName}\"."))
            {
                replaced = store.LoadProfile(_selected, out string problem);
                _message = replaced ? $"Loaded \"{_selected}\"." : $"Not loaded: {problem}";
            }
            ImGui.SameLine();
            if (Widgets.ConfirmButton("Overwrite", "ProfileOverwrite", $"Save the current mechanics over \"{_selected}\"?"))
                Save(_selected);
            ImGui.SameLine();
            if (Widgets.ConfirmButton("Delete", "ProfileDelete", $"Delete the profile \"{_selected}\"?"))
                store.DeleteProfile(_selected);
        }

        ImGui.SetNextItemWidth(300f);
        ImGui.InputTextWithHint("##ProfileName", "Name of a new profile", ref _newName, 80);
        ImGui.SameLine();
        bool taken = names.Contains(_newName.Trim(), StringComparer.OrdinalIgnoreCase);
        ImGui.BeginDisabled(string.IsNullOrWhiteSpace(_newName) || taken);
        if (ImGui.Button("Save as New"))
        {
            Save(_newName);
            _newName = "";
        }
        ImGui.EndDisabled();

        if (ImGui.Button("Export to Clipboard"))
        {
            ImGui.SetClipboardText(store.Export(_selected.Length > 0 ? _selected : "SimpleClickIt"));
            _message = "The current mechanics are on the clipboard.";
        }
        Widgets.Tip("Copies the current mechanics as JSON, to share or to keep.");
        ImGui.SameLine();
        if (ImGui.Button("Import from Clipboard"))
        {
            string? name = store.Import(ImGui.GetClipboardTextS(), out string problem);
            _message = name != null ? $"Imported as \"{name}\". Load it to use it." : $"Not imported: {problem}";
            _selected = name ?? _selected;
        }
        Widgets.Tip("Adds exported JSON as a new profile. Nothing changes until you load it.");
        ImGui.SameLine();
        if (ImGui.Button("Open Folder##Profiles"))
            MechanicsTab.OpenFolder(store.ProfilesFolder);
        Widgets.Tip("Each profile is a JSON file. Files that you put in there show up here after Refresh.");
        ImGui.SameLine();
        if (ImGui.Button("Refresh"))
            store.RefreshProfiles();
        if (_message.Length > 0)
            Widgets.Text(_message, Widgets.HelpColor);
        ImGui.Unindent();
        return replaced;
    }

    private void Save(string name) => _message = store.SaveProfile(name) ? $"Saved \"{name.Trim()}\"." : "The profile could not be saved.";
}
