using System.IO;
using System.Windows.Input;
using NINA.Core.Utility;
using NINA.Profile;
using NINA.Profile.Interfaces;

namespace NinaJs;

/// <summary>The plugin's page among the installed plugins. NINA keeps these with the active profile.</summary>
public class Options : BaseINPC {
    const string Folder = "ScriptFolders", Net = "AllowNetwork", Disk = "AllowFiles";
    readonly IPluginOptionsAccessor store;

    /// <summary>What scripts may do is asked each time they try, so a change counts at once, also for a running script.</summary>
    public static bool NetworkAllowed { get; set; }
    public static bool FilesAllowed { get; set; }

    public Options(IPluginOptionsAccessor store, IProfileService? profile = null) {
        this.store = store; Take();
        if (profile != null) profile.ProfileChanged += (_, _) => { Take(); RaiseAllPropertiesChanged(); };
        AddCommand = new GalaSoft.MvvmLight.Command.RelayCommand(() => {
            var d = new Microsoft.Win32.OpenFolderDialog { Title = "Folder for scripts that others include", InitialDirectory = Directory.Exists(Includes.Library) ? Includes.Library : "" };
            if (d.ShowDialog() == true) Add(d.FolderName);
        });
        DefaultCommand = new GalaSoft.MvvmLight.Command.RelayCommand(() => ScriptFolders = "");
    }
    public ICommand AddCommand { get; } public ICommand DefaultCommand { get; }

    void Take() {
        try {
            Includes.Search = store.GetValueString(Folder, "") is { Length: > 0 } f ? f : Includes.Default;
            NetworkAllowed = store.GetValueBoolean(Net, false); FilesAllowed = store.GetValueBoolean(Disk, false);
        } catch (Exception e) { Logger.Error(e); NetworkAllowed = FilesAllowed = false; }
    }

    /// <summary>Like PATH: one folder, or several with semicolons between them. Empty means the default again.</summary>
    public string ScriptFolders {
        get => Includes.Search;
        set {
            var f = (value ?? "").Trim(); if (f.Trim(';', ' ', '"') == "") f = Includes.Default;
            store.SetValueString(Folder, string.Equals(f, Includes.Default, StringComparison.OrdinalIgnoreCase) ? "" : f); Includes.Search = f;
            RaisePropertyChanged(); RaisePropertyChanged(nameof(Note));
        }
    }
    /// <summary>What is wrong with the folders, or empty.</summary>
    public string Note => Includes.Problems(Includes.Search);
    public void Add(string folder) => ScriptFolders = ScriptFolders.TrimEnd(';', ' ') + ";" + (folder.Contains(';') ? $"\"{folder}\"" : folder);

    public bool AllowNetwork { get => NetworkAllowed; set { store.SetValueBoolean(Net, value); NetworkAllowed = value; RaisePropertyChanged(); } }
    public bool AllowFiles { get => FilesAllowed; set { store.SetValueBoolean(Disk, value); FilesAllowed = value; RaisePropertyChanged(); } }
}
