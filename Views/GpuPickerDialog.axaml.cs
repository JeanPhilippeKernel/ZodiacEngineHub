using Avalonia.Controls;
using Avalonia.Interactivity;
using Panzerfaust.ViewModels;

namespace Panzerfaust.Views
{
    internal sealed partial class GpuPickerDialog : Window
    {
        public GpuPickerDialog() => InitializeComponent();

        private void OnCancel(object? sender, RoutedEventArgs e) => Close(null);

        private void OnConfirm(object? sender, RoutedEventArgs e)
        {
            if (DataContext is GpuPickerViewModel { Selected: { Available: true } choice })
            {
                Close(choice);
            }
        }
    }
}
