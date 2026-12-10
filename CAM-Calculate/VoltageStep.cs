using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace CAM_Calculate
{
    public enum VoltageStepType
    {
        Spt,
        Wait
    }

    public class VoltageStep : INotifyPropertyChanged
    {
        private string timeText = string.Empty;
        private string powerText = string.Empty;
        private int index;

        public event PropertyChangedEventHandler PropertyChanged;

        public VoltageStepType Type { get; }

        public string TypeName => Type == VoltageStepType.Spt ? "SPT" : "WAIT";

        public int Index
        {
            get => index;
            set
            {
                if (index == value)
                    return;
                index = value;
                OnPropertyChanged();
            }
        }

        public string TimeText
        {
            get => timeText;
            set
            {
                if (timeText == value)
                    return;
                timeText = value;
                OnPropertyChanged();
            }
        }

        public string PowerText
        {
            get => powerText;
            set
            {
                if (powerText == value)
                    return;
                powerText = value;
                OnPropertyChanged();
            }
        }

        public VoltageStep(VoltageStepType type)
        {
            Type = type;
        }

        private void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}