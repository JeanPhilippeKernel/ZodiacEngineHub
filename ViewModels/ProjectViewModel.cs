using Panzerfaust.Models;
using Panzerfaust.Service;
using ReactiveUI;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reactive;
using System.Reactive.Linq;
using System.Reactive.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace Panzerfaust.ViewModels
{
    internal class ProjectViewModel : ViewModelBase
    {
        private readonly Project _project;
        private readonly IProjectService _projectService;
        private readonly IEngineService _engineService;
        private Interaction<string, bool>? _deleteProjectInteraction;
        private Interaction<EnginePickerViewModel, InstalledEngineViewModel?>? _enginePickerInteraction;
        private Interaction<GpuPickerViewModel, GpuChoice?>? _gpuPickerInteraction;
        private System.Collections.ObjectModel.ObservableCollection<InstalledEngineViewModel>? _installedEngines;
        private bool _isChoosingLaunchOptions;

        private string _name;
        public string Name
        {
            get => _name;
            private set => this.RaiseAndSetIfChanged(ref _name, value);
        }

        public string Path => _project.Fullpath;
        public string UpdatedDate => _project.UpdateDate.ToShortDateString();
        public string CreatedDate => _project.CreationDate.ToShortDateString();
        public string ProjectSize => GetProjectSize();

        public string? ThumbnailPath
        {
            get
            {
                var thumb = System.IO.Path.Combine(_project.Fullpath, "thumbnail.png");
                return System.IO.File.Exists(thumb) ? thumb : null;
            }
        }

        private string? _preferredEngineVersion;
        public string? PreferredEngineVersion
        {
            get => _preferredEngineVersion;
            private set => this.RaiseAndSetIfChanged(ref _preferredEngineVersion, value);
        }

        private bool _isRenaming;
        public bool IsRenaming
        {
            get => _isRenaming;
            private set => this.RaiseAndSetIfChanged(ref _isRenaming, value);
        }

        private string _pendingName = string.Empty;
        public string PendingName
        {
            get => _pendingName;
            set => this.RaiseAndSetIfChanged(ref _pendingName, value);
        }

        private bool? _luaGameplayEnabled;
        public bool? LuaGameplayEnabled
        {
            get => _luaGameplayEnabled;
            private set
            {
                this.RaiseAndSetIfChanged(ref _luaGameplayEnabled, value);
                this.RaisePropertyChanged(nameof(LuaGameplayAction));
            }
        }

        public string LuaGameplayAction => LuaGameplayEnabled == true ? "Disable Lua gameplay" : "Enable Lua gameplay";

        private string _luaGameplayStatus = string.Empty;
        public string LuaGameplayStatus
        {
            get => _luaGameplayStatus;
            private set => this.RaiseAndSetIfChanged(ref _luaGameplayStatus, value);
        }

        private bool _isSavingLuaGameplay = false;

        public ReactiveCommand<Unit, Unit> OpenProjectCommand { get; }
        public ReactiveCommand<Unit, Unit> ChooseGpuCommand { get; }
        public ReactiveCommand<Unit, Unit> DeleteProjectCommand { get; }
        public ReactiveCommand<Unit, Unit> ShowInfoCommand { get; }
        public ReactiveCommand<Unit, Unit> ClearPreferredEngineCommand { get; }
        public ReactiveCommand<Unit, Unit> OpenLocationCommand { get; }
        public ReactiveCommand<Unit, Unit> BeginRenameCommand { get; }
        public ReactiveCommand<Unit, Unit> ConfirmRenameCommand { get; }
        public ReactiveCommand<Unit, Unit> CancelRenameCommand { get; }
        public ReactiveCommand<Unit, Unit> ToggleLuaGameplayCommand { get; }

        public ProjectViewModel(Project p, IProjectService projectService, IEngineService engineService,
            Interaction<string, bool>? deleteInteraction = null,
            Interaction<EnginePickerViewModel, InstalledEngineViewModel?>? enginePickerInteraction = null,
            System.Collections.ObjectModel.ObservableCollection<InstalledEngineViewModel>? installedEngines = null,
            Interaction<GpuPickerViewModel, GpuChoice?>? gpuPickerInteraction = null)
        {
            _project = p;
            _projectService = projectService;
            _engineService = engineService;
            _deleteProjectInteraction = deleteInteraction;
            _enginePickerInteraction = enginePickerInteraction;
            _gpuPickerInteraction = gpuPickerInteraction;
            _installedEngines = installedEngines;
            _preferredEngineVersion = p.PreferredEngineVersion;
            _name = p.Name;
            ToggleLuaGameplayCommand = ReactiveCommand.CreateFromTask(OnToggleLuaGameplay,
                this.WhenAnyValue(x => x.LuaGameplayEnabled).Select(enabled => enabled.HasValue));
            OpenProjectCommand = ReactiveCommand.CreateFromTask(OnOpenProjectCommand,
                ToggleLuaGameplayCommand.IsExecuting.Select(saving => !saving));
            ChooseGpuCommand = ReactiveCommand.CreateFromTask(() => RunGpuFlowAsync(launch: false));
            OpenProjectCommand.ThrownExceptions.Subscribe(ex =>
                MessageBus.Current.SendMessage<(string, string)>((Message.ToastErrorAction, $"Failed to open project: {ex.Message}")));
            DeleteProjectCommand = ReactiveCommand.CreateFromTask(OnDeleteProjectCommand);
            ShowInfoCommand = ReactiveCommand.CreateFromTask(OnShowInfo);
            ClearPreferredEngineCommand = ReactiveCommand.CreateFromTask(OnClearPreferredEngine);
            OpenLocationCommand = ReactiveCommand.Create(OnOpenLocation);
            BeginRenameCommand = ReactiveCommand.Create(() => { PendingName = _name; IsRenaming = true; });
            CancelRenameCommand = ReactiveCommand.Create(() => { IsRenaming = false; });

            var canConfirm = this.WhenAnyValue(x => x.PendingName)
                .Select(n => !string.IsNullOrWhiteSpace(n) && n != _name);
            ConfirmRenameCommand = ReactiveCommand.CreateFromTask(OnConfirmRename, canConfirm);
        }

        private async Task OnShowInfo()
        {
            MessageBus.Current.SendMessage<(string, ProjectViewModel)>((Message.ShowInfoAction, this));
            if (_isSavingLuaGameplay)
            {
                return;
            }

            LuaGameplayEnabled = null;
            LuaGameplayStatus = "Reading project configuration…";
            try
            {
                var enabled = await _projectService.ReadLuaGameplayAsync(_project);
                LuaGameplayEnabled = enabled;
                LuaGameplayStatus = enabled ? "Enabled" : "Disabled";
            }
            catch (Exception ex)
            {
                LuaGameplayStatus = $"Could not read Lua gameplay setting: {ex.Message}";
            }
        }

        private async Task OnToggleLuaGameplay()
        {
            if (LuaGameplayEnabled is not bool enabled || _isSavingLuaGameplay)
            {
                return;
            }

            _isSavingLuaGameplay = true;
            LuaGameplayStatus = "Saving…";
            try
            {
                await _projectService.SetLuaGameplayAsync(_project, !enabled);
                LuaGameplayEnabled = !enabled;
                LuaGameplayStatus = !enabled ? "Enabled" : "Disabled";
            }
            catch (Exception ex)
            {
                LuaGameplayStatus = $"Still {(enabled ? "enabled" : "disabled")}. Save failed: {ex.Message}";
            }
            finally
            {
                _isSavingLuaGameplay = false;
            }
        }

        public void SetRemovalInteraction(Interaction<string, bool> interaction) => _deleteProjectInteraction = interaction;

        public void SetEnginePickerInteraction(
            Interaction<EnginePickerViewModel, InstalledEngineViewModel?> interaction,
            System.Collections.ObjectModel.ObservableCollection<InstalledEngineViewModel> engines,
            Interaction<GpuPickerViewModel, GpuChoice?> gpuPickerInteraction)
        {
            _enginePickerInteraction = interaction;
            _installedEngines = engines;
            _gpuPickerInteraction = gpuPickerInteraction;
        }

        private async Task OnDeleteProjectCommand()
        {
            if (_deleteProjectInteraction == null) { return; }

            var result = await _deleteProjectInteraction.Handle(_project.Name).ToTask();
            if (result)
            {
                await _projectService.DeleteAsync(_project);
                MessageBus.Current.SendMessage<(string, ProjectViewModel)>((Message.DeleteAction, this));
            }
        }

        private Task OnOpenProjectCommand() => RunGpuFlowAsync(launch: true);

        private async Task RunGpuFlowAsync(bool launch)
        {
            if (_isChoosingLaunchOptions || (!launch && _gpuPickerInteraction == null))
            {
                return;
            }
            _isChoosingLaunchOptions = true;
            try
            {
                string? enginePath = null;
                if (_enginePickerInteraction != null && _installedEngines != null)
                {
                    var pinned = _installedEngines.FirstOrDefault(e => e.Version == _preferredEngineVersion);
                    if (pinned == null)
                    {
                        pinned = await _enginePickerInteraction.Handle(new EnginePickerViewModel(_project.Name, _installedEngines)).ToTask();
                        if (pinned == null) return;
                        _project.PreferredEngineVersion = pinned.Version;
                        PreferredEngineVersion = pinned.Version;
                        await _projectService.SaveAsync(_project);
                    }
                    enginePath = pinned.BinaryPath;
                }

                var saved = _project.PreferredGpuId;
                var firstAutoLaunch = launch && saved == null && !_project.HasCompletedGpuSetup && _gpuPickerInteraction != null;
                if (launch && saved == null && !firstAutoLaunch)
                {
                    await _engineService.StartWithGpuAsync(_project.Fullpath, enginePath, null);
                    return;
                }

                GpuAdapterReport? report = null;
                string status;
                try
                {
                    report = await _engineService.ProbeGpusAsync(enginePath);
                    status = !report.Adapters.Any(adapter => adapter.Recommended)
                        ? "The editor did not detect a compatible GPU."
                        : launch && saved != null ? "The saved adapter is no longer available. Choose Auto or another adapter."
                        : "Choose which GPU this project should use on this computer.";
                }
                catch (Exception ex)
                {
                    status = ex.Message;
                }

                if (firstAutoLaunch && (report == null || report.Adapters.Count(adapter => adapter.Selectable && !adapter.IsSoftware) < 2))
                {
                    // Single-GPU systems and older editors open normally, without a prompt.
                    await _engineService.StartWithGpuAsync(_project.Fullpath, enginePath, null);
                    try
                    {
                        await SaveGpuPreferenceAsync(null);
                    }
                    catch (Exception ex)
                    {
                        MessageBus.Current.SendMessage<(string, string)>((Message.ToastErrorAction, $"Editor opened, but graphics setup could not be saved: {ex.Message}"));
                    }
                    return;
                }

                if (launch && report?.Adapters.Any(adapter => adapter.Selectable && adapter.Id == saved) == true)
                {
                    await _engineService.StartWithGpuAsync(_project.Fullpath, enginePath, saved);
                    return;
                }
                if (_gpuPickerInteraction == null)
                {
                    throw new InvalidOperationException(status);
                }
                var choice = await _gpuPickerInteraction.Handle(new GpuPickerViewModel(report, saved, status, launch)).ToTask();
                if (choice == null)
                {
                    return;
                }
                await SaveGpuPreferenceAsync(choice.Id);
                if (launch)
                {
                    await _engineService.StartWithGpuAsync(_project.Fullpath, enginePath, choice.Id);
                }
            }
            catch (Exception ex)
            {
                MessageBus.Current.SendMessage<(string, string)>((Message.ToastErrorAction, launch ? $"Failed to open project: {ex.Message}" : $"Failed to set graphics adapter: {ex.Message}"));
            }
            finally
            {
                _isChoosingLaunchOptions = false;
            }
        }

        private async Task SaveGpuPreferenceAsync(string? gpuId)
        {
            var previousId = _project.PreferredGpuId;
            var previousSetup = _project.HasCompletedGpuSetup;
            _project.PreferredGpuId = gpuId;
            _project.HasCompletedGpuSetup = true;
            try
            {
                await _projectService.SaveAsync(_project);
            }
            catch
            {
                _project.PreferredGpuId = previousId;
                _project.HasCompletedGpuSetup = previousSetup;
                throw;
            }
        }

        private async Task OnConfirmRename()
        {
            var trimmed = PendingName.Trim();
            if (string.IsNullOrEmpty(trimmed)) return;
            try
            {
                await _projectService.RenameAsync(_project, trimmed).ConfigureAwait(false);
                Name = trimmed;
                IsRenaming = false;
            }
            catch (Exception ex)
            {
                MessageBus.Current.SendMessage<(string, string)>((Message.ToastErrorAction, $"Rename failed: {ex.Message}"));
            }
        }

        private async Task OnClearPreferredEngine()
        {
            _project.PreferredEngineVersion = null;
            PreferredEngineVersion = null;
            await _projectService.SaveAsync(_project).ConfigureAwait(false);
        }

        private void OnOpenLocation()
        {
            try
            {
                if (!Directory.Exists(_project.Fullpath)) return;
                if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                    Process.Start("explorer.exe", $"\"{_project.Fullpath}\"");
                else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
                    Process.Start("open", $"\"{_project.Fullpath}\"");
                else
                    Process.Start("xdg-open", $"\"{_project.Fullpath}\"");
            }
            catch (Exception ex)
            {
                MessageBus.Current.SendMessage<(string, string)>((Message.ToastErrorAction, $"Could not open location: {ex.Message}"));
            }
        }

        private string GetProjectSize()
        {
            try
            {
                if (!Directory.Exists(_project.Fullpath)) return "N/A";
                long bytes = 0;
                foreach (var f in new DirectoryInfo(_project.Fullpath).EnumerateFiles("*", SearchOption.AllDirectories))
                    bytes += f.Length;
                return bytes switch
                {
                    < 1024 => $"{bytes} B",
                    < 1024 * 1024 => $"{bytes / 1024.0:F1} KB",
                    < 1024 * 1024 * 1024 => $"{bytes / (1024.0 * 1024):F1} MB",
                    _ => $"{bytes / (1024.0 * 1024 * 1024):F1} GB"
                };
            }
            catch
            {
                return "N/A";
            }
        }
    }
}
