using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace CAM_Calculate;

public enum VoltageStepType
{
    Increase,
    Decrease,
    Wait
}

public class VoltageStep : INotifyPropertyChanged
{
    private string _value = string.Empty;
    private int _index;

    public VoltageStep(VoltageStepType type) => Type = type;

    public VoltageStepType Type { get; }

    public int Index
    {
        get => _index;
        set
        {
            if (_index != value)
            {
                _index = value;
                OnPropertyChanged();
            }
        }
    }

    public string Value
    {
        get => _value;
        set
        {
            if (_value != value)
            {
                _value = value;
                OnPropertyChanged();
            }
        }
    }

    public string TypeName => Type switch
    {
        VoltageStepType.Increase => "SPT H",
        VoltageStepType.Decrease => "SPT L",
        _ => "WAIT"
    };

    public string Unit => Type == VoltageStepType.Wait ? "мс" : "В";

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}