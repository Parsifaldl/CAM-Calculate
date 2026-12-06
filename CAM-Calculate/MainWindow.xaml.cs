using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace CAM_Calculate;

public partial class MainWindow : Window
{
    private const double RevTimeAtFullSpeedSec = 1.894;
    private const double DegreesPerRevolution = 360.0;
    private const double DegreesPerJointCycle = 170.0;

    public ObservableCollection<VoltageStep> Steps { get; } = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = this;

        Steps.CollectionChanged += Steps_CollectionChanged;
        DiameterBox.TextChanged += (_, _) => UpdateResults();
        SpeedBox.TextChanged += (_, _) => UpdateResults();
        RenumberSteps();
        RedrawChart();
        UpdateResults();

        Deactivated += (_, _) => CloseStepMenu();

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && AddStepPopup.IsOpen)
            {
                CloseStepMenu();
                e.Handled = true;
            }
        };
    }

    private void Steps_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems != null)
            foreach (VoltageStep step in e.NewItems)
                step.PropertyChanged += Step_PropertyChanged;
        if (e.OldItems != null)
            foreach (VoltageStep step in e.OldItems)
                step.PropertyChanged -= Step_PropertyChanged;
        RenumberSteps();
        RedrawChart();
        UpdateResults();
    }

    private void Step_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(VoltageStep.Value))
        {
            RedrawChart();
            UpdateResults();
        }
    }

    private void RenumberSteps()
    {
        for (int i = 0; i < Steps.Count; i++)
            Steps[i].Index = i + 1;

        StepsEmptyHint.Visibility = Steps.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        StepsCountText.Text = Steps.Count == 0 ? "Пока нет шагов" : $"Шагов: {Steps.Count}";
    }

    private void UpdateResults()
    {
        double d = ParseStepValue(DiameterBox.Text);
        double v = ParseStepValue(SpeedBox.Text);

        double? percent = null;
        if (d > 0 && v > 0)
        {
            double revTimeSec = Math.Round(Math.PI * d / v, 3);
            if (revTimeSec > 0)
                percent = Math.Floor(RevTimeAtFullSpeedSec / revTimeSec * 100.0);
        }

        SpeedPercentText.Text = percent is > 0 ? $"{FormatNumber(percent.Value)} %" : "—";

        double? revPulseMs = null;
        if (percent is > 0)
            revPulseMs = RevTimeAtFullSpeedSec / (percent.Value / 100.0) * 1000.0;
        RevPulseText.Text = revPulseMs.HasValue ? $"{FormatNumber(revPulseMs.Value)} мс" : "—";

        double programTimeMs = 0;
        foreach (VoltageStep step in Steps)
            programTimeMs += ParseStepValue(step.Value);
        ProgramTimeText.Text = Steps.Count > 0 ? $"{FormatNumber(programTimeMs)} мс" : "—";

        double? cycles = null;
        if (revPulseMs is > 0 && programTimeMs > 0)
            cycles = Math.Ceiling(programTimeMs / revPulseMs.Value * DegreesPerRevolution / DegreesPerJointCycle);

        CyclesText.Text = cycles.HasValue ? ((int)cycles.Value).ToString(CultureInfo.InvariantCulture) : "—";
    }

    private static double ParseStepValue(string? text)
    {
        if (double.TryParse((text ?? string.Empty).Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && v > 0)
            return v;
        return 0;
    }

    private static string FormatNumber(double v)
    {
        double rounded = Math.Round(v, 1);
        if (Math.Abs(rounded - Math.Round(rounded)) < 0.05)
            return ((int)Math.Round(rounded)).ToString(CultureInfo.InvariantCulture);
        return rounded.ToString("0.#", CultureInfo.InvariantCulture);
    }

    private void RedrawChart()
    {
        ChartPlot.Plot.Clear();

        if (Steps.Count == 0)
        {
            ChartPlot.Refresh();
            return;
        }

        var times = new List<double>();
        var levels = new List<double>();
        double t = 0, level = 0, maxLevel = 0;
        bool started = false;

        foreach (VoltageStep step in Steps)
        {
            double v = ParseStepValue(step.Value);
            t += v;

            if (step.Type == VoltageStepType.Wait)
            {
                if (started)
                {
                    times.Add(t);
                    levels.Add(level);
                }
                continue;
            }

            if (!started)
            {
                times.Add(t - v);
                levels.Add(level);
                started = true;
            }

            level = step.Type == VoltageStepType.Increase ? level + v : level - v;
            if (level > maxLevel) maxLevel = level;
            times.Add(t);
            levels.Add(level);
        }

        if (times.Count == 0 || times[^1] <= 0)
        {
            ChartPlot.Refresh();
            return;
        }

        ChartPlot.Plot.Add.Scatter(times.ToArray(), levels.ToArray());

        double maxT = times[^1];
        ChartPlot.Plot.Axes.SetLimitsX(0, maxT * 1.02);
        ChartPlot.Plot.Axes.SetLimitsY(0, maxLevel > 0 ? maxLevel * 1.08 : 1);

        ChartPlot.Plot.Axes.Bottom.Label.Text = "Время, мс";
        ChartPlot.Plot.Axes.Left.Label.Text = "Вольтаж, В";

        ChartPlot.Refresh();
    }

    private void AddStepButton_Click(object sender, RoutedEventArgs e)
    {
        AddStepPopup.IsOpen = !AddStepPopup.IsOpen;
        SyncStepMenuButton();
    }

    private void AddIncrease_Click(object sender, RoutedEventArgs e) => AddStep(VoltageStepType.Increase);

    private void AddDecrease_Click(object sender, RoutedEventArgs e) => AddStep(VoltageStepType.Decrease);

    private void AddWait_Click(object sender, RoutedEventArgs e) => AddStep(VoltageStepType.Wait);

    private void AddStep(VoltageStepType type)
    {
        Steps.Add(new VoltageStep(type));
        CloseStepMenu();
        Dispatcher.InvokeAsync(() => StepsScroll.ScrollToEnd());
    }

    private void RemoveStep_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is VoltageStep step)
            Steps.Remove(step);
    }

    private void CloseStepMenu()
    {
        AddStepPopup.IsOpen = false;
        SyncStepMenuButton();
    }

    private void SyncStepMenuButton() => AddStepButton.IsChecked = AddStepPopup.IsOpen;

    private void RootGrid_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!AddStepPopup.IsOpen || AddStepButton.IsMouseOver)
            return;

        CloseStepMenu();
    }

    private void Numeric_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        foreach (char c in e.Text)
        {
            if (!char.IsDigit(c) && c != ',' && c != '.')
            {
                e.Handled = true;
                return;
            }
        }
    }
}