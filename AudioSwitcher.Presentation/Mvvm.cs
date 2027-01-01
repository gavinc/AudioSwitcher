using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows.Input;

namespace AudioSwitcher.Presentation
{
    public interface IDispatcher
    {
        void Enqueue(Action action);
    }

    public sealed class ImmediateDispatcher : IDispatcher
    {
        public void Enqueue(Action action) => action();
    }

    public abstract class ObservableObject : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return false;
            field = value;
            OnPropertyChanged(propertyName);
            return true;
        }

        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    public sealed class RelayCommand : ICommand
    {
        private readonly Action<object?> execute;
        private readonly Func<object?, bool>? canExecute;

        public RelayCommand(Action execute, Func<bool>? canExecute = null)
            : this(_ => execute(), canExecute == null ? null : _ => canExecute()) { }

        public RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null)
        {
            this.execute = execute ?? throw new ArgumentNullException(nameof(execute));
            this.canExecute = canExecute;
        }

        public event EventHandler? CanExecuteChanged;
        public bool CanExecute(object? parameter) => canExecute?.Invoke(parameter) ?? true;
        public void Execute(object? parameter) => execute(parameter);
        public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }

    public sealed class AsyncRelayCommand : ICommand
    {
        private readonly Func<Task> execute;
        private readonly Func<bool>? canExecute;
        private bool running;

        public AsyncRelayCommand(Func<Task> execute, Func<bool>? canExecute = null)
        {
            this.execute = execute ?? throw new ArgumentNullException(nameof(execute));
            this.canExecute = canExecute;
        }

        public event EventHandler? CanExecuteChanged;
        public bool CanExecute(object? parameter) => !running && (canExecute?.Invoke() ?? true);

        public async void Execute(object? parameter)
        {
            if (!CanExecute(parameter)) return;
            running = true;
            RaiseCanExecuteChanged();
            try { await execute(); }
            finally
            {
                running = false;
                RaiseCanExecuteChanged();
            }
        }

        public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }

    public static class CollectionSync
    {
        // Updates an ObservableCollection<string> in-place without Clear() to prevent ComboBox selection loss / flicker.
        public static void SyncStrings(ObservableCollection<string> target, IList<string> source)
        {
            var desired = new HashSet<string>(source, StringComparer.OrdinalIgnoreCase);
            for (int i = target.Count - 1; i >= 0; i--)
            {
                if (!desired.Contains(target[i])) target.RemoveAt(i);
            }
            for (int i = 0; i < source.Count; i++)
            {
                var item = source[i];
                var existingIndex = IndexOfIgnoreCase(target, item);
                if (existingIndex < 0)
                    target.Insert(Math.Min(i, target.Count), item);
                else if (existingIndex != i && i < target.Count)
                    target.Move(existingIndex, i);
            }
        }

        private static int IndexOfIgnoreCase(IList<string> list, string value)
        {
            for (int i = 0; i < list.Count; i++)
                if (string.Equals(list[i], value, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }
    }

    public static class DeviceGlyphs
    {
        // Segoe MDL2 / Segoe Fluent Icons codepoints compatible with Windows 10 19045 and Windows 11.
        public static string ForKind(string? kind) => (kind ?? "").ToLowerInvariant() switch
        {
            "earbuds" => "",        // Headphone
            "earbuds-call" => "",   // Headset
            "headset" => "",        // Headset
            "headphones" => "",     // Headphone
            "speakerphone" => "",   // Speakers / Speakerphone
            "vr" => "",             // HMD / VR Headset
            "broadcast" => "",      // Microphone (processed)
            "mixer" => "",          // Equalizer / Mixer
            "monitor" => "",        // TVMonitor
            "digital" => "",        // Streaming / Digital
            "remote" => "",         // Game / Remote Play
            "webcam" => "",         // Video / Webcam
            "phone" => "",          // CellPhone
            "cable" => "",          // Connect / Cable
            "interface" => "",      // Audio Interface
            "microphone" => "",     // Microphone
            _ => ""                 // Volume / Speakers
        };
    }
}
