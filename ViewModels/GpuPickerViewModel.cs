using Panzerfaust.Models;
using ReactiveUI;
using System.Collections.Generic;
using System.Linq;

namespace Panzerfaust.ViewModels
{
    internal sealed record GpuChoice(string? Id, string Label, string Detail, bool Available)
    {
        public bool HasDetail => !string.IsNullOrWhiteSpace(Detail);
    }

    internal sealed class GpuPickerViewModel : ReactiveObject
    {
        public string Status { get; }
        private readonly bool _launch;
        public string ConfirmLabel => !_launch ? "Save Preference" : Selected?.Id == null ? "Launch with Auto" : "Apply and Open";
        public IReadOnlyList<GpuChoice> Choices { get; }
        public bool CanConfirm => Selected is { Available: true };

        private GpuChoice? _selected;
        public GpuChoice? Selected
        {
            get => _selected;
            set
            {
                this.RaiseAndSetIfChanged(ref _selected, value);
                this.RaisePropertyChanged(nameof(CanConfirm));
                this.RaisePropertyChanged(nameof(ConfirmLabel));
            }
        }

        public GpuPickerViewModel(GpuAdapterReport? report, string? saved, string status, bool launch)
        {
            var adapters = report?.Adapters ?? [];
            var preferred = adapters.FirstOrDefault(adapter => adapter.Recommended);
            var auto = new GpuChoice(null, preferred == null ? "Auto" : $"Auto — {preferred.Name} (recommended)", "Let the editor choose a compatible GPU at launch.", true);
            Choices = new[] { auto }.Concat(adapters.OrderByDescending(adapter => adapter.Recommended).Select(adapter =>
                new GpuChoice(adapter.Id, adapter.Name, adapter.Selectable ? (adapter.Recommended ? "Preferred by the editor" : "") : adapter.Reason, adapter.Selectable))).ToArray();
            _selected = saved == null ? auto : Choices.FirstOrDefault(choice => choice.Available && choice.Id == saved) ?? auto;
            Status = status;
            _launch = launch;
        }
    }
}
